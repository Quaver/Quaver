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
    public ScrollNote[] Positions { get; }
    public SvIntegral Integral { get; }
    public Point<GameplayHitObjectId>[] Taps { get; }
    public Point<Interval<GameplayHitObjectId>>[] Starts { get; }
    public Point<Interval<GameplayHitObjectId>>[] Ends { get; }

    public ScrollGroupIndex(Qua map, string id, ScrollGroup group,
        IEnumerable<GameplayHitObject> notes, ScrollNote[] positions, SvIntegrationMode mode)
    {
        Id = id;
        Positions = positions;
        Integral = new SvIntegral(group, map, mode);
        var taps = new List<Point<GameplayHitObjectId>>();
        var intervals = new List<Interval<GameplayHitObjectId>>();
        foreach (var (noteId, info) in notes)
        {
            ref var note = ref positions[noteId.Value];
            note = Integral.PrepareNote(info.StartTime, info.IsLongNote ? info.EndTime : info.StartTime);
            if (info.IsLongNote)
            {
                var (min, max) = note.BoundsFrom(note.StartTime, note.Start);
                intervals.Add(new Interval<GameplayHitObjectId>(noteId, min, max));

                // Keep the full path for culling. Legacy bodies only span the remaining endpoints.
                if (map.LegacyLNRendering)
                    note = new ScrollNote(note.StartTime, note.EndTime, note.Start, note.End, [])
                    {
                        IsEndReversed = note.IsEndReversed
                    };
            }
            else
                taps.Add(new Point<GameplayHitObjectId>(note.Start, noteId));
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
