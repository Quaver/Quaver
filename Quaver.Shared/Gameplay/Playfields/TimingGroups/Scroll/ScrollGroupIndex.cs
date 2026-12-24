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
    public NotePosition[] Positions { get; }
    public SvIntegral Integral { get; }
    public Point<GameplayHitObjectId>[] Taps { get; }
    public Point<Interval<GameplayHitObjectId>>[] Starts { get; }
    public Point<Interval<GameplayHitObjectId>>[] Ends { get; }

    public ScrollGroupIndex(Qua map, string id, ScrollGroup group,
        IEnumerable<GameplayHitObject> notes, NotePosition[] positions, SvIntegrationMode mode)
    {
        Id = id;
        Positions = positions;
        Integral = new SvIntegral(group, map, mode);
        var taps = new List<Point<GameplayHitObjectId>>();
        var intervals = new List<Interval<GameplayHitObjectId>>();
        foreach (var (noteId, info) in notes)
        {
            var start = Integral.GetPositionFromTime(info.StartTime);
            var end = info.IsLongNote ? Integral.GetPositionFromTime(info.EndTime) : start;
            positions[noteId.Value] = new NotePosition(start, end);
            if (info.IsLongNote)
            {
                var (min, max) = Integral.GetBounds(info.StartTime, info.EndTime);
                intervals.Add(new Interval<GameplayHitObjectId>(noteId, min, max));
            }
            else
                taps.Add(new Point<GameplayHitObjectId>(start, noteId));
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