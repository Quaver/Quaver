using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;

namespace Quaver.Shared.Gameplay.Playfields;

internal class DrawableHitObject : Container
{
    public DrawableHitObject(GameplayPlayfieldLane lane)
    {
        Lane = lane;
        // A tail or offset sprite can still be visible after its head leaves the viewport.
        DrawIfOffScreen = true;
        DestroyIfParentIsNull = false;
        UpdateWhenInvisible = false;
        Size = new ScalableVector2(lane.Layout.Width, lane.Layout.Width);
        Body = new GameplaySprite { Parent = this, UpdateWhenInvisible = false, };
        Tail = new GameplaySprite { Parent = this, UpdateWhenInvisible = false, };
        Head = new GameplaySprite { Parent = this };
    }

    public GameplayPlayfieldLane Lane { get; }

    public GameplayPlayfield Playfield => Lane.Playfield;
    public GameplayMap Map => Playfield.Map;
    public PlayfieldVisibilityTracker Tracker => Playfield.Tracker;
    public GameplayPlayfieldPresentation Presentation => Playfield.Presentation;
    private GameplayHitObject? Bound { get; set; }

    private GameplayHitObjectOptions? options;
    private float tailOffsetY;
    private GameplayNoteLayout parts;
    private GameplaySprite Head { get; }
    private GameplaySprite Body { get; }
    private GameplaySprite Tail { get; }


    /// <inheritdoc />
    public override void Update(GameTime gameTime)
    {
        if (Bound == null)
            return;
        UpdatePresentation();
        base.Update(gameTime);
    }

    private void UpdatePresentation()
    {
        Debug.Assert(Bound != null && options != null);
        ref readonly var note = ref Presentation.GetNote(Bound.Id);
        Visible = note.State != HitObjectState.Complete;
        if (!Visible)
            return;

        var time = Playfield.VisualTime;
        Head.Sample(options.Head, time);
        var tint = note.State == HitObjectState.Missed ? Lane.Skin.MissedTint : Color.White;
        Head.Tint = Body.Tint = Tail.Tint = tint;
        if (Bound.Info.IsLongNote)
        {
            Body.Sample(options.Body, time);
            if (Tail.Visible)
                Tail.Sample(options.Tail, time);
        }

        UpdateTransform(note.GetBodyStartTime(Bound.Info.StartTime, time, parts.ShrinkOnHold));
    }

    private void UpdateTransform(double from)
    {
        Debug.Assert(Bound != null);
        if (!Bound.Info.IsLongNote)
        {
            Y = Lane.MsxToPixel(PositionInTrack.Start);
            return;
        }

        var geometry = GetLongNoteGeometry(from);
        Y = Lane.MsxToPixel(geometry.Start);
        if (Tail.Visible)
        {
            Tail.Y = Lane.MsxToPixel(geometry.End) - Y + tailOffsetY;
            Tail.SpriteEffect =
                parts.Tail.GetEffects(Lane.Layout.Direction, geometry.IsEndReversed);
        }

        var a = Lane.MsxToPixel(geometry.Min);
        var b = Lane.MsxToPixel(geometry.Max);
        Body.Y = Math.Min(a, b) - Y + parts.Body.Transform.Offset.Y;
        Body.Height = Math.Abs(b - a);
    }

    private NotePosition PositionInTrack =>
        Tracker.GetPosition(Bound!.Id);

    private LongNoteGeometry GetLongNoteGeometry(double fromTime) =>
        Tracker.GetLongNoteGeometry(Bound!.Id, fromTime);

    public void Bind(GameplayHitObjectId id)
    {
        if (Bound != null)
            throw new InvalidOperationException("Rebinding note");

        Bound = Map[id];
        Parent = Lane.HitObjectRenderer;
        var type = GameplayLaneSkin.VisualType(Bound.Info.Type, Bound.Info.IsLongNote);
        options = Lane.Skin.GetHitObjectOptions(Playfield.Snaps.GetSnap(Bound.Id), type);
        var layout = Lane.Layout;
        parts = layout.GetNoteLayout(type);
        parts.Head.Apply(Head, options.Head.FrameBounds, layout.Width, layout.NotePadding,
            direction: layout.Direction);
        Body.Visible = Bound.Info.IsLongNote;
        Tail.Visible = Body.Visible && parts.DrawLongNoteEnd;
        if (Bound.Info.IsLongNote)
        {
            if (Tail.Visible)
            {
                parts.Tail.Apply(Tail, options.Tail.FrameBounds, layout.Width, layout.NotePadding,
                    direction: layout.Direction);
                tailOffsetY = Tail.Y;
            }

            // The track extrema own the vertical span, even through SV reversals.
            var body = parts.Body.Transform;
            Body.Width = layout.Width - 2 * layout.NotePadding;
            Body.X = layout.NotePadding + body.Offset.X;
            Body.Pivot = body.Origin;
            Body.Scale = new Vector2(body.Scale.X, 1);
            Body.SpriteEffect = parts.Body.GetEffects(layout.Direction);
        }

        UpdatePresentation();
    }

    public void Unbind()
    {
        Bound = null;
        options = null;
        Visible = false;
        Parent = null;
    }
}