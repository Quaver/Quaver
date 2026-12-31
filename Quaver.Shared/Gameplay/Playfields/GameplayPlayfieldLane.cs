using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;
using Microsoft.Xna.Framework;

namespace Quaver.Shared.Gameplay.Playfields;

internal class GameplayPlayfieldLane : Container
{
    public GameplayPlayfield Playfield { get; }
    public PlayfieldVisibilityTracker Tracker => Playfield.Tracker;

    private GameplayReceptor Receptor { get; }

    public TimingLineRenderer TimingLineRenderer { get; }

    public HitObjectRenderer HitObjectRenderer { get; }

    public GameplayColumnLighting ColumnLighting { get; }

    public Container HitContainer { get; }

    public GameplayLaneLayout Layout => Playfield.Layout.Lanes[Index];
    public GameplayLaneSkin Skin => Playfield.Skin.Lanes[Index];

    public int Index { get; }

    public GameplayPlayfieldLane(int lane, GameplayPlayfield playfield)
    {
        Index = lane;
        Playfield = playfield;
        X = Layout.X;
        Size = new ScalableVector2(Layout.Width, GameplayPlayfieldLayout.Height);
        var y = Layout.HitPositionY;
        TimingLineRenderer = new TimingLineRenderer { Parent = this, Width = Width, Y = y };
        var down = Layout.Direction == ScrollDirection.Down;
        ColumnLighting = new GameplayColumnLighting
        {
            Parent = this,
            Width = Width,
            Height = down ? y : Height - y,
            Y = down ? 0 : y,
            Visible = false
        };
        Receptor = new GameplayReceptor
        {
            Parent = this, Width = Width, Height = Width, Y = y - Width / 2
        };
        Receptor.Sample(Skin.ReceptorIdle, Playfield.VisualTime);
        HitObjectRenderer = new HitObjectRenderer(this) { Parent = this, Width = Width, Y = y };
        HitContainer = new Container { Parent = this, Width = Width, Y = y };
    }

    public float MsxToPixel(double msx) => Layout.MsxToPixel(msx, Playfield.Scroll.PixelsPerMsx);

    private bool isPressed;

    public void SetPressed(bool pressed)
    {
        isPressed = pressed;
        ColumnLighting.Visible = pressed && Skin.Lighting != null;
        UpdateTextures();
    }

    private void UpdateTextures()
    {
        Receptor.Sample(isPressed ? Skin.ReceptorPressed : Skin.ReceptorIdle, Playfield.VisualTime);
        if (isPressed && Skin.Lighting is { } lighting)
            ColumnLighting.Sample(lighting, Playfield.VisualTime);
    }

    public override void Update(GameTime gameTime)
    {
        UpdateTextures();
        base.Update(gameTime);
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

internal class GameplayReceptor : GameplaySprite
{
}

internal class TimingLineRenderer : Container
{
}

internal class GameplayColumnLighting : GameplaySprite
{
}