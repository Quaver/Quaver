using System;
using System.Diagnostics.CodeAnalysis;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal sealed class ScrollGroupTracker : ITimingGroupTracker
{
    private readonly SvIntegral.Tracker scroll;
    private readonly PointSweep<GameplayHitObjectId> taps;
    private readonly IntervalSweep<GameplayHitObjectId> holds;

    private readonly ScrollNote[] positions;
    private readonly SvIntegral integral;
    private double VisualTime { get; set; }

    public (double Left, double Right) Window { get; private set; }

    public ScrollGroupTracker(ScrollGroupIndex index, IVisibilitySink sink)
    {
        positions = index.Positions;
        integral = index.Integral;
        scroll = integral.CreateTracker();
        Action<GameplayHitObjectId, bool> changed = sink.SetVisible;
        taps = new PointSweep<GameplayHitObjectId>(index.Taps, changed);
        holds = new IntervalSweep<GameplayHitObjectId>(index.Starts, index.Ends, changed);
    }

    public double GetRelativePosition(double position) =>
        (position - scroll.CurrentTrackPosition) * scroll.CurrentScrollSpeedFactor;

    public NotePosition GetPosition(GameplayHitObjectId id)
    {
        ref readonly var note = ref positions[id.Value];
        return new NotePosition(GetRelativePosition(note.Start), GetRelativePosition(note.End));
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    public LongNoteGeometry GetLongNoteGeometry(GameplayHitObjectId id, double fromTime)
    {
        ref readonly var note = ref positions[id.Value];
        var center = scroll.CurrentTrackPosition;
        var factor = scroll.CurrentScrollSpeedFactor;
        var time = Math.Clamp(fromTime, note.StartTime, note.EndTime);
        var start = time == note.StartTime ? note.Start
            : time == note.EndTime ? note.End
            : time == VisualTime ? center
            : integral.GetPositionFromTime(time);

        var (min, max) = note.BoundsFrom(time, start);
        var a = (min - center) * factor;
        var b = (max - center) * factor;
        return new LongNoteGeometry((start - center) * factor, (note.End - center) * factor,
            Math.Min(a, b), Math.Max(a, b), note.IsEndReversed);
    }

    public void AdvanceTo(double visualTime, double baseRadius)
    {
        VisualTime = visualTime;
        scroll.AdvanceTo(visualTime);
        var center = scroll.CurrentTrackPosition;
        var factor = Math.Abs(scroll.CurrentScrollSpeedFactor);
        // Zero SSF collapses all positions onto the receptor.
        var radius = factor == 0 ? double.PositiveInfinity : baseRadius / factor;
        var left = center - radius;
        var right = center + radius;
        Window = (left, right);
        taps.AdvanceTo(left, right);
        holds.AdvanceTo(left, right);
    }
}