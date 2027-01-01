using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields.Layout;

/// <summary>
///     Places a sprite relative to a target such as a receptor or a moving note head.
/// </summary>
internal readonly record struct GameplaySpritePlacement(
    GameplayTransform Transform,
    bool FlipOnUpscroll)
{
    /// <summary>
    ///     Resolve each field independently so a preset can override one axis while
    ///     keeping the default origin and the other axis.
    /// </summary>
    public static GameplaySpritePlacement Resolve(SkinV2GameplaySpriteConfig? local,
        SkinV2GameplaySpriteConfig? defaults)
    {
        var transform = GameplayTransform.Resolve(local, defaults, in GameplayTransform.Identity);

        return new GameplaySpritePlacement(transform, local?.FlipOnUpscroll ?? defaults?.FlipOnUpscroll ?? false);
    }

    /// <summary>
    ///     Fit one animation frame between the lane insets, preserving its aspect ratio.
    ///     X is relative to the left edge of the lane. Y is relative to the target,
    ///     so the caller can move the target without recomputing the sprite bounds.
    /// </summary>
    public GameplaySpriteBounds Fit(Rectangle frame, float laneWidth, float padding = 0)
    {
        var width = laneWidth - 2 * padding;
        var height = frame.Width > 0 ? width * frame.Height / frame.Width : width;
        var pos = Transform.Offset - new Vector2(width, height) * Transform.Origin;
        // The drawable uses its top-left corner. For a centered 16-unit bar at
        // OffsetY = 3, the top is 3 - 16 * 0.5 = -5 relative to the target.
        return new GameplaySpriteBounds(
            laneWidth / 2 + pos.X, pos.Y,
            width, height);
    }

    /// <summary>
    ///     Align the image origin with the lane center and target Y, plus the offsets.
    ///     Use that same point as the pivot so scaling and rotation preserve its position.
    /// </summary>
    public void Apply(Sprite sprite, Rectangle frame, float laneWidth, float padding = 0,
        float baseX = 0, float baseY = 0, ScrollDirection direction = ScrollDirection.Down)
    {
        var bounds = Fit(frame, laneWidth, padding);
        sprite.Size = new ScalableVector2(bounds.Width, bounds.Height);
        sprite.Position = new ScalableVector2(baseX + bounds.X, baseY + bounds.Y);
        Transform.Apply(sprite);
        sprite.SpriteEffect = GetEffects(direction);
    }

    public SpriteEffects GetEffects(ScrollDirection direction, bool reversed = false) =>
        ((direction == ScrollDirection.Up && FlipOnUpscroll) ^ reversed)
            ? SpriteEffects.FlipVertically : SpriteEffects.None;

    /// <summary>
    ///     Project the scaled rectangle onto Y around its actual pivot. The tracker
    ///     needs a symmetric margin even when the entire sprite is above its target.
    /// </summary>
    public float VerticalExtent(GameplaySpriteBounds bounds)
    {
        var (sin, cos) = MathF.SinCos(Transform.Rotation);
        var x = bounds.Width * Transform.Scale.X * sin;
        var y = bounds.Height * Transform.Scale.Y * cos;
        var center = Transform.Offset.Y + (0.5f - Transform.Origin.X) * x
                                        + (0.5f - Transform.Origin.Y) * y;
        return Math.Abs(center) + (Math.Abs(x) + Math.Abs(y)) / 2;
    }
}