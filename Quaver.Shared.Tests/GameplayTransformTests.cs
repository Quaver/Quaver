using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayTransformTests
{
    [Fact]
    public void ContainerTransformInheritsValidFieldsAndDoesNotAccumulate()
    {
        var defaults = new SkinV2GameplayTransformConfig { ScaleX = 2, ScaleY = 3, RotationDegree = 90 };
        var local = new SkinV2GameplayTransformConfig
        {
            ScaleX = -1, ScaleY = 0.5f, RotationDegree = float.NaN, OffsetX = 7, OriginY = 0
        };
        var transform = GameplayTransform.Resolve(local, defaults, in GameplayTransform.Identity);
        var container = new Container();
        try
        {
            transform.ApplyAt(container, 10, 20);
            transform.ApplyAt(container, 10, 20);
            Assert.Equal(17, container.X);
            Assert.Equal(20, container.Y);
            Assert.Equal(new Vector2(2, 0.5f), container.Scale);
            Assert.Equal(new Vector2(0.5f, 0), container.Pivot);
            Assert.Equal(MathHelper.PiOver2, container.Rotation, 5);
        }
        finally
        {
            container.Destroy();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(-39)]
    [InlineData(173)]
    public void ExtentMatchesTransformedCorners(float degrees)
    {
        var transform = new GameplayTransform(new Vector2(8, -31), new Vector2(0.25f, 1),
            new Vector2(2, 0.75f), MathHelper.ToRadians(degrees));
        var placement = new GameplaySpritePlacement(transform, false);
        var bounds = placement.Fit(new Rectangle(0, 0, 100, 20), 100);
        var expected = 0f;
        foreach (var x in new[] { -25, 75 })
        foreach (var y in new[] { -20, 0 })
        {
            var corner = Vector2.Transform(new Vector2(x, y) * transform.Scale,
                Matrix.CreateRotationZ(transform.Rotation)) + transform.Offset;
            expected = Math.Max(expected, Math.Abs(corner.Y));
        }
        Assert.InRange(Math.Abs(expected - placement.VerticalExtent(bounds)), 0, 0.0001f);
    }

    [Fact]
    public void TailFlipComposesWithReversalAndPooledSpriteResets()
    {
        var placement = GameplaySpritePlacement.Resolve(null,
            new SkinV2GameplaySpriteConfig { FlipOnUpscroll = true, ScaleX = 2, RotationDegree = 90 });
        Assert.Equal(SpriteEffects.FlipVertically, placement.GetEffects(ScrollDirection.Down, true));
        Assert.Equal(SpriteEffects.None, placement.GetEffects(ScrollDirection.Up, true));
        var sprite = new Sprite();
        try
        {
            placement.Apply(sprite, Rectangle.Empty, 64, direction: ScrollDirection.Up);
            Assert.Equal(SpriteEffects.FlipVertically, sprite.SpriteEffect);
            GameplaySpritePlacement.Resolve(null, null).Apply(sprite, Rectangle.Empty, 64);
            Assert.Equal(SpriteEffects.None, sprite.SpriteEffect);
            Assert.Equal(Vector2.One, sprite.Scale);
            Assert.Equal(0, sprite.Rotation);
        }
        finally
        {
            sprite.Destroy();
        }
    }

    [Fact]
    public void HiddenTailDoesNotInflateCullingOrDetermineClipping()
    {
        var config = new SkinV2GameplayConfig();
        var hold = config.DefaultLane.LongNote;
        hold.DrawLongNoteEnd = false;
        hold.Tail.OffsetY = 2000;
        hold.Head.ScaleX = 3;
        hold.Head.RotationDegree = 90;
        SkinV2GameplayLaneConfig[] presets = [new()];
        var skin = new GameplayPlayfieldSkin(presets, config, _ => default);
        var layout = new GameplayPlayfieldLayout(config, presets, ScrollDirection.Down);
        Assert.Equal(960 + 96, layout.GetVisibilityDistance(skin), 3);
        var parts = layout.Lanes[0].GetNoteLayout(HitObjectVisualType.LongNote);
        Assert.False(parts.DrawLongNoteEnd);
        var held = new NotePresentation(HitObjectState.Holding);
        Assert.Equal(500, held.GetBodyStartTime(100, 500, parts.ShrinkOnHold));
        Assert.Equal(100, held.GetBodyStartTime(100, 500, false));
        Assert.Equal(100, new NotePresentation(HitObjectState.Missed, 450).GetBodyStartTime(100, 500, false));
    }

    [Fact]
    public void ProjectionIncludesNewlyVisibleLinesAfterScalingAndLaneOffset()
    {
        var config = new SkinV2GameplayConfig();
        config.Playfield.ScaleY = 0.5f;
        config.DefaultLane.OffsetY = 10;
        var layout = new GameplayPlayfieldLayout(config, [new()], ScrollDirection.Up);
        var lane = layout.Lanes[0];
        Assert.Equal((-550f, 1610f), layout.VisibleRange(lane));
        var renderer = new TimingLineRenderer(lane, layout, Color.White);
        try
        {
            renderer.Synchronize([1200, 1600]);
            Assert.Single(renderer.Children);
        }
        finally
        {
            renderer.Destroy();
        }
    }
}
