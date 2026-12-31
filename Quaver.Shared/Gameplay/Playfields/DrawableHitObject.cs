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
        Head = new AnimatableSprite([TextureRegion.From(WobbleAssets.WhiteBox)]) { Parent = this };
        Body = new AnimatableSprite([TextureRegion.From(WobbleAssets.WhiteBox)])
        {
            Parent = this, UpdateWhenInvisible = false,
        };
        Tail = new AnimatableSprite([TextureRegion.From(WobbleAssets.WhiteBox)])
        {
            Parent = this, UpdateWhenInvisible = false,
        };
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
        Y = Lane.MsxToPixel(PositionInTrack.Start);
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
        var options = Playfield.Skin.GetHitObjectOptions(
            Lane.Index, Playfield.Snaps.GetSnap(Bound.Id), Bound.Info.Type);
        Head.ReplaceFrames(options.Head.Textures);
        Body.Visible = Tail.Visible = Bound.Info.IsLongNote;
        if (Bound.Info.IsLongNote)
        {
            Body.ReplaceFrames(options.Body.Textures);
            Tail.ReplaceFrames(options.Tail.Textures);
        }
    }

    public void Unbind()
    {
        Bound = null;
        Visible = false;
        Parent = null;
    }
}