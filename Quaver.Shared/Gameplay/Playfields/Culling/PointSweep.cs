using System;

namespace Quaver.Shared.Gameplay.Playfields.Culling;

internal readonly record struct Point<T>(double Position, T Value);

/// <summary>Tracks one sorted slice inside a closed window, in either direction.</summary>
internal sealed class PointSweep<T>(Point<T>[] points, Action<T, bool>? changed = null)
{
    private int leftCursor;
    private int rightCursor;

    public ReadOnlySpan<Point<T>> Visible => points.AsSpan(leftCursor, rightCursor - leftCursor);

    public void AdvanceTo(double left, double right)
    {
        var oldLeft = leftCursor;
        var oldRight = rightCursor;
        Crossed(points, ref leftCursor, left, inclusive: false);
        Crossed(points, ref rightCursor, right, inclusive: true);

        if (changed == null || (oldLeft == leftCursor && oldRight == rightCursor))
            return;

        // Only report the two slice differences, even for disjoint jumps.
        ReportDifference(oldLeft, oldRight, leftCursor, rightCursor, false);
        ReportDifference(leftCursor, rightCursor, oldLeft, oldRight, true);
    }

    private void ReportDifference(int from, int to, int excludeFrom, int excludeTo, bool visible)
    {
        for (var i = from; i < Math.Min(to, excludeFrom); i++)
            changed!(points[i].Value, visible);
        for (var i = Math.Max(from, excludeTo); i < to; i++)
            changed!(points[i].Value, visible);
    }

    // Move to lower_bound(left) or upper_bound(right), including all ties.
    internal static ReadOnlySpan<Point<T>> Crossed(Point<T>[] sorted, ref int cursor, double edge,
        bool inclusive)
    {
        var old = cursor;
        while (cursor < sorted.Length &&
               (inclusive ? sorted[cursor].Position <= edge : sorted[cursor].Position < edge))
            cursor++;
        while (cursor > 0 && (inclusive
                   ? sorted[cursor - 1].Position > edge
                   : sorted[cursor - 1].Position >= edge))
            cursor--;

        return sorted.AsSpan(Math.Min(old, cursor), Math.Abs(old - cursor));
    }
}