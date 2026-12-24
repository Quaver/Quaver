using System;
using System.Collections.Generic;
using Quaver.API.Maps;

namespace Quaver.Shared.Gameplay.Playfields.TimingLines;

internal static class TimingLineGenerator
{
    public static IEnumerable<double> Generate(Qua map)
    {
        const double maxBpm = 9999;
        var length = map.Length;
        for (var i = 0; i < map.TimingPoints.Count; i++)
        {
            var point = map.TimingPoints[i];
            if (point.Hidden)
                continue;

            // Keep the legacy 1 ms tolerance at measure changes.
            var end = i + 1 < map.TimingPoints.Count
                ? map.TimingPoints[i + 1].StartTime - 1
                : length;
            var step = (int)point.Signature * 60000d / Math.Min(Math.Abs(point.Bpm), maxBpm);
            if (step <= 0)
                continue;

            for (double time = point.StartTime; time < end; time += step)
                yield return time;
        }
    }
}
