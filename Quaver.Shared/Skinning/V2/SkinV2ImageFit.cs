using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;

namespace Quaver.Shared.Skinning.V2
{
    internal static class SkinV2ImageFit
    {
        public static Rectangle GetRectangle(Texture2D source, Rectangle bounds)
        {
            var scale = Math.Min(bounds.Width / (float) source.Width, bounds.Height / (float) source.Height);
            var width = Math.Max(1, (int) Math.Round(source.Width * scale));
            var height = Math.Max(1, (int) Math.Round(source.Height * scale));
            
            return new Rectangle(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
        }

        public static void Apply(Sprite sprite, Texture2D image, ScalableVector2 bounds)
        {
            if (image == null || bounds.X.Value <= 0 || bounds.Y.Value <= 0)
                return;

            var rect = GetRectangle(image, new Rectangle(0, 0, (int)bounds.X.Value, (int)bounds.Y.Value));
            sprite.Position = new ScalableVector2(rect.X, rect.Y);
            sprite.Size = new ScalableVector2(rect.Width, rect.Height);
        }

        public static void AddToButton(RoundedButton button, SkinV2Fill fill)
        {
            if (fill.Image == null)
                return;

            button.Tint = Microsoft.Xna.Framework.Color.Transparent;
            var sprite = new Sprite
            {
                Parent = button,
                Image = fill.Image,
                UsePreviousSpriteBatchOptions = true
            };
            button.Children.Remove(sprite);
            button.Children.Insert(0, sprite);
            button.SizeChanged += (sender, size) => fill.Resize(sprite, size);
            fill.Resize(sprite, button.Size);
        }
    }
}
