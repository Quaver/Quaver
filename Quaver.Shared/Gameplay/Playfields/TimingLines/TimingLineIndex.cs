using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

namespace Quaver.Shared.Gameplay.Playfields.TimingLines;

internal sealed class TimingLineIndex
{
    private readonly Point<double>[] lines;

    public TimingLineIndex(IEnumerable<double> times, SvIntegral integral)
    {
        lines =
        [
            .. times.Select(t => new Point<double>(integral.GetPositionFromTime(t), t))
                .OrderBy(p => p.Position)
        ];
    }

    public TimingLineTracker CreateTracker() => new(lines);
}