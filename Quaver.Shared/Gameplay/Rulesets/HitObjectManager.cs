using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class HitObjectManager
{
    public HitObjectManager(GameplayMap map)
    {
        Map = map;
        var keyCount = map.LaneCount;
        HitCursors = new uint[keyCount];
        MineCursors = new uint[keyCount];
        HeldLongNotes = CreateQueues<GameplayHitObjectId>(keyCount);
        Reset();
    }

    public GameplayMap Map { get; }

    public bool Complete
    {
        get
        {
            for (var lane = 0; lane < Map.LaneCount; lane++)
            {
                if (HitCursors[lane] < Map.GetHits(lane).Length ||
                    MineCursors[lane] < Map.GetMines(lane).Length ||
                    HeldLongNotes[lane].Count > 0)
                    return false;
            }

            return true;
        }
    }

    private uint[] HitCursors { get; }

    private uint[] MineCursors { get; }

    private Queue<GameplayHitObjectId>[] HeldLongNotes { get; }

    public GameplayHitObject? PeekHit(int lane)
    {
        var incomingHitObject = HitCursors[lane];
        return incomingHitObject < Map.GetHits(lane).Length
            ? Map[Map.GetHits(lane)[(int)incomingHitObject]]
            : null;
    }

    public void CompleteHit(int lane)
    {
        if (PeekHit(lane) is null)
            throw new InvalidOperationException();
        HitCursors[lane]++;
    }

    public GameplayHitObject? PeekMine(int lane)
    {
        var incomingMine = MineCursors[lane];
        return incomingMine < Map.GetMines(lane).Length
            ? Map[Map.GetMines(lane)[(int)incomingMine]]
            : null;
    }

    public void CompleteMine(int lane)
    {
        if (PeekMine(lane) is null)
            throw new InvalidOperationException();
        MineCursors[lane]++;
    }

    public GameplayHitObject? PeekHeld(int lane) =>
        HeldLongNotes[lane].TryPeek(out var id) ? Map[id] : null;

    public void Hold(int lane)
    {
        if (PeekHit(lane) is not { } hitObject)
            throw new InvalidOperationException();

        Debug.Assert(hitObject.Info.IsLongNote);

        HitCursors[lane]++;
        HeldLongNotes[lane].Enqueue(hitObject.Id);
    }

    public void Release(int lane)
    {
        HeldLongNotes[lane].Dequeue();
    }

    private void Reset()
    {
        for (var i = 0; i < Map.LaneCount; i++)
        {
            HitCursors[i] = 0;
            MineCursors[i] = 0;
            HeldLongNotes[i].Clear();
        }
    }

    private static Queue<T>[] CreateQueues<T>(int count) =>
        [.. Enumerable.Range(0, count).Select(_ => new Queue<T>(2))];
}