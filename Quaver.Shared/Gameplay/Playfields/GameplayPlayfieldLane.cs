using System;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

using Wobble.Graphics;

internal class GameplayPlayfieldLane : Container
{
    public GameplayPlayfield Playfield { get; }
    public PlayfieldVisibilityTracker Tracker => Playfield.Tracker;

    private GameplayReceptor Receptor { get; set; }

    public TimingLineRenderer TimingLineRenderer { get; }

    public HitObjectRenderer HitObjectRenderer { get; private set; }

    public GameplayColumnLighting ColumnLighting { get; private set; }

    public Container HitContainer { get; private set; }

    public int Index { get; }

    public GameplayPlayfieldLane(int lane, GameplayPlayfield playfield)
    {
        Index = lane;
        Playfield = playfield;
        TimingLineRenderer = new TimingLineRenderer() { Parent = this };
        Receptor = new GameplayReceptor() { Parent = this };
        HitObjectRenderer = new HitObjectRenderer(this) { Parent = this };
        ColumnLighting = new GameplayColumnLighting() { Parent = this };
        HitContainer = new Container() { Parent = this };
    }

    public float MsxToPixel(double msx)
    {
        throw new NotImplementedException();
    }

    public void Bind(GameplayHitObjectId id)
    {
        HitObjectRenderer.Bind(id);
    }

    public void Unbind(GameplayHitObjectId id)
    {
        HitObjectRenderer.Unbind(id);
    }
}

internal class GameplayReceptor : Container
{
}

internal class TimingLineRenderer : Container
{
}

internal class GameplayColumnLighting : Container
{
}