using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;
using Quaver.Shared.Gameplay.Rulesets;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class VisibilityTests
{
    [Theory]
    [InlineData("2043.qua", 1820, false)]
    [InlineData("2043.qua", 1820, true)]
    [InlineData("symphony-normalized.qua", 3725, false)]
    [InlineData("symphony-normalized.qua", 3725, true)]
    public void EveryFrameAndRandomSeekMatchFullScan(string file, int noteCount, bool legacy)
    {
        var map = Qua.Parse(Path.Combine(AppContext.BaseDirectory, "Maps", file));
        Assert.Equal(noteCount, map.HitObjects.Count);
        var mode = legacy ? SvIntegrationMode.Legacy : SvIntegrationMode.Standard;
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map), mode).CreateTracker();
        var integral = new SvIntegral(map.DefaultScrollGroup, map, mode);

        // Independent bounds: enumerate every SV breakpoint, including reversals inside LNs.
        var bounds = map.HitObjects.Select(note =>
        {
            var start = integral.GetPositionFromTime(note.StartTime);
            if (!note.IsLongNote)
                return (Min: start, Max: start);
            var points = map.SliderVelocities.Where(v => v.StartTime > note.StartTime && v.StartTime < note.EndTime)
                .Select(v => integral.GetPositionFromTime(v.StartTime))
                .Append(start).Append(integral.GetPositionFromTime(note.EndTime)).ToArray();
            return (Min: points.Min(), Max: points.Max());
        }).ToArray();

        var fromEvents = new HashSet<GameplayHitObjectId>();
        tracker.Entered += id => Assert.True(fromEvents.Add(id));
        tracker.Exited += id => Assert.True(fromEvents.Remove(id));
        var seen = new bool[noteCount];

        void Check(double time, double radius)
        {
            tracker.AdvanceTo(time, radius);
            var center = integral.GetPositionFromTime(time);
            Array.Clear(seen);
            foreach (var id in tracker.VisibleNotes)
            {
                Assert.False(seen[id.Value]);
                seen[id.Value] = true;
                Assert.Contains(id, fromEvents);
            }
            Assert.Equal(fromEvents.Count, tracker.VisibleNotes.Length);

            for (var i = 0; i < bounds.Length; i++)
            {
                bool visible = bounds[i].Min <= center + radius && bounds[i].Max >= center - radius;
                if (visible != seen[i])
                    Assert.Fail($"Note {i} at {time} ms, radius {radius}, expected visible={visible}");
            }
        }

        var end = map.Length + 1000;
        for (int frame = 0; frame * 1000d / 240 - 1000 < end; frame++)
            Check(frame * 1000d / 240 - 1000, 600);

        var random = new Random(42);
        for (int i = 0; i < 1000; i++)
            Check(random.Next(-1000, end), random.Next(400000) / 100d);
    }

    [Fact]
    public void ReversalAndStopsKeepInteriorExtremaAndCoincidentPoints()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        map.SliderVelocities.Add(new() { StartTime = 500, Multiplier = 0 });
        map.SliderVelocities.Add(new() { StartTime = 1000, Multiplier = -1 });
        map.SliderVelocities.Add(new() { StartTime = 1500, Multiplier = 1 });
        map.HitObjects.Add(new() { StartTime = 0, EndTime = 1500, Lane = 1 });
        map.HitObjects.Add(new() { StartTime = 500, Lane = 2 });
        map.HitObjects.Add(new() { StartTime = 800, Lane = 3, Type = HitObjectType.Mine });
        map.HitObjects.Add(new() { StartTime = 2100, Lane = 4 });
        map.TimingPoints.Add(new() { StartTime = 0, Signature = TimeSignature.Quadruple, Bpm = 480 });
        var index = new PlayfieldVisibilityIndex(new GameplayMap(map));
        var tracker = index.CreateTracker();
        var other = index.CreateTracker();
        var transitions = 0;
        tracker.Entered += _ => transitions++;
        tracker.Exited += _ => transitions++;

        foreach (var time in new[] { 500, 750, 1000 })
        {
            tracker.AdvanceTo(time, 0);
            Assert.Equal(3, tracker.VisibleNotes.Length);
            Assert.Equal(new double[] { 500, 1000, 2000 }, tracker.VisibleTimingLines.ToArray().Select(p => p.Value));
        }
        Assert.Equal(3, transitions);
        tracker.AdvanceTo(1250, 0);
        Assert.Equal(0u, Assert.Single(tracker.VisibleNotes.ToArray()).Value);
        Assert.Empty(tracker.VisibleTimingLines.ToArray());
        tracker.AdvanceTo(-1000, 0);
        Assert.Equal(6, transitions);
        tracker.AdvanceTo(3000, 0);
        Assert.Equal(6, transitions);
        tracker.AdvanceTo(1000, 0);
        Assert.Equal(9, transitions);
        Assert.Empty(other.VisibleNotes.ToArray());
    }

    [Fact]
    public void TimingLinesFollowDefaultGroupEvenWhenOnlyCustomGroupsHaveNotes()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        map.TimingGroups.Add("fast", new ScrollGroup { InitialScrollVelocity = 2 });
        map.DefaultScrollGroup.ScrollSpeedFactors.Add(new() { StartTime = 0, Multiplier = 0.5f });
        map.TimingPoints.Add(new() { StartTime = 0, Signature = TimeSignature.Quadruple, Bpm = 240 });
        map.HitObjects.Add(new() { StartTime = 2500, Lane = 1, TimingGroup = "fast" });
        var index = new PlayfieldVisibilityIndex(new GameplayMap(map));
        var first = index.CreateTracker();
        var second = index.CreateTracker();

        first.AdvanceTo(950, 25);
        second.AdvanceTo(2500, 0);

        Assert.Equal(new Point<double>(1000, 1000), Assert.Single(first.VisibleTimingLines.ToArray()));
        Assert.Empty(first.VisibleNotes.ToArray());
        Assert.Empty(second.VisibleTimingLines.ToArray());
        Assert.Single(second.VisibleNotes.ToArray());
    }

    [Fact]
    public void TimingLinesMatchFullScanAcrossHiddenMeasuresAndReversals()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        map.TimingPoints.Add(new() { StartTime = 0, Signature = TimeSignature.Quadruple, Bpm = 240 });
        map.TimingPoints.Add(new() { StartTime = 3000, Hidden = true });
        map.TimingPoints.Add(new() { StartTime = 5000, Signature = TimeSignature.Triple, Bpm = 120 });
        map.SliderVelocities.Add(new() { StartTime = 4000, Multiplier = -1 });
        map.HitObjects.Add(new() { StartTime = 9000, Lane = 1, TimingGroup = "missing" });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map)).CreateTracker();

        static double Position(int t) => t <= 4000 ? t : 8000 - t;
        int[] times = [0, 1000, 2000, 5000, 6500, 8000];
        var random = new Random(37);
        for (var i = 0; i < 1000; i++)
        {
            var time = random.Next(-1000, 10000);
            var radius = random.Next(400000) / 100d;
            tracker.AdvanceTo(time, radius);
            var expected = times.Where(t => Math.Abs(Position(t) - Position(time)) <= radius)
                .OrderBy(Position).Select(t => new Point<double>(Position(t), t));
            Assert.Equal(expected, tracker.VisibleTimingLines.ToArray());
            Assert.Equal(Math.Abs(Position(9000) - Position(time)) <= radius, !tracker.VisibleNotes.IsEmpty);
        }
    }

    [Fact]
    public void SweepingAfterInitializationDoesNotAllocate()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        map.HitObjects.Add(new() { StartTime = 100, Lane = 1 });
        map.HitObjects.Add(new() { StartTime = 200, EndTime = 400, Lane = 2 });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map)).CreateTracker();
        tracker.AdvanceTo(200, 100);
        tracker.AdvanceTo(0, 0);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10000; i++)
        {
            tracker.AdvanceTo(i % 500, 50);
            foreach (var id in tracker.VisibleNotes)
                _ = tracker.GetPosition(id);
            _ = tracker.GetLongNoteGeometry(new(1), i % 500);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void IndependentGroupsScaleWindowsAndIncludeGlobalSv()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        var group = new ScrollGroup { InitialScrollVelocity = -2 };
        map.TimingGroups.Add("reverse", group);
        map.GlobalScrollGroup.ScrollVelocities.Add(new() { StartTime = 100, Multiplier = 0 });
        group.ScrollSpeedFactors.Add(new() { StartTime = 0, Multiplier = -1 });
        group.ScrollSpeedFactors.Add(new() { StartTime = 100, Multiplier = 1 });
        map.HitObjects.Add(new() { StartTime = 200, Lane = 1 });
        map.HitObjects.Add(new() { StartTime = 200, Lane = 2, TimingGroup = "reverse" });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map)).CreateTracker();

        tracker.AdvanceTo(0, 100);
        Assert.Equal(0u, Assert.Single(tracker.VisibleNotes.ToArray()).Value);
        Assert.Equal(new NotePosition(100, 100), tracker.GetPosition(new(0)));
        Assert.Equal(new NotePosition(200, 200), tracker.GetPosition(new(1)));
        tracker.AdvanceTo(50, 0);
        Assert.Equal(default(NotePosition), tracker.GetPosition(new(1)));
        Assert.Equal(1u, Assert.Single(tracker.VisibleNotes.ToArray()).Value);
        tracker.AdvanceTo(100, 0);
        Assert.Equal(2, tracker.VisibleNotes.Length);
        tracker.AdvanceTo(0, 99.99);
        Assert.Empty(tracker.VisibleNotes.ToArray());
    }

    [Fact]
    public void FoldedHoldKeepsItsEndpointsAcrossSeeks()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        map.SliderVelocities.Add(new() { StartTime = 500, Multiplier = -1 });
        map.HitObjects.Add(new() { Lane = 1, StartTime = 100, EndTime = 800 });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map)).CreateTracker();
        tracker.AdvanceTo(500, 0);
        var id = Assert.Single(tracker.VisibleNotes.ToArray());
        Assert.Equal(new NotePosition(-400, -300), tracker.GetPosition(id));
        tracker.AdvanceTo(0, 500);
        Assert.Equal(new NotePosition(100, 200), tracker.GetPosition(id));
    }

    [Fact]
    public void IntegrationModeAppliesToCustomGroupMarkersAndPartialSegments()
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        var group = new ScrollGroup { InitialScrollVelocity = 0.125f };
        group.ScrollVelocities.Add(new() { StartTime = 1, Multiplier = -0.125f });
        group.ScrollVelocities.Add(new() { StartTime = 1.5f, Multiplier = 0.125f });
        map.TimingGroups.Add("slow", group);
        map.HitObjects.Add(new() { Lane = 1, StartTime = 3, TimingGroup = "slow" });
        var gameplay = new GameplayMap(map);
        var standard = new PlayfieldVisibilityIndex(gameplay).CreateTracker();
        var legacy = new PlayfieldVisibilityIndex(gameplay, SvIntegrationMode.Legacy).CreateTracker();

        // Legacy markers are 12 and 6. At 3 ms the last segment contributes 18.
        standard.AdvanceTo(0.5, 0.18);
        legacy.AdvanceTo(0.5, 0.18);
        Assert.Empty(standard.VisibleNotes.ToArray());
        var id = Assert.Single(legacy.VisibleNotes.ToArray());
        Assert.Equal(0.24 - 0.06, legacy.GetPosition(id).Start);
        Assert.Equal(0.1875, standard.GetPosition(id).Start);
    }
}
