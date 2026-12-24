using System.Collections.Generic;
using System.Linq;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal sealed class ScrollGroupIndex : ITimingGroupIndex
{
    public string Id { get; }
    public SvIntegral Integral { get; }
    public Point<GameplayHitObjectId>[] Taps { get; }
    public Point<Interval<GameplayHitObjectId>>[] Starts { get; }
    public Point<Interval<GameplayHitObjectId>>[] Ends { get; }

    public ScrollGroupIndex(Qua map, string id, ScrollGroup group,
        IEnumerable<GameplayHitObject> notes)
    {
        Id = id;
        Integral = new SvIntegral(group, map);
        var taps = new List<Point<GameplayHitObjectId>>();
        var intervals = new List<Interval<GameplayHitObjectId>>();
        foreach (var (noteId, info) in notes)
        {
            if (info.IsLongNote)
            {
                (long min, long max) = Integral.GetBounds(info.StartTime, info.EndTime);
                intervals.Add(new Interval<GameplayHitObjectId>(noteId, min, max));
            }
            else
                taps.Add(new Point<GameplayHitObjectId>(
                    Integral.GetPositionFromTime(info.StartTime), noteId));
        }

        Taps = [.. taps.OrderBy(p => p.Position)];
        Starts =
        [
            .. intervals.OrderBy(i => i.Min)
                .Select(i => new Point<Interval<GameplayHitObjectId>>(i.Min, i))
        ];
        Ends =
        [
            .. intervals.OrderBy(i => i.Max)
                .Select(i => new Point<Interval<GameplayHitObjectId>>(i.Max, i))
        ];
    }

    public ITimingGroupTracker CreateTracker(IVisibilitySink sink) =>
        new ScrollGroupTracker(this, sink);
}