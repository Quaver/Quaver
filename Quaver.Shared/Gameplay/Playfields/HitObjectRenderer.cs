using System;
using System.Collections.Generic;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;

namespace Quaver.Shared.Gameplay.Playfields;

internal class HitObjectRenderer : Container
{
    public HitObjectRenderer(GameplayPlayfieldLane lane)
    {
        Lane = lane;
        DrawIfOffScreen = true;

        // Pre-fill the pool
        for (var i = 0; i < InitialPoolCapacity; i++)
        {
            Pool.Push(new DrawableHitObject(Lane));
        }
    }

    private GameplayPlayfieldLane Lane { get; }
    private const int InitialPoolCapacity = 16;
    private Stack<DrawableHitObject> Pool { get; } = new(InitialPoolCapacity);
    private Dictionary<GameplayHitObjectId, DrawableHitObject> BoundHitObjects { get; } = new();

    public void Bind(GameplayHitObjectId id)
    {
        if (BoundHitObjects.ContainsKey(id))
            throw new InvalidOperationException($"Already bound {id}");

        if (!Pool.TryPop(out var hitObject))
            hitObject = new DrawableHitObject(Lane);

        hitObject.Bind(id);
        BoundHitObjects.Add(id, hitObject);
    }

    public void Unbind(GameplayHitObjectId id)
    {
        if (!BoundHitObjects.Remove(id, out DrawableHitObject? hitObject))
            throw new InvalidOperationException($"Unbinding a not-bound hit object {id}");
        hitObject.Unbind();
        Pool.Push(hitObject);
    }

    /// <inheritdoc />
    public override void Destroy()
    {
        base.Destroy();
        foreach (var obj in Pool)
            obj.Destroy();

        Pool.Clear();
        BoundHitObjects.Clear();
    }
}