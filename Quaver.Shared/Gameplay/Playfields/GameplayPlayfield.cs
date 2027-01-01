using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.V2.Gameplay;
using Quaver.Shared.Skinning.V2;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Window;

namespace Quaver.Shared.Gameplay.Playfields;

internal class GameplayPlayfield : Container
{
    private readonly TimingLineProjection timingLines = new();
    private readonly float visibilityDistance;
    private GameplayRuleset? Ruleset { get; }
    public double VisualTime { get; private set; }
    public GameplayMap Map { get; }
    public GameplayHitObjectSnaps Snaps { get; }
    public PlayfieldVisibilityTracker Tracker { get; }
    public GameplayScrollSettings Scroll { get; }
    public GameplayPlayfieldLayout Layout { get; }
    public GameplayPlayfieldSkin Skin { get; }
    public GameplayPlayfieldPresentation Presentation { get; }
    public GameplayPlayfieldLane[] Lanes { get; }

    public GameplayPlayfield(GameplayMap map, PlayfieldVisibilityIndex visibility,
        SkinStoreV2Lease skin, GameplayScrollSettings scroll, ScrollDirection direction,
        GameplayRuleset? ruleset = null)
        : this(map, visibility, skin.Config.Screens.Gameplay,
            path => TextureRegion.From(skin.LoadTexture(path, WobbleAssets.WhiteBox)),
            scroll, direction, ruleset)
    {
    }

    /// <summary>
    ///     Allow previews to supply isolated layout and texture data without modifying the active skin.
    ///     The caller owns the textures for the lifetime of the playfield.
    /// </summary>
    internal GameplayPlayfield(GameplayMap map, PlayfieldVisibilityIndex visibility,
        SkinV2GameplayConfig config, Func<string, TextureRegion> load,
        GameplayScrollSettings scroll, ScrollDirection direction, GameplayRuleset? ruleset = null)
    {
        if (ruleset != null && !ReferenceEquals(ruleset.Map, map))
            throw new System.ArgumentException("Playfield and ruleset must share a map.",
                nameof(ruleset));

        Ruleset = ruleset;
        Map = map;
        Snaps = new GameplayHitObjectSnaps(map);
        Tracker = visibility.CreateTracker();
        Scroll = scroll;
        var presets = GameplayPlayfieldSkin.ResolvePresets(map, config);
        Layout = new GameplayPlayfieldLayout(config, presets, direction);
        Skin = new GameplayPlayfieldSkin(presets, config, load);
        visibilityDistance = Layout.GetVisibilityDistance(Skin);
        Size = new ScalableVector2(Layout.Width, GameplayPlayfieldLayout.Height);
        Pivot = Vector2.Zero;
        Scale = new Vector2(WindowManager.BaseToVirtualRatio);
        // Keep screen scaling on the outer container, independent of the skin pivot.
        var content = new Container { Parent = this, Size = Size, DrawIfOffScreen = true };
        Layout.Transform.ApplyAt(content, 0, 0);
        Presentation = new GameplayPlayfieldPresentation(map.Objects.Length);
        Lanes = new GameplayPlayfieldLane[map.LaneCount];
        for (var i = 0; i < Lanes.Length; i++)
        {
            Lanes[i] = new GameplayPlayfieldLane(i, this) { Parent = content };
        }

        if (Ruleset != null)
        {
            Ruleset.JudgementApplied += Presentation.Apply;
            Ruleset.MineExpired += Presentation.ExpireMine;
        }

        Tracker.Entered += TrackerOnEntered;
        Tracker.Exited += TrackerOnExited;
    }

    /// <summary>
    ///     Advance before updating the drawable tree. Each view supplies its own visual time.
    /// </summary>
    public void AdvanceTo(double visualTime, double rate)
    {
        // ReSharper disable once CompareOfFloatsByEqualityOperator
        if (rate != Scroll.Rate)
            Scroll.Update(Scroll.Speed, rate, Scroll.RateNormalization);

        VisualTime = visualTime;
        Tracker.AdvanceTo(visualTime, visibilityDistance / Scroll.PixelsPerMsx);
        var enabled = Layout.TimingLineThickness > 0 && Skin.TimingLineColor.A > 0 &&
                      (ConfigManager.DisplayTimingLines?.Value ?? true);
        timingLines.Update(Tracker, Scroll.PixelsPerMsx, enabled);
        foreach (var lane in Lanes)
            lane.TimingLineRenderer.Synchronize(timingLines.Positions);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        if (Ruleset != null)
        {
            Ruleset.JudgementApplied -= Presentation.Apply;
            Ruleset.MineExpired -= Presentation.ExpireMine;
        }

        base.Dispose();
        Tracker.Entered -= TrackerOnEntered;
        Tracker.Exited -= TrackerOnExited;
    }

    private void TrackerOnEntered(GameplayHitObjectId id)
    {
        var obj = Map[id];
        var lane = obj.Info.Lane - 1;
        Lanes[lane].Bind(id);
    }

    private void TrackerOnExited(GameplayHitObjectId id)
    {
        var obj = Map[id];
        var lane = obj.Info.Lane - 1;
        Lanes[lane].Unbind(id);
    }
}