using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics.Sprites;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayLaneLayoutTests
{
    private static GameplaySpritePlacement Placement(float x, float y, float originX, float originY) =>
        new(new GameplayTransform(new Vector2(x, y), new Vector2(originX, originY), Vector2.One, 0), false);

    [Fact]
    public void OffsetLimitsAreInclusiveAndFallbackIsPerAxis()
    {
        const int limit = SkinV2GameplayTransformConfig.MaxOffset;
        var defaults = new SkinV2GameplaySpriteConfig { OffsetX = 10, OffsetY = 20, OriginY = 0.25f };
        var local = new SkinV2GameplaySpriteConfig { OffsetX = -limit, OffsetY = limit };
        Assert.Equal(Placement(-limit, limit, 0.5f, 0.25f),
            GameplaySpritePlacement.Resolve(local, defaults));

        local.OffsetX = -limit - 1;
        local.OffsetY = 0;
        Assert.Equal(Placement(10, 0, 0.5f, 0.25f),
            GameplaySpritePlacement.Resolve(local, defaults));

        local.OffsetY = limit + 1;
        Assert.Equal(Placement(0, 0, 0.5f, 0.5f),
            GameplaySpritePlacement.Resolve(local, null));
    }

    [Fact]
    public void InvalidOriginsInheritPerAxisAndExplicitZeroOverridesDefaults()
    {
        var defaults = new SkinV2GameplaySpriteConfig { OriginX = 0.25f, OriginY = 0.75f };
        var local = new SkinV2GameplaySpriteConfig { OriginX = -1, OriginY = 0 };
        Assert.Equal(Placement(0, 0, 0.25f, 0),
            GameplaySpritePlacement.Resolve(local, defaults));
        local.OriginX = 1;
        local.OriginY = 2;
        Assert.Equal(Placement(0, 0, 1, 0.75f),
            GameplaySpritePlacement.Resolve(local, defaults));
    }

    [Theory]
    [InlineData(0, 1, 32, -14)]
    [InlineData(0.5f, 0.5f, 4, -7)]
    [InlineData(1, 0, -24, 0)]
    public void ApplyKeepsPivotOnTargetAcrossRebinding(float originX, float originY,
        float left, float top)
    {
        var sprite = new Sprite();
        try
        {
            var frame = new Rectangle(0, 0, 128, 32);
            var placement = Placement(2, -3, originX, originY);
            placement.Apply(sprite, frame, 64, padding: 4, baseX: 10, baseY: 960);
            Assert.Equal(10 + 2 + left, sprite.X);
            Assert.Equal(960 - 3 + top, sprite.Y);
            Assert.Equal(new Vector2(originX, originY), sprite.Pivot);
            Assert.Equal(44, sprite.X + sprite.Width * sprite.Pivot.X);
            Assert.Equal(957, sprite.Y + sprite.Height * sprite.Pivot.Y);

            GameplaySpritePlacement.Resolve(null, null).Apply(sprite, frame, 64);
            Assert.Equal(new Vector2(0.5f), sprite.Pivot);
            Assert.Equal(0, sprite.X);
            Assert.Equal(-8, sprite.Y);
        }
        finally
        {
            sprite.Destroy();
        }
    }

    [Fact]
    public void UsesFrameAspectRatioAndIndependentOrigins()
    {
        var config = new SkinV2GameplayConfig();
        config.DefaultLane.Receptor.OffsetY = 5;
        config.DefaultLane.NotePadding = 4;
        config.DefaultLane.LongNote.Head.OffsetX = 2;
        var preset = new SkinV2GameplayLaneConfig();
        preset.Receptor.OriginY = 1;
        preset.LongNote.Head.OffsetY = -3;
        preset.LongNote.Tail.OriginY = 0;
        preset.LongNote.Body.OffsetY = 2;
        preset.HitLighting.OffsetY = 11;
        var layout = new GameplayPlayfieldLayout(config, [preset], ScrollDirection.Down);
        var lane = layout.Lanes[0];
        var parts = lane.GetNoteLayout(HitObjectVisualType.LongNote);
        var sheet = new GameplayTextureRow("bar.png", 4, 9, 5);
        var frame = sheet.FrameBounds(new Rectangle(0, 0, 512, 288), 2);
        Assert.Equal(new GameplaySpriteBounds(6, -10, 56, 14), parts.Head.Fit(frame, lane.Width, lane.NotePadding));
        Assert.Equal(new GameplaySpriteBounds(4, 0, 56, 14), parts.Tail.Fit(frame, lane.Width, lane.NotePadding));
        Assert.Equal(2, parts.Body.Transform.Offset.Y);
        Assert.Equal(-11, lane.Receptor.Fit(frame, lane.Width).Y);
        Assert.Equal(-59, lane.Receptor.Fit(new Rectangle(0, 0, 64, 64), lane.Width).Y);
        Assert.Equal(11, lane.HitLighting.Offset.Y);
        Assert.Equal(960, lane.HitPositionY);
        Assert.Equal(0, layout.TimingLineOffsetY);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FillsOnlyGapsBetweenMatchingDirections(bool fill)
    {
        var config = new SkinV2GameplayConfig();
        config.Playfield.LaneSpacing = 5;
        config.Playfield.TimingLine.FillLaneSpacing = fill;
        var layout = new GameplayPlayfieldLayout(config, [new(), new() { Width = 93 }, new(), new()],
            ScrollDirection.Split);
        var lanes = layout.Lanes;
        for (var i = 1; i < lanes.Length; i++)
        {
            var left = lanes[i - 1];
            var right = lanes[i];
            var gap = right.X + right.TimingLineX - (left.X + left.TimingLineX + left.TimingLineWidth);
            Assert.Equal(fill && i != 2 ? 0 : 5, gap);
        }
    }

    [Fact]
    public void VisibilityIncludesOffsetTailAndLineThickness()
    {
        var config = new SkinV2GameplayConfig();
        config.DefaultLane.LongNote.Tail.OffsetY = -200;
        var presets = new[] { config.DefaultLane };
        var skin = new GameplayPlayfieldSkin(presets, config, _ => default);
        var layout = new GameplayPlayfieldLayout(config, presets, ScrollDirection.Up);
        Assert.Equal(960 + 200 + 32, layout.GetVisibilityDistance(skin));
        config.Playfield.TimingLine.OffsetY = 250;
        config.Playfield.TimingLine.Thickness = 10;
        layout = new GameplayPlayfieldLayout(config, presets, ScrollDirection.Up);
        Assert.Equal(960 + 250 + 5, layout.GetVisibilityDistance(skin));
    }

    [Fact]
    public void TimingLinesCollapseAtZeroSsfAndRecoverAfterSeek()
    {
        var qua = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        qua.TimingPoints.Add(new() { StartTime = 0, Bpm = 240, Signature = TimeSignature.Quadruple });
        qua.HitObjects.Add(new() { Lane = 1, StartTime = 5000 });
        qua.DefaultScrollGroup.ScrollSpeedFactors.Add(new() { StartTime = 500, Multiplier = 1 });
        qua.DefaultScrollGroup.ScrollSpeedFactors.Add(new() { StartTime = 1500, Multiplier = -1 });
        var tracker = new PlayfieldVisibilityIndex(new GameplayMap(qua)).CreateTracker();
        var projection = new TimingLineProjection();
        tracker.AdvanceTo(1000, 1500);
        projection.Update(tracker, 0.5, true);
        Assert.Equal(0, Assert.Single(projection.Positions));
        tracker.AdvanceTo(2000, 1500);
        projection.Update(tracker, 0.5, true);
        Assert.Equal(new float[] { 500, 0, -500 }, projection.Positions);
        tracker.AdvanceTo(0, 1500);
        projection.Update(tracker, 0.5, true);
        Assert.Equal(new float[] { 0, 500 }, projection.Positions);
        projection.Update(tracker, 0.5, false);
        Assert.Empty(projection.Positions);
    }

    [Fact]
    public void RendererCentersClipsAndReusesSegments()
    {
        var config = new SkinV2GameplayConfig();
        config.Playfield.TimingLine.OffsetY = 3;
        config.Playfield.TimingLine.Thickness = 4;
        var layout = new GameplayPlayfieldLayout(config, [new(), new()], ScrollDirection.Alternate);
        foreach (var lane in layout.Lanes)
        {
            var renderer = new TimingLineRenderer(lane, layout, Color.Red);
            try
            {
                renderer.Synchronize([-2000, 50, 80, 2000]);
                Assert.Equal(2, renderer.Children.Count);
                var first = Assert.IsType<Sprite>(renderer.Children[0]);
                Assert.Equal(lane.HitPositionY + 3, renderer.Y);
                Assert.Equal(lane.Direction == ScrollDirection.Down ? -52 : 48, first.Y);
                Assert.Equal(Color.Red, first.Tint);
                Assert.Equal(4, first.Height);
                renderer.Synchronize([]);
                Assert.All(renderer.Children, sprite => Assert.False(sprite.Visible));
                renderer.Synchronize([0]);
                Assert.Same(first, renderer.Children[0]);
                Assert.True(first.Visible);
                Assert.False(renderer.Children[1].Visible);
                Assert.Equal(-2, first.Y);
            }
            finally
            {
                renderer.Destroy();
            }
        }
    }
}
