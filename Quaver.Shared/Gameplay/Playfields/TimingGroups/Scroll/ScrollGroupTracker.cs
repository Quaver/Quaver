using System;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal sealed class ScrollGroupTracker : ITimingGroupTracker
{
    private readonly SvIntegral.Tracker scroll;
    private readonly PointSweep<GameplayHitObjectId> taps;
    private readonly IntervalSweep<GameplayHitObjectId> holds;

    public (long Left, long Right) Window { get; private set; }

    public ScrollGroupTracker(ScrollGroupIndex index, IVisibilitySink sink)
    {
        scroll = index.Integral.CreateTracker();
        Action<GameplayHitObjectId, bool> changed = sink.SetVisible;
        taps = new PointSweep<GameplayHitObjectId>(index.Taps, changed);
        holds = new IntervalSweep<GameplayHitObjectId>(index.Starts, index.Ends, changed);
    }

    public void AdvanceTo(double visualTime, double baseRadius)
    {
        scroll.AdvanceTo(visualTime);
        var center = scroll.CurrentTrackPosition;
        var factor = Math.Abs(scroll.CurrentScrollSpeedFactor);
        // Zero SSF collapses all positions onto the receptor.
        var radius = factor == 0 ? double.PositiveInfinity : baseRadius / factor;
        var left = long.MinValue;
        var right = long.MaxValue;
        if (radius < long.MaxValue)
        {
            var r = (long)radius;
            if (center >= long.MinValue + r)
                left = center - r;
            if (center <= long.MaxValue - r)
                right = center + r;
        }

        Window = (left, right);
        taps.AdvanceTo(left, right);
        holds.AdvanceTo(left, right);
    }
}