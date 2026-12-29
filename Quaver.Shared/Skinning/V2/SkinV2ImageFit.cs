using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Wobble;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Skinning.V2
{
    public enum SkinV2ImageRepetition
    {
        Repeat,
        RepeatX,
        NoRepeat
    }

    public enum SkinV2ImageSize
    {
        Cover,
        Contain,
        Auto
    }

    public enum SkinV2ImagePosition
    {
        Top,
        Left,
        Right,
        Bottom
    }

    public sealed class SkinV2ImageStyle
    {
        [EnumDataType(typeof(SkinV2ImageRepetition))]
        public SkinV2ImageRepetition Repetition { get; set; } = SkinV2ImageRepetition.NoRepeat;

        [EnumDataType(typeof(SkinV2ImageSize))]
        public SkinV2ImageSize Size { get; set; } = SkinV2ImageSize.Auto;

        [EnumDataType(typeof(SkinV2ImagePosition))]
        public SkinV2ImagePosition Position { get; set; } = SkinV2ImagePosition.Top;

        internal RectangleF FirstTile(RectangleF bounds, int width, int height, float scale)
        {
            var zoom = Size switch
            {
                SkinV2ImageSize.Cover => Math.Max(bounds.Width / width, bounds.Height / height),
                SkinV2ImageSize.Contain => Math.Min(bounds.Width / width, bounds.Height / height),
                _ => scale
            };

            var w = width * zoom;
            var h = height * zoom;
            var x = Position == SkinV2ImagePosition.Left ? 0 : (bounds.Width - w) * (Position == SkinV2ImagePosition.Right ? 1 : 0.5f);
            var y = Position == SkinV2ImagePosition.Top ? 0 : (bounds.Height - h) * (Position == SkinV2ImagePosition.Bottom ? 1 : 0.5f);

            if (Repetition != SkinV2ImageRepetition.NoRepeat)
                x -= MathF.Ceiling(x / w) * w;
            if (Repetition == SkinV2ImageRepetition.Repeat)
                y -= MathF.Ceiling(y / h) * h;

            return new RectangleF(bounds.X + x, bounds.Y + y, w, h);
        }

        internal void Draw(SpriteBatch batch, Texture2D texture, RectangleF bounds, Color tint, float scale = 1)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            var tile = FirstTile(bounds, texture.Width, texture.Height, scale);
            var columns = Repetition == SkinV2ImageRepetition.NoRepeat ? 1 : (int)Math.Ceiling((bounds.Right - tile.X) / tile.Width);
            var rows = Repetition == SkinV2ImageRepetition.Repeat ? (int)Math.Ceiling((bounds.Bottom - tile.Y) / tile.Height) : 1;

            for (var row = 0; row < rows; row++)
            {
                for (var column = 0; column < columns; column++)
                {
                    var x = tile.X + column * tile.Width;
                    var y = tile.Y + row * tile.Height;
                    var left = Math.Max(x, bounds.Left);
                    var top = Math.Max(y, bounds.Top);
                    var width = Math.Min(x + tile.Width, bounds.Right) - left;
                    var height = Math.Min(y + tile.Height, bounds.Bottom) - top;
                    if (width <= 0 || height <= 0)
                        continue;

                    var source = new Rectangle(
                        (int)((left - x) * texture.Width / tile.Width),
                        (int)((top - y) * texture.Height / tile.Height),
                        Math.Max(1, (int)Math.Round(width * texture.Width / tile.Width)),
                        Math.Max(1, (int)Math.Round(height * texture.Height / tile.Height)));
                    batch.Draw(texture, new RectangleF(left, top, width, height), source, tint, 0, Vector2.Zero, SpriteEffects.None, 0);
                }
            }
        }
    }

    internal sealed class SkinV2FillSprite : NineSliceSprite
    {
        public SkinV2ImageStyle? ImageStyle { get; set; }

        public override void DrawToSpriteBatch()
        {
            if (ImageStyle == null)
                base.DrawToSpriteBatch();
            else if (Visible)
                ImageStyle.Draw(GameBase.Game.SpriteBatch, Image, ScreenRectangle, _color);
        }
    }
}
