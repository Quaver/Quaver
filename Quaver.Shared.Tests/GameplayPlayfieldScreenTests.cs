using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Screens.Tests.Playfield;
using Wobble.Graphics;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayPlayfieldScreenTests
{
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
            Assert.NotEmpty(field.Lanes[0].HitObjectRenderer.Children);
        }
        finally
        {
            field.Destroy();
        }
    }
}
