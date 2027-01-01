using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using static Quaver.Shared.Screens.V2.Gameplay.SkinV2GameplayOffsetConfig;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>
///     Places a sprite relative to a target such as a receptor or a moving note head.
/// </summary>
internal readonly record struct GameplaySpritePlacement(
    float X,
    float Y,
    float OriginX,
    float OriginY)
{
    /// <summary>
    ///     Resolve each field independently so a preset can override one axis while
    ///     keeping the default origin and the other axis.
    /// </summary>
    public static GameplaySpritePlacement Resolve(SkinV2GameplayOffsetConfig? local,
        SkinV2GameplayOffsetConfig? defaults)
    {
        var originX = Origin((local as SkinV2GameplaySpriteConfig)?.OriginX,
            (defaults as SkinV2GameplaySpriteConfig)?.OriginX);
        var originY = Origin((local as SkinV2GameplaySpriteConfig)?.OriginY,
            (defaults as SkinV2GameplaySpriteConfig)?.OriginY);
        var offsetX = Offset(local?.OffsetX, defaults?.OffsetX);
        var offsetY = Offset(local?.OffsetY, defaults?.OffsetY);

        return new GameplaySpritePlacement(offsetX, offsetY, originX, originY);
    }

    /// <summary>
    ///     Validate offset and take fallback / default values if needed
    /// </summary>
    private static float Offset(float? local, float? fallback) =>
        local is >= -MaxOffset and <= MaxOffset ? local.Value :
        fallback is >= -MaxOffset and <= MaxOffset ? fallback.Value : 0;

    /// <summary>
    ///     Validate origin and take fallback / default values if needed
    /// </summary>
    private static float Origin(float? local, float? fallback) =>
        local is >= 0 and <= 1 ? local.Value :
        fallback is >= 0 and <= 1 ? fallback.Value : 0.5f;

    /// <summary>
    ///     Fit one animation frame between the lane insets, preserving its aspect ratio.
    ///     X is relative to the left edge of the lane. Y is relative to the target,
    ///     so the caller can move the target without recomputing the sprite bounds.
    /// </summary>
    public GameplaySpriteBounds Fit(Rectangle frame, float laneWidth, float padding = 0)
    {
        var width = laneWidth - 2 * padding;
        var height = frame.Width > 0 ? width * frame.Height / frame.Width : width;
        // The drawable uses its top-left corner. For a centered 16-unit bar at
        // OffsetY = 3, the top is 3 - 16 * 0.5 = -5 relative to the target.
        return new GameplaySpriteBounds(
            laneWidth / 2 + X - width * OriginX, Y - height * OriginY,
            width, height);
    }

    /// <summary>
    ///     Align the image origin with the lane center and target Y, plus the offsets.
    ///     Use that same point as the pivot so scaling and rotation preserve its position.
    /// </summary>
    public void Apply(Sprite sprite, Rectangle frame, float laneWidth, float padding = 0,
        float baseX = 0, float baseY = 0)
    {
        var bounds = Fit(frame, laneWidth, padding);
        sprite.Size = new ScalableVector2(bounds.Width, bounds.Height);
        sprite.Position = new ScalableVector2(baseX + bounds.X, baseY + bounds.Y);
        sprite.Pivot = new Vector2(OriginX, OriginY);
    }
}

internal readonly record struct GameplaySpriteBounds(float X, float Y, float Width, float Height)
{
    /// <summary>
    ///     Distance to the farther edge, even when both edges are on one side of the target.
    /// </summary>
    public float VerticalExtent => Math.Max(Math.Abs(Y), Math.Abs(Y + Height));
}

internal readonly record struct GameplayNoteLayout(
    GameplaySpritePlacement Head,
    GameplaySpritePlacement Body,
    GameplaySpritePlacement Tail)
{
    public GameplayNoteLayout(SkinV2GameplayHitObjectConfig? local,
        SkinV2GameplayHitObjectConfig? defaults)
        : this(GameplaySpritePlacement.Resolve(local?.Head, defaults?.Head),
            GameplaySpritePlacement.Resolve(local?.Body, defaults?.Body),
            GameplaySpritePlacement.Resolve(local?.Tail, defaults?.Tail))
    {
    }
}

/// <summary>
///     Geometry for one logical lane. HitPositionY is the common scroll origin.
///     Each visual applies its own offset without moving that origin for other visuals.
/// </summary>
internal sealed class GameplayLaneLayout
{
    private readonly GameplayNoteLayout[] notes;
    public float X { get; }
    public float Width { get; }
    public float HitPositionY { get; }
    public ScrollDirection Direction { get; }
    public float NotePadding { get; }
    public GameplaySpritePlacement Receptor { get; }
    public GameplaySpritePlacement Lighting { get; }
    public GameplaySpritePlacement HitLighting { get; }
    public float TimingLineX { get; }
    public float TimingLineWidth { get; }

    public GameplayLaneLayout(float x, float width, float hitY, ScrollDirection direction,
        SkinV2GameplayLaneConfig lane, SkinV2GameplayLaneConfig defaults, float leftFill,
        float rightFill)
    {
        X = x;
        Width = width;
        HitPositionY = hitY;
        Direction = direction;
        TimingLineX = -leftFill;
        TimingLineWidth = width + leftFill + rightFill;
        var padding = lane.NotePadding ?? defaults.NotePadding ?? 0;
        NotePadding = padding >= 0 && padding * 2 < width ? padding : 0;
        Receptor = GameplaySpritePlacement.Resolve(lane.Receptor, defaults.Receptor);
        Lighting = GameplaySpritePlacement.Resolve(lane.Lighting, defaults.Lighting);
        HitLighting = GameplaySpritePlacement.Resolve(lane.HitLighting, defaults.HitLighting);
        notes = new GameplayNoteLayout[4];
        notes[(int)HitObjectVisualType.Note] = new(lane.Note, defaults.Note);
        notes[(int)HitObjectVisualType.LongNote] = new(lane.LongNote, defaults.LongNote);
        notes[(int)HitObjectVisualType.Mine] = new(lane.Mine, defaults.Mine);
        notes[(int)HitObjectVisualType.LongMine] = new(lane.LongMine, defaults.LongMine);
    }

    public GameplayNoteLayout GetNoteLayout(HitObjectVisualType type) => notes[(int)type];

    /// <summary>
    ///  Msx -> pixels. Adjusts the sign depending on scroll direction.
    /// </summary>
    public float MsxToPixel(double msx, double pixelsPerMsx) =>
        (float)(msx * (Direction == ScrollDirection.Down ? -pixelsPerMsx : pixelsPerMsx));

    /// <summary>
    ///     Find the extra visibility margin needed by the tallest or most displaced
    ///     snap variant. The tracker already covers the full long note interval,
    ///     so only the body offset can extend it beyond the tracked endpoints.
    /// </summary>
    public float NoteExtent(GameplayLaneSkin skin)
    {
        var extent = 0f;
        for (var i = 0; i < notes.Length; i++)
        {
            var type = (HitObjectVisualType)i;
            var layout = notes[i];
            for (var snap = 0; snap < GameplayLaneSkin.SnapCount; snap++)
            {
                var options = skin.GetHitObjectOptions(snap, type);
                var head = layout.Head.Fit(options.Head.FrameBounds, Width, NotePadding);
                extent = Math.Max(extent, head.VerticalExtent);
                if (type is HitObjectVisualType.LongNote or HitObjectVisualType.LongMine)
                {
                    var tail = layout.Tail.Fit(options.Tail.FrameBounds, Width, NotePadding);
                    extent = Math.Max(extent,
                        Math.Max(tail.VerticalExtent, Math.Abs(layout.Body.Y)));
                }
            }
        }

        return extent;
    }
}