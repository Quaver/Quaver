using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;

namespace Quaver.Shared.Gameplay.Playfields;

internal class DrawableHitObject : Container
{
    public DrawableHitObject(GameplayPlayfieldLane lane)
    {
        Lane = lane;
        DestroyIfParentIsNull = false;
        UpdateWhenInvisible = false;
        Size = new ScalableVector2(lane.Layout.Width, lane.Layout.Width);
        Body = new GameplaySprite { Parent = this, UpdateWhenInvisible = false, };
        Tail = new GameplaySprite { Parent = this, UpdateWhenInvisible = false, };
        Head = new GameplaySprite { Parent = this };
        Head.Size = Tail.Size = Size;
        Head.Y = -Height / 2;
        Body.Width = Width;
    }

    public GameplayPlayfieldLane Lane { get; }

    public GameplayPlayfield Playfield => Lane.Playfield;
    public GameplayMap Map => Playfield.Map;
    public PlayfieldVisibilityTracker Tracker => Playfield.Tracker;
    public GameplayPlayfieldPresentation Presentation => Playfield.Presentation;
    private GameplayHitObject? Bound { get; set; }

    private GameplayHitObjectOptions? options;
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
            Tail.Sample(options.Tail, time);
        }

        UpdateTransform(note.GetBodyStartTime(Bound.Info.StartTime, time));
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
        Tail.Y = Lane.MsxToPixel(geometry.End) - Y - Tail.Height / 2;
        var a = Lane.MsxToPixel(geometry.Min);
        var b = Lane.MsxToPixel(geometry.Max);
        Body.Y = Math.Min(a, b) - Y;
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
        Body.Visible = Tail.Visible = Bound.Info.IsLongNote;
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