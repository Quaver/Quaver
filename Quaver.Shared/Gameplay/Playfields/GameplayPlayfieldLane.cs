using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.Gameplay.Rulesets.Keys.HitObjects;
using Wobble.Assets;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

using Wobble.Graphics;

internal class GameplayPlayfieldLane : Container
{
    public GameplayPlayfield Playfield { get; set; }
    public PlayfieldVisibilityTracker Tracker => Playfield.Tracker;

    private GameplayReceptor Receptor { get; set; }

    public TimingLineRenderer TimingLineRenderer { get; }

    public HitObjectRenderer HitObjectRenderer { get; private set; }

    public GameplayColumnLighting ColumnLighting { get; private set; }

    public Container HitContainer { get; private set; }

    public GameplayHitObjectOptions CreateHitObjectOptions(int snap, HitObjectType type)
    {
        return Playfield.Layout.CreateHitObjectOptions(Playfield.Map.KeyCount, Lane, snap, type);
    }

    private Stack<DrawableHitObject> Pool { get; } = new(InitialPoolCapacity);
    private const int InitialPoolCapacity = 16;

    public int Lane { get; }

    public GameplayPlayfieldLane(int lane, GameplayPlayfield playfield)
    {
        Lane = lane;
        Playfield = playfield;
        TimingLineRenderer = new TimingLineRenderer();
        Tracker.Entered += TrackerOnEntered;
    }

    private void TrackerOnEntered(GameplayHitObjectId obj)
    {
    }

    public float MsxToPixel(double msx)
    {
        throw new NotImplementedException();
    }
}

internal class DrawableHitObject : Container
{
    public DrawableHitObject(GameplayPlayfieldLane lane)
    {
        Lane = lane;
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
    public GameplayPlayfieldLayout Layout => Playfield.Layout;
    public GameplayMap Map => Playfield.Map;
    public PlayfieldVisibilityTracker Tracker => Playfield.Tracker;
    public PlayfieldPresentation Presentation => Playfield.Presentation;
    private GameplayHitObject? Bound { get; set; }

    private AnimatableSprite Head { get; set; }
    private AnimatableSprite Body { get; set; }
    private AnimatableSprite Tail { get; set; }


    /// <inheritdoc />
    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (Bound == null)
            return;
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
        Visible = true;

        ApplyOptions();
    }

    private void ApplyOptions()
    {
        Debug.Assert(Bound != null);
        var options =
            Lane.CreateHitObjectOptions(Playfield.Snaps.GetSnap(Bound.Id), Bound.Info.Type);
        throw new NotImplementedException();
    }

    public void Unbind()
    {
        Bound = null;
        Visible = false;
    }
}

internal class HitObjectRenderer : Container
{
}

internal class GameplayReceptor
{
}

internal class TimingLineRenderer
{
}

internal class GameplayColumnLighting
{
}