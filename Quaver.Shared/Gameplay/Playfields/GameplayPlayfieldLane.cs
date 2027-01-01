using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;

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
        DrawIfOffScreen = true;
        Playfield = playfield;
        Layout.Transform.ApplyAt(this, Layout.X, 0);
        Size = new ScalableVector2(Layout.Width, GameplayPlayfieldLayout.Height);
        var y = Layout.HitPositionY;
        TimingLineRenderer =
            new TimingLineRenderer(Layout, playfield.Layout, playfield.Skin.TimingLineColor)
            {
                Parent = this
            };
        var down = Layout.Direction == ScrollDirection.Down;
        ColumnLighting = new GameplayColumnLighting
        {
            Parent = this,
            Width = Width,
            Height = down ? y : Height - y,
            Visible = false
        };
        Layout.Lighting.Transform.ApplyAt(ColumnLighting, 0, down ? 0 : y);
        ColumnLighting.SpriteEffect = Layout.Lighting.GetEffects(Layout.Direction);
        Receptor = new GameplayReceptor { Parent = this };
        UpdateTextures();
        HitObjectRenderer = new HitObjectRenderer(this) { Parent = this, Width = Width, Y = y };
        HitContainer = new Container
        {
            Parent = this, Width = Width
        };
        Layout.HitLighting.ApplyAt(HitContainer, 0, y);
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
        var texture = isPressed ? Skin.ReceptorPressed : Skin.ReceptorIdle;
        if (Receptor.Sample(texture, Playfield.VisualTime))
        {
            Layout.Receptor.Apply(Receptor, texture.FrameBounds, Layout.Width,
                baseY: Layout.HitPositionY, direction: Layout.Direction);
        }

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

internal class GameplayColumnLighting : GameplaySprite
{
}