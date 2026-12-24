using System;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal sealed class ScrollGroupTracker : ITimingGroupTracker
{
    private readonly SvIntegral.Tracker scroll;
    private readonly PointSweep<GameplayHitObjectId> taps;
    private readonly IntervalSweep<GameplayHitObjectId> holds;

    private readonly NotePosition[] positions;

    public (double Left, double Right) Window { get; private set; }

    public ScrollGroupTracker(ScrollGroupIndex index, IVisibilitySink sink)
    {
        positions = index.Positions;
        scroll = index.Integral.CreateTracker();
        Action<GameplayHitObjectId, bool> changed = sink.SetVisible;
        taps = new PointSweep<GameplayHitObjectId>(index.Taps, changed);
        holds = new IntervalSweep<GameplayHitObjectId>(index.Starts, index.Ends, changed);
    }

    public NotePosition GetPosition(GameplayHitObjectId id)
    {
        ref readonly var note = ref positions[id.Value];
        var center = scroll.CurrentTrackPosition;
        var factor = scroll.CurrentScrollSpeedFactor;
        return new NotePosition((note.Start - center) * factor, (note.End - center) * factor);
    }

    public void AdvanceTo(double visualTime, double baseRadius)
    {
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