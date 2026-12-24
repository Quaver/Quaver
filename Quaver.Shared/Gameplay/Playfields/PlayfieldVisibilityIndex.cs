using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>Shared spatial data for one prepared map. Each playfield owns its own tracker.</summary>
internal sealed class PlayfieldVisibilityIndex
{
    private readonly ScrollGroupIndex defaultGroup;
    private readonly ITimingGroupIndex[] otherGroups;
    private readonly TimingLineIndex lines;
    private readonly int noteCount;

    public PlayfieldVisibilityIndex(GameplayMap map)
    {
        noteCount = map.Objects.Length;
        var timingGroups = map.TimingGroups;
        var byGroup = new Dictionary<string, List<GameplayHitObject>>();
        var defaultNotes = new List<GameplayHitObject>();
        foreach (var note in map.Objects)
        {
            var id = note.Info.TimingGroup;
            if (string.IsNullOrEmpty(id) || id == Qua.DefaultScrollGroupId ||
                !timingGroups.ContainsKey(id))
            {
                defaultNotes.Add(note);
                continue;
            }

            if (!byGroup.TryGetValue(id, out var notes))
                byGroup.Add(id, notes = []);
            notes.Add(note);
        }

        // The default group drives measure lines even when every note belongs to a different group.
        var source = map.Source;
        defaultGroup = new ScrollGroupIndex(source, Qua.DefaultScrollGroupId,
            source.DefaultScrollGroup, defaultNotes);
        lines = new TimingLineIndex(TimingLineGenerator.Generate(source), defaultGroup.Integral);
        otherGroups =
        [
            .. byGroup.Select(pair =>
                CreateGroup(source, pair.Key, timingGroups[pair.Key], pair.Value))
        ];
    }

    private static ITimingGroupIndex CreateGroup(Qua map, string id, TimingGroup group,
        List<GameplayHitObject> notes)
        => group switch
        {
            ScrollGroup scroll => new ScrollGroupIndex(map, id, scroll, notes),
            _ => throw new NotSupportedException(
                $"Unsupported timing group '{id}' ({group.GetType().Name}).")
        };

    public PlayfieldVisibilityTracker CreateTracker() =>
        new(defaultGroup, otherGroups, lines, noteCount);
}