using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class GameplayMap
{
    public int LaneCount { get; }
    public bool HasScratchKey => Source.HasScratchKey;
    public int LaneCountWithoutScratch => HasScratchKey ? LaneCount - 1 : LaneCount;
    public Qua Source { get; }
    public ReadOnlySpan<GameplayHitObject> Objects => HitObjects;
    private GameplayHitObject[] HitObjects { get; }
    private GameplayHitObjectId[][] HitIndices { get; }
    private GameplayHitObjectId[][] MineIndices { get; }

    public ReadOnlyDictionary<string, TimingGroup> TimingGroups => Source.TimingGroups.AsReadOnly();

    public ReadOnlySpan<GameplayHitObjectId> GetHits(int lane) => HitIndices[lane];

    public ReadOnlySpan<GameplayHitObjectId> GetMines(int lane) => MineIndices[lane];

    public GameplayHitObject this[GameplayHitObjectId id] => HitObjects[id.Value];

    public GameplayMap(Qua qua)
    {
        Source = qua;
        LaneCount = qua.GetKeyCount();
        HitObjects =
        [
            .. qua.HitObjects.Select((hitObject, i) =>
                new GameplayHitObject(new GameplayHitObjectId((uint)i), hitObject))
        ];

        var hitIndices = new List<GameplayHitObjectId>[LaneCount];
        var mineIndices = new List<GameplayHitObjectId>[LaneCount];
        for (var i = 0; i < LaneCount; i++)
        {
            hitIndices[i] = [];
            mineIndices[i] = [];
        }

        foreach (var hitObject in HitObjects)
        {
            switch (hitObject.Info.Type)
            {
                case HitObjectType.Normal:
                    hitIndices[hitObject.Info.Lane - 1].Add(hitObject.Id);
                    break;
                case HitObjectType.Mine:
                    mineIndices[hitObject.Info.Lane - 1].Add(hitObject.Id);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        HitIndices = [.. hitIndices.Select(h => h.ToArray())];
        MineIndices = [.. mineIndices.Select(h => h.ToArray())];
    }
}