using System;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.V2.Gameplay;

namespace Quaver.Shared.Gameplay.Playfields.Layout;

internal readonly record struct GameplaySpriteBounds(float X, float Y, float Width, float Height);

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
    public GameplayTransform Transform { get; }
    public GameplayTransform HitLighting { get; }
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
        Transform = GameplayTransform.Resolve(lane, defaults, in GameplayTransform.Identity);
        HitLighting = GameplayTransform.Resolve(lane.HitLighting, defaults.HitLighting,
            in GameplayTransform.Identity);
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
                extent = Math.Max(extent, layout.Head.VerticalExtent(head));
                if (type is HitObjectVisualType.LongNote or HitObjectVisualType.LongMine)
                {
                    extent = Math.Max(extent, Math.Abs(layout.Body.Transform.Offset.Y));
                    if (!layout.DrawLongNoteEnd)
                        continue;
                    var tail = layout.Tail.Fit(options.Tail.FrameBounds, Width, NotePadding);
                    extent = Math.Max(extent, layout.Tail.VerticalExtent(tail));
                }
            }
        }

        return extent;
    }
}