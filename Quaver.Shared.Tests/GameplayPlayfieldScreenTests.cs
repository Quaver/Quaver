using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Screens.Tests.Playfield;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayPlayfieldScreenTests
{
    [Fact]
    public void SpriteOnlyRotationKeepsThePivotAndChildrenAttachedToTheLane()
    {
        var parent = new Container { Scale = new Vector2(1.5f, 0.6f), Rotation = 0.4f };
        try
        {
            var sprite = new Sprite
            {
                Parent = parent, X = 50, Y = 75, Width = 80, Height = 20,
                Pivot = new Vector2(0.25f, 1), Rotation = -0.4f
            };
            var child = new Container { Parent = sprite, X = 30, Y = 14 };
            var childPosition = child.AbsolutePosition;
            var pivot = parent.LocalToScreen(new Vector2(70, 95));
            sprite.SpriteRotation = MathHelper.PiOver2;
            AssertClose(childPosition, child.AbsolutePosition);
            AssertClose(pivot, Vector2.Lerp(sprite.ScreenQuad.BottomLeft, sprite.ScreenQuad.BottomRight, 0.25f));
            AssertClose(sprite.LocalToScreen(new Vector2(20, 0)), sprite.ScreenQuad.BottomLeft);

            sprite.IndependentRotation = true;
            sprite.SpriteRotation = 0.4f;
            AssertClose(childPosition, child.AbsolutePosition);
            AssertClose(pivot, Vector2.Lerp(sprite.ScreenQuad.BottomLeft, sprite.ScreenQuad.BottomRight, 0.25f));
            AssertClose(new Vector2(120, 0), sprite.ScreenQuad.TopRight - sprite.ScreenQuad.TopLeft);
        }
        finally
        {
            parent.Destroy();
        }
    }

    private static void AssertClose(Vector2 expected, Vector2 actual) =>
        Assert.InRange(Vector2.Distance(expected, actual), 0, 0.001f);

    [Theory]
    [InlineData(false, ScrollDirection.Down)]
    [InlineData(true, ScrollDirection.Down)]
    [InlineData(false, ScrollDirection.Up)]
    [InlineData(true, ScrollDirection.Up)]
    public void NestedLanePositionsMatchIndependentGuides(bool nonUniform, ScrollDirection direction)
    {
        var map = PlayfieldTestScene.CreateMap();
        var mode = nonUniform ? PlayfieldTestMode.NonUniform : PlayfieldTestMode.Uniform;
        var config = PlayfieldTestScene.CreateConfig(mode, direction);
        var field = new GameplayPlayfield(map, new PlayfieldVisibilityIndex(map), config,
            _ => default, new GameplayScrollSettings(map, 95), direction);
        try
        {
            field.X = 125;
            foreach (var lane in field.Lanes)
            {
                var layout = lane.Layout;
                Assert.Equal(layout.Transform.Rotation + field.Layout.Transform.Rotation,
                    lane.AbsoluteRotation, 5);
                Assert.Equal(field.Scale * field.Layout.Transform.Scale * layout.Transform.Scale,
                    lane.AbsoluteScale);
                var marker = new Container { Parent = lane, Width = 0, Height = 0 };
                foreach (var y in new[] { 0f, layout.HitPositionY, 1080f })
                {
                    marker.X = layout.Width / 2;
                    marker.Y = y;
                    var expected = new Vector2(field.X, 0) + field.Scale *
                        PlayfieldTestScene.Project(field.Layout, layout, new Vector2(marker.X, y));
                    Assert.InRange(Vector2.Distance(expected, marker.AbsolutePosition), 0, 0.001f);
                }
            }

            // Cross a fold, release, then rewind into the first hold.
            foreach (var time in new[] { 500, 5520, 6000, 500 })
            {
                PlayfieldTestScene.ShowFrame(field, time);
                field.Update(new GameTime());
                Assert.Equal(time, field.VisualTime);
                Assert.Equal(time < 1750 ? HitObjectState.Holding : HitObjectState.Complete,
                    field.Presentation.GetNote(new(0)).State);
            }
            // A point can follow its lane even when a sprite loses shear. Verify the actual
            // held body corners at 500 ms, including the off-screen end and both diagonals.
            var first = field.Lanes[0];
            var hold = Assert.Single(first.HitObjectRenderer.Children.OfType<DrawableHitObject>(),
                obj => obj.Visible && obj.Children[0].Visible);
            var body = Assert.IsType<GameplaySprite>(hold.Children[0]);
            var halfWidth = (first.Layout.Width - 2 * first.Layout.NotePadding) * 0.75f / 2;
            var headY = first.Layout.HitPositionY;
            var tailY = headY + first.MsxToPixel(1750 - 500);
            var top = Math.Min(headY, tailY);
            var bottom = Math.Max(headY, tailY);
            var center = first.Layout.Width / 2;
            var corners = new[]
            {
                Project(center - halfWidth, top), Project(center + halfWidth, top),
                Project(center - halfWidth, bottom), Project(center + halfWidth, bottom)
            };
            ref readonly var quad = ref body.ScreenQuad;
            AssertClose(corners[0], quad.TopLeft);
            AssertClose(corners[1], quad.TopRight);
            AssertClose(corners[2], quad.BottomLeft);
            AssertClose(corners[3], quad.BottomRight);
            var bounds = body.ScreenMinimumBoundingRectangle;
            AssertClose(new Vector2(corners.Min(v => v.X), corners.Min(v => v.Y)),
                new Vector2(bounds.Left, bounds.Top));
            AssertClose(new Vector2(corners.Max(v => v.X), corners.Max(v => v.Y)),
                new Vector2(bounds.Right, bounds.Bottom));

            Vector2 Project(float x, float y) => new Vector2(field.X, field.Y) + field.Scale *
                PlayfieldTestScene.Project(field.Layout, first.Layout, new Vector2(x, y));
        }
        finally
        {
            field.Destroy();
        }
    }
}
