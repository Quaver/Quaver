using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

internal class DrawableHitObject : Container
{
    public DrawableHitObject(GameplayPlayfieldLane lane)
    {
        Lane = lane;
        DestroyIfParentIsNull = false;
        UpdateWhenInvisible = false;
        Size = new ScalableVector2(lane.Layout.Width, lane.Layout.Width);
        Body = new AnimatableSprite([TextureRegion.From(WobbleAssets.WhiteBox)])
        {
            Parent = this, UpdateWhenInvisible = false,
        };
        Tail = new AnimatableSprite([TextureRegion.From(WobbleAssets.WhiteBox)])
        {
            Parent = this, UpdateWhenInvisible = false,
        };
        Head = new AnimatableSprite([TextureRegion.From(WobbleAssets.WhiteBox)]) { Parent = this };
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

    private AnimatableSprite Head { get; }
    private AnimatableSprite Body { get; }
    private AnimatableSprite Tail { get; }


    /// <inheritdoc />
    public override void Update(GameTime gameTime)
    {
        if (Bound == null)
            return;
        UpdateTransform();
        base.Update(gameTime);
    }

    private void UpdateTransform()
    {
        Debug.Assert(Bound != null);
        if (!Bound.Info.IsLongNote)
        {
            Y = Lane.MsxToPixel(PositionInTrack.Start);
            return;
        }

        var from = Presentation.GetNote(Bound.Id).HeldTime ?? Bound.Info.StartTime;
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
        Visible = true;

        ApplyOptions();
    }

    private void ApplyOptions()
    {
        Debug.Assert(Bound != null);
        var type = GameplayLaneSkin.VisualType(Bound.Info.Type, Bound.Info.IsLongNote);
        var options = Lane.Skin.GetHitObjectOptions(Playfield.Snaps.GetSnap(Bound.Id), type);
        Head.ReplaceFrames(options.Head);
        Body.Visible = Tail.Visible = Bound.Info.IsLongNote;
        if (Bound.Info.IsLongNote)
        {
            Body.ReplaceFrames(options.Body);
            Tail.ReplaceFrames(options.Tail);
        }
    }

    public void Unbind()
    {
        Bound = null;
        Visible = false;
        Parent = null;
    }
}
