using System;

namespace Quaver.Shared.Gameplay.Playfields.Culling;

internal readonly record struct Interval<T>(T Value, double Min, double Max);

internal sealed class IntervalSweep<T>(
    Point<Interval<T>>[] starts,
    Point<Interval<T>>[] ends,
    Action<T, bool> changed)
{
    private int startCursor;
    private int endCursor;

    public void AdvanceTo(double left, double right)
    {
        // A jump can cross both endpoints. Test the final window in both cases.
        foreach ((_, Interval<T> interval) in PointSweep<Interval<T>>.Crossed(starts,
                     ref startCursor, right, inclusive: true))
            changed(interval.Value, interval.Min <= right && interval.Max >= left);
        foreach ((_, Interval<T> interval) in PointSweep<Interval<T>>.Crossed(ends, ref endCursor,
                     left, inclusive: false))
            changed(interval.Value, interval.Min <= right && interval.Max >= left);
    }
}