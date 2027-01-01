using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics;
using static Quaver.Shared.Screens.V2.Gameplay.SkinV2GameplayTransformConfig;

namespace Quaver.Shared.Gameplay.Playfields.Layout;

/// <summary>
///     Local transform shared by sprites and containers. Rotation is in radians.
/// </summary>
internal readonly record struct GameplayTransform(
    Vector2 Offset,
    Vector2 Origin,
    Vector2 Scale,
    float Rotation)
{
    public static readonly GameplayTransform Identity = new(
        Vector2.Zero,
        new Vector2(0.5f),
        Vector2.One,
        0);

    public void Apply(Drawable drawable)
    {
        drawable.Pivot = Origin;
        drawable.Scale = Scale;
        drawable.Rotation = Rotation;
    }

    /// <summary>
    ///     Containers have a layout position independent of their pivot.
    ///     Always start from that position so repeated application does not accumulate offsets.
    /// </summary>
    public void ApplyAt(Drawable drawable, float x, float y)
    {
        Apply(drawable);
        drawable.Position = new ScalableVector2(x + Offset.X, y + Offset.Y);
    }

    /// <summary>
    ///     Convert a point in the parent to local coordinates for visibility calculations.
    ///     A collapsed axis has no visible area and cannot be inverted.
    /// </summary>
    public Vector2 ToLocal(Vector2 point, Vector2 size)
    {
        var pivot = size * Origin;
        var delta = point - Offset - pivot;
        var (sin, cos) = MathF.SinCos(Rotation);
        return pivot + new Vector2(
            Scale.X == 0 ? 0 : (delta.X * cos + delta.Y * sin) / Scale.X,
            Scale.Y == 0 ? 0 : (delta.Y * cos - delta.X * sin) / Scale.Y);
    }

    public static GameplayTransform Resolve(SkinV2GameplayTransformConfig? local,
        SkinV2GameplayTransformConfig? fallbacks, ref readonly GameplayTransform defaults)
    {
        var originX = ResolveOrigin(local?.OriginX, fallbacks?.OriginX, defaults.Origin.X);
        var originY = ResolveOrigin(local?.OriginY, fallbacks?.OriginY, defaults.Origin.Y);
        var offsetX = ResolveOffset(local?.OffsetX, fallbacks?.OffsetX, defaults.Offset.X);
        var offsetY = ResolveOffset(local?.OffsetY, fallbacks?.OffsetY, defaults.Offset.Y);
        var scaleX = ResolveScale(local?.ScaleX, fallbacks?.ScaleX, defaults.Scale.X);
        var scaleY = ResolveScale(local?.ScaleY, fallbacks?.ScaleY, defaults.Scale.Y);
        var rotation = ResolveRotation(local?.RotationDegree, fallbacks?.RotationDegree,
            defaults.Rotation);

        return new GameplayTransform(
            Offset: new Vector2(offsetX, offsetY),
            Origin: new Vector2(originX, originY),
            Scale: new Vector2(scaleX, scaleY),
            Rotation: rotation);
    }

    /// <summary>
    ///     Validate offset and take fallback / default values if needed
    /// </summary>
    private static float ResolveOffset(float? local, float? fallback, float defaultValue) =>
        local is >= -MaxOffset and <= MaxOffset ? local.Value :
        fallback is >= -MaxOffset and <= MaxOffset ? fallback.Value : defaultValue;

    /// <summary>
    ///     Validate origin and take fallback / default values if needed
    /// </summary>
    private static float ResolveOrigin(float? local, float? fallback, float defaultValue) =>
        local is >= 0 and <= 1 ? local.Value :
        fallback is >= 0 and <= 1 ? fallback.Value : defaultValue;

    /// <summary>
    ///     Validate scale and take fallback / default values if needed
    /// </summary>
    private static float ResolveScale(float? local, float? fallback, float defaultValue) =>
        local is >= 0 and <= 4096 ? local.Value :
        fallback is >= 0 and <= 4096 ? fallback.Value : defaultValue;

    /// <summary>
    ///     Convert skin degrees once. Runtime defaults are already in radians.
    /// </summary>
    private static float ResolveRotation(float? local, float? fallback, float defaultValue) =>
        local is >= -360 and <= 360 ? MathHelper.ToRadians(local.Value) :
        fallback is >= -360 and <= 360 ? MathHelper.ToRadians(fallback.Value) : defaultValue;
}