using System;
using Quaver.Shared.Gameplay.Playfields.Culling;

namespace Quaver.Shared.Gameplay.Playfields.TimingLines;

internal sealed class TimingLineTracker(Point<double>[] lines)
{
    private readonly PointSweep<double> sweep = new(lines);

    public ReadOnlySpan<Point<double>> Visible => sweep.Visible;

    public void AdvanceTo((double Left, double Right) window) =>
        sweep.AdvanceTo(window.Left, window.Right);
}