using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class HitObjectManager
{
    public HitObjectManager(Qua map)
    {
        Map = map;
        var keyCount = map.GetKeyCount();
        IncomingHitObjects = CreateQueues(keyCount);
        IncomingMines = CreateQueues(keyCount);
        HeldLongNotes = CreateQueues(keyCount);
        Reset();
    }

    public Qua Map { get; }

    public bool Complete => IncomingHitObjects.All(q => q.Count == 0) &&
                            IncomingMines.All(q => q.Count == 0) &&
                            HeldLongNotes.All(q => q.Count == 0);

    private Queue<GameplayHitObject>[] IncomingHitObjects { get; }

    private Queue<GameplayHitObject>[] IncomingMines { get; }

    private Queue<GameplayHitObject>[] HeldLongNotes { get; }

    public GameplayHitObject? PeekHit(int lane) =>
        IncomingHitObjects[lane].TryPeek(out var hitObject) ? hitObject : null;

    public GameplayHitObject? CompleteHit(int lane)
    {
        if (!IncomingHitObjects[lane].TryDequeue(out var hitObject))
            return null;
        Debug.Assert(hitObject.State is HitObjectState.Pending);
        hitObject.State = HitObjectState.Complete;
        return hitObject;
    }

    public GameplayHitObject? MissHit(int lane)
    {
        if (!IncomingHitObjects[lane].TryDequeue(out var hitObject))
            return null;
        Debug.Assert(hitObject.State is not HitObjectState.Complete);
        hitObject.State = HitObjectState.Missed;
        return hitObject;
    }

    public GameplayHitObject? PeekMine(int lane) =>
        IncomingMines[lane].TryPeek(out var hitObject) ? hitObject : null;

    public GameplayHitObject? CompleteMine(int lane)
    {
        if (!IncomingMines[lane].TryDequeue(out var hitObject))
            return null;
        Debug.Assert(hitObject.State is HitObjectState.Pending);
        hitObject.State = HitObjectState.Complete;
        return hitObject;
    }

    public GameplayHitObject? MissMine(int lane)
    {
        if (!IncomingMines[lane].TryDequeue(out var hitObject))
            return null;
        Debug.Assert(hitObject.State is not HitObjectState.Complete);
        hitObject.State = HitObjectState.Missed;
        return hitObject;
    }

    public GameplayHitObject? PeekHeld(int lane) =>
        HeldLongNotes[lane].TryPeek(out var obj) ? obj : null;

    public GameplayHitObject? Hold(int lane)
    {
        if (!IncomingHitObjects[lane].TryDequeue(out var hitObject))
            return null;
        Debug.Assert(hitObject.Info.IsLongNote && hitObject.State is HitObjectState.Pending);
        hitObject.State = HitObjectState.Holding;
        HeldLongNotes[lane].Enqueue(hitObject);
        return hitObject;
    }

    public GameplayHitObject? Release(int lane)
    {
        if (!HeldLongNotes[lane].TryDequeue(out var releaseNote))
            return null;
        Debug.Assert(releaseNote.Info.IsLongNote &&
                     releaseNote.State is HitObjectState.Holding);
        releaseNote.State = HitObjectState.Complete;
        return releaseNote;
    }

    public GameplayHitObject? MissRelease(int lane)
    {
        if (!HeldLongNotes[lane].TryDequeue(out var obj))
            return null;

        Debug.Assert(obj.State == HitObjectState.Holding);

        obj.State = HitObjectState.Missed;
        return obj;
    }

    private void Reset()
    {
        for (var i = 0; i < Map.GetKeyCount(); i++)
        {
            IncomingHitObjects[i].Clear();
            IncomingMines[i].Clear();
            HeldLongNotes[i].Clear();
        }

        foreach (HitObjectInfo info in Map.HitObjects)
        {
            int lane = info.Lane - 1;
            switch (info.Type)
            {
                case HitObjectType.Normal:
                    IncomingHitObjects[lane].Enqueue(new GameplayHitObject(info));
                    break;
                case HitObjectType.Mine:
                    IncomingMines[lane].Enqueue(new GameplayHitObject(info));
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }

    private static Queue<GameplayHitObject>[] CreateQueues(int count) =>
    [
        .. Enumerable.Range(0, count)
            .Select(_ => new Queue<GameplayHitObject>())
    ];
}