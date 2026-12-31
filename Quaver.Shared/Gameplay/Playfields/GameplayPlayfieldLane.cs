using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;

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
            Region = Skin.Lighting,
            Visible = false
        };
        Receptor = new GameplayReceptor
        {
            Parent = this,
            Region = Skin.ReceptorIdle,
            Width = Width,
            Height = Width,
            Y = y - Width / 2
        };
        HitObjectRenderer = new HitObjectRenderer(this) { Parent = this, Width = Width, Y = y };
        HitContainer = new Container { Parent = this, Width = Width, Y = y };
    }

    public float MsxToPixel(double msx) => Layout.MsxToPixel(msx, Playfield.Scroll.PixelsPerMsx);

    public void SetPressed(bool pressed)
    {
        Receptor.Region = pressed ? Skin.ReceptorPressed : Skin.ReceptorIdle;
        ColumnLighting.Visible = pressed && Skin.Lighting.HasValue;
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

internal class GameplayReceptor : Sprite
{
}

internal class TimingLineRenderer : Container
{
}

internal class GameplayColumnLighting : Sprite
{
}