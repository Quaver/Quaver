using Microsoft.Xna.Framework;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class DrawableTransformTests
{
    private sealed class Probe : Container
    {
        public int Measurements { get; private set; }

        protected override void OnRectangleRecalculated() => Measurements++;
    }

    [Fact]
    public void WritesCoalesceUntilReadAndLeaveSiblingsPendingUntilUpdate()
    {
        var root = new Probe();
        try
        {
            var lane = new Probe { Parent = root };
            var note = new Probe { Parent = lane, X = 11, Y = 13 };
            var sibling = new Probe { Parent = root };
            root.Update(new GameTime());
            Assert.Equal(1, note.Measurements);
            root.X = 80;
            root.Y = 90;
            root.Scale = new Vector2(1.5f, 0.7f);
            root.Rotation = 0.3f;
            lane.Rotation = -0.3f;
            Assert.Equal(1, root.Measurements);
            Assert.Equal(1, note.Measurements);

            var point = note.ScreenQuad.TopLeft;
            Assert.Equal(lane.LocalToScreen(new Vector2(11, 13)), point);
            Assert.Equal(point, note.AbsolutePosition);
            Assert.Equal(2, root.Measurements);
            Assert.Equal(2, lane.Measurements);
            Assert.Equal(2, note.Measurements);
            Assert.Equal(1, sibling.Measurements);
            root.Update(new GameTime());
            Assert.Equal(2, sibling.Measurements);
            Assert.Equal(2, note.Measurements);
        }
        finally
        {
            root.Destroy();
        }
    }

    [Fact]
    public void ReparentingAnUnresolvedSubtreeUsesItsNewParent()
    {
        var root = new Container();
        try
        {
            var a = new Container { Parent = root, X = 10 };
            var b = new Container { Parent = root, X = 300 };
            var lane = new Container { Parent = a, X = 5 };
            var note = new Sprite { Parent = lane, X = 2, Width = 12, Height = 5 };
            Assert.Equal(17, note.ScreenRectangle.X);
            a.X = 20;
            lane.Parent = b;
            b.X = 400;
            Assert.Equal(407, note.WorldTransform.Translation.X);
            Assert.Equal(419, note.ScreenMinimumBoundingRectangle.Right);
            b.Scale = new Vector2(2);
            Assert.Equal(new Vector2(2), note.AbsoluteScale);
            Assert.Equal(24, note.ScreenRectangle.Width);
        }
        finally
        {
            root.Destroy();
        }
    }

    [Fact]
    public void OppositeAnglesDoNotMakeShearedTextEligibleForPixelSnapping()
    {
        var parent = new Container { Scale = new Vector2(2, 1), Rotation = 0.45f };
        try
        {
            var label = new Sprite
            {
                Parent = parent, SnapToPixel = true, Width = 200, Height = 40, Rotation = -0.45f
            };
            Assert.Equal(0, label.AbsoluteRotation);
            Assert.False(label.ScreenQuad.IsAxisAligned);
            parent.Scale = Vector2.One;
            Assert.True(label.ScreenQuad.IsAxisAligned);
            label.SpriteRotation = 0.2f;
            Assert.False(label.ScreenQuad.IsAxisAligned);
        }
        finally
        {
            parent.Destroy();
        }
    }

    private sealed class DrawProbe : Sprite
    {
        public int Draws { get; private set; }
        public bool Clip { get; set; }
        protected override bool CullChildrenWhenOffscreen => Clip;
        protected override void DrawSelf() => Draws++;
    }

    [Fact]
    public void OffscreenSpriteSkipsItsBatchButVisitsVisibleChildren()
    {
        // An actual Sprite would need a graphics device if it reached its batch setup.
        var parent = new Sprite { X = -500, Width = 100, Height = 100 };
        try
        {
            var child = new DrawProbe { Parent = parent, X = 510, Y = 10, Width = 10, Height = 10 };
            parent.Draw(new GameTime());
            Assert.Equal(1, child.Draws);
            parent.Visible = false;
            parent.Draw(new GameTime());
            Assert.Equal(1, child.Draws);
        }
        finally
        {
            parent.Destroy();
        }
    }

    [Fact]
    public void SubtreeCullingIsOptInAndRespectsDrawIfOffScreen()
    {
        var parent = new DrawProbe { Clip = true, X = -200, Width = 40, Height = 40 };
        try
        {
            var child = new DrawProbe { Parent = parent, X = 220, Width = 10, Height = 10 };
            parent.Draw(new GameTime());
            Assert.Equal(0, parent.Draws);
            Assert.Equal(0, child.Draws);
            parent.DrawIfOffScreen = true;
            parent.Draw(new GameTime());
            Assert.Equal(1, parent.Draws);
            Assert.Equal(1, child.Draws);
        }
        finally
        {
            parent.Destroy();
        }
    }

    [Fact]
    public void RotatedSpriteCanReachViewportFromOutsideItsLayoutBounds()
    {
        var sprite = new DrawProbe { X = -20, Y = 60, Width = 10, Height = 50 };
        try
        {
            sprite.Draw(new GameTime());
            Assert.Equal(0, sprite.Draws);
            sprite.SpriteRotation = -MathHelper.PiOver2;
            sprite.Draw(new GameTime());
            Assert.Equal(1, sprite.Draws);
        }
        finally
        {
            sprite.Destroy();
        }
    }

    [Fact]
    public void QuadHitTestHandlesShearReflectionEdgesAndCollapsedAxes()
    {
        var origin = new Vector2(20, 10);
        var x = new Vector2(-12, 4);
        var y = new Vector2(8, 16);
        var quad = new Quad(origin, origin + x, origin + y, origin + x + y);
        Assert.True(quad.Contains(origin));
        Assert.True(quad.Contains(origin + x + y));
        Assert.True(quad.Contains(origin + x / 2));
        Assert.True(quad.Contains(origin + (x + y) / 2));
        Assert.False(quad.Contains(new Vector2(9, 11)));
        Assert.False(quad.Contains(new Vector2(27, 29)));
        Assert.False(new Quad(origin, origin + x, origin + x, origin + x * 2).Contains(origin));
        Assert.False(default(Quad).Contains(Vector2.Zero));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpriteOnlyRotationChangesHitAreaWithoutChangingLayout(bool independent)
    {
        var parent = new Container { X = 120, Y = 90, Scale = new Vector2(2, 0.7f), Rotation = 0.3f };
        try
        {
            var sprite = new Sprite { Parent = parent, Width = 60, Height = 8, IndependentRotation = independent };
            var layout = sprite.LocalToScreen(new Vector2(40, 4));
            sprite.SpriteRotation = MathHelper.PiOver2;
            var quad = sprite.ScreenQuad;
            Assert.True(sprite.Contains((quad.TopLeft + quad.BottomRight) / 2));
            Assert.False(sprite.Contains(layout));
            Assert.True(sprite.TryScreenToLocal(layout, out var point));
            AssertClose(new Vector2(40, 4), point);
        }
        finally
        {
            parent.Destroy();
        }
    }

    [Fact]
    public void InverseTracksAncestorChangesReparentingAndSingularTransforms()
    {
        var root = new Container();
        try
        {
            var a = new Container { Parent = root, Scale = new Vector2(-2, 0.5f), Rotation = 0.4f };
            var b = new Container { Parent = root, X = 60, Y = -45 };
            var sprite = new Sprite { Parent = a, Width = 100, Height = 40, Pivot = new Vector2(0.5f), Rotation = -0.4f };
            var local = new Vector2(17, 33);
            void Check()
            {
                var screen = sprite.LocalToScreen(local);
                Assert.True(sprite.Contains(screen));
                Assert.True(sprite.TryScreenToLocal(screen, out var result));
                AssertClose(local, result);
                Assert.True(sprite.TryScreenToLocal(sprite.LocalToScreen(Vector2.Zero), out result));
                AssertClose(Vector2.Zero, result);
            }

            Check();
            a.X = 100;
            Check();
            a.Scale = new Vector2(0, 2);
            var collapsed = sprite.LocalToScreen(local);
            Assert.False(sprite.TryScreenToLocal(collapsed, out var invalid));
            Assert.Equal(Vector2.Zero, invalid);
            Assert.False(sprite.Contains(collapsed));
            sprite.Parent = b;
            Check();
        }
        finally
        {
            root.Destroy();
        }
    }

    [Fact]
    public void BorderFollowsRenderedCornersAndReusesPoints()
    {
        var parent = new Container { X = 100, Y = 60, Scale = new Vector2(2, 0.6f), Rotation = 0.4f };
        try
        {
            var sprite = new Sprite { Parent = parent, Width = 90, Height = 30, Pivot = new Vector2(0.5f), SpriteRotation = -0.4f };
            _ = sprite.ScreenQuad;
            sprite.AddBorder(Color.White);
            var points = sprite.Border.Points;
            void Check()
            {
                var quad = sprite.ScreenQuad;
                var offset = sprite.Border.RenderRectangle.Position;
                Assert.Same(points, sprite.Border.Points);
                Assert.Equal(5, points.Count);
                AssertClose(quad.TopLeft, points[0] + offset);
                AssertClose(quad.TopRight, points[1] + offset);
                AssertClose(quad.BottomRight, points[2] + offset);
                AssertClose(quad.BottomLeft, points[3] + offset);
                Assert.Equal(points[0], points[4]);
            }

            Check();
            parent.Rotation = -0.8f;
            sprite.Width = 110;
            Check();
        }
        finally
        {
            parent.Destroy();
        }
    }

    private static void AssertClose(Vector2 expected, Vector2 actual) =>
        Assert.True(Vector2.Distance(expected, actual) < 0.001f, $"Expected {expected}, got {actual}");
}
