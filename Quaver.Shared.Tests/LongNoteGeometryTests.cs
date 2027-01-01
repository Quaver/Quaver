using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;
using Quaver.Shared.Gameplay.Rulesets;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class LongNoteGeometryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TailUsesLastNonZeroDirectionIncludingChangesAtEnd(bool legacy)
    {
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1, LegacyLNRendering = legacy };
        map.SliderVelocities.Add(new() { StartTime = 800, Multiplier = -1 });
        map.SliderVelocities.Add(new() { StartTime = 900, Multiplier = 0 });
        map.SliderVelocities.Add(new() { StartTime = 1100, Multiplier = 1 });
        map.HitObjects.Add(new() { Lane = 1, StartTime = 100, EndTime = 1000 });
        map.HitObjects.Add(new() { Lane = 2, StartTime = 200, EndTime = 1100 });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map)).CreateTracker();
        foreach (var time in new[] { 500, 1050, 0 })
        {
            tracker.AdvanceTo(time, 2000);
            var geometry = tracker.GetLongNoteGeometry(new(0), 100);
            Assert.True(geometry.End > geometry.Start);
            Assert.True(geometry.IsEndReversed);
            Assert.False(tracker.GetLongNoteGeometry(new(1), time).IsEndReversed);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyBodyIgnoresTurnsButCullingKeepsBothExtrema(bool legacySv)
    {
        var mode = legacySv ? SvIntegrationMode.Legacy : SvIntegrationMode.Standard;
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1, LegacyLNRendering = true };
        map.SliderVelocities.Add(new() { StartTime = 500, Multiplier = -1 });
        map.SliderVelocities.Add(new() { StartTime = 1300, Multiplier = 1 });
        map.HitObjects.Add(new() { Lane = 1, StartTime = 100, EndTime = 1800 });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map), mode).CreateTracker();

        // The path visits 100, 500, -300, 200. Neither turn lies in the unheld body.
        tracker.AdvanceTo(500, 0);
        var id = Assert.Single(tracker.VisibleNotes.ToArray());
        Assert.Equal(new LongNoteGeometry(-400, -300, -400, -300), tracker.GetLongNoteGeometry(id, 100));
        tracker.AdvanceTo(1300, 0);
        Assert.Equal(id, Assert.Single(tracker.VisibleNotes.ToArray()));
        Assert.Equal(new LongNoteGeometry(400, 500, 400, 500), tracker.GetLongNoteGeometry(id, 100));

        // Backtrack to where the held head coincides with the tail despite a future turn.
        tracker.AdvanceTo(800, 0);
        Assert.Equal(new LongNoteGeometry(0, 0, 0, 0), tracker.GetLongNoteGeometry(id, 800));
    }

    [Fact]
    public void StandardKeepsSubFloatTimesBeforeSvChange()
    {
        var map = new Qua { InitialScrollVelocity = 1 };
        map.SliderVelocities.Add(new() { StartTime = 100000, Multiplier = -10 });
        const double before = 100000 - 1d / 512;
        Assert.Equal(100000f, (float)before);
        var standard = new SvIntegral(map.DefaultScrollGroup, map);
        var legacy = new SvIntegral(map.DefaultScrollGroup, map, SvIntegrationMode.Legacy);
        Assert.Equal(before, standard.GetPositionFromTime(before));
        Assert.Equal(100000.01, legacy.GetPositionFromTime(before));
    }

    [Theory]
    [InlineData(false, 1f)]
    [InlineData(true, 1f)]
    [InlineData(false, -2f)]
    [InlineData(true, -2f)]
    [InlineData(false, 0f)]
    public void RemainingBodyMatchesEveryInteriorMarker(bool legacy, float factor)
    {
        var mode = legacy ? SvIntegrationMode.Legacy : SvIntegrationMode.Standard;
        var map = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        var group = new ScrollGroup { InitialScrollVelocity = 1 };
        map.TimingGroups.Add("fold", group);
        group.ScrollSpeedFactors.Add(new() { StartTime = 0, Multiplier = factor });
        group.ScrollVelocities.Add(new() { StartTime = 500, Multiplier = 0 });
        group.ScrollVelocities.Add(new() { StartTime = 550, Multiplier = -1 });
        group.ScrollVelocities.Add(new() { StartTime = 1350, Multiplier = 1 });
        group.ScrollVelocities.Add(new() { StartTime = 1550, Multiplier = 0.375f });
        group.ScrollVelocities.Add(new() { StartTime = 1651, Multiplier = -0.125f });
        group.ScrollVelocities.Add(new() { StartTime = 1800, Multiplier = 2 });
        map.HitObjects.Add(new() { Lane = 1, StartTime = 100, EndTime = 1800, TimingGroup = "fold" });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(map), mode).CreateTracker();
        var integral = new SvIntegral(group, map, mode);
        var random = new Random(51);
        double[] edges = [0, 100, 500, 525, 550, 800, 1350, 1550, 1651, 1800, 2000];
        foreach (var time in edges.Concat(Enumerable.Range(0, 500).Select(_ => random.NextDouble() * 2000)))
        {
            tracker.AdvanceTo(time, 2000);
            var center = integral.GetPositionFromTime(time);
            double Offset(double t) => (integral.GetPositionFromTime(t) - center) * factor;

            foreach (var from in new[] { time, 0, random.NextDouble() * 2000 })
            {
                var clip = Math.Clamp(from, 100, 1800);
                var points = group.ScrollVelocities.Where(s => s.StartTime > clip && s.StartTime < 1800)
                    .Select(s => Offset(s.StartTime)).Append(Offset(clip)).Append(Offset(1800)).ToArray();
                var expected = new LongNoteGeometry(Offset(clip), Offset(1800), points.Min(), points.Max());
                Assert.Equal(expected, tracker.GetLongNoteGeometry(new(0), from));
            }
        }
    }
}
