using System.ComponentModel.DataAnnotations;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Navigation;
using YamlDotNet.Serialization;

namespace Quaver.Shared.Skinning.V2
{
    public sealed class SkinV2FillConfig
    {
        [YamlIgnore] public bool AllowImage { get; } = true;

        [SkinColor] public string Color { get; set; } = "#FFFFFFFF";
        [SkinAssetPath] public string Image { get; set; } = "";
        [EnumDataType(typeof(NavigationBarBackgroundType))]
        public NavigationBarBackgroundType Mode { get; set; } = NavigationBarBackgroundType.SolidColor;

        [Required, SkinVisibleWhen(nameof(Mode), NavigationBarBackgroundType.Image)]
        public SkinV2ImageStyle ImageStyle { get; set; } = new();

        [Required, SkinVisibleWhen(nameof(Mode), NavigationBarBackgroundType.Gradient)]
        public SkinV2BackgroundGradientConfig Gradient { get; set; } = new();

        public SkinV2FillConfig()
        {
        }

        public SkinV2FillConfig(string color, bool allowImage = true)
        {
            Color = color;
            AllowImage = allowImage;
        }
    }

    internal readonly struct SkinV2Fill
    {
        public Color Color { get; }
        public Texture2D? Image { get; }

        public bool IsGradient { get; }

        public SkinV2ImageStyle? ImageStyle { get; }

        public SkinV2Fill(Color color, Texture2D? image, bool isGradient, SkinV2ImageStyle? imageStyle)
        {
            Color = color;
            Image = image;
            IsGradient = isGradient;
            ImageStyle = imageStyle;
        }

        public void Resize(SkinV2FillSprite sprite, ScalableVector2 size)
        {
            sprite.ImageStyle = ImageStyle;
            sprite.Size = size;
        }
    }

    internal sealed class SkinV2StateFill
    {
        private readonly Sprite owner;
        private SkinV2FillSprite? image;
        private SkinV2Fill current;

        public SkinV2StateFill(Sprite owner) => this.owner = owner;

        public void Apply(SkinV2Fill fill)
        {
            owner.Tint = fill.Image == null ? fill.Color : Color.Transparent;
            if (current.Image == fill.Image && current.ImageStyle == fill.ImageStyle)
                return;

            current = fill;
            if (fill.Image == null)
            {
                if (image != null)
                    image.Visible = false;
                return;
            }

            if (image == null)
            {
                image = new SkinV2FillSprite { Parent = owner, UsePreviousSpriteBatchOptions = true };
                owner.Children.Remove(image);
                owner.Children.Insert(0, image);
                owner.SizeChanged += (sender, size) => current.Resize(image, size);
            }

            image.Visible = true;
            image.Image = fill.Image;
            fill.Resize(image, owner.Size);
        }
    }

    internal static class SkinV2FillRenderer
    {
        public static SkinV2Fill Resolve(SkinStoreV2Lease skin, SkinV2FillConfig fill)
        {
            var texture = fill.Mode switch
            {
                NavigationBarBackgroundType.Image when fill.AllowImage => skin.LoadTexture(fill.Image, null!),
                NavigationBarBackgroundType.Gradient when fill.AllowImage => skin.GetGradient(fill.Gradient),
                _ => null
            };
            return new SkinV2Fill(SkinV2Color.Parse(fill.Color), texture, fill.Mode == NavigationBarBackgroundType.Gradient,
                texture != null && fill.Mode == NavigationBarBackgroundType.Image ? fill.ImageStyle : null);
        }

        public static void Bind(SkinV2FillSprite sprite, Container owner, SkinV2Fill fill, Texture2D defaultTexture, int cornerMargin)
        {
            sprite.Image = fill.Image ?? defaultTexture;
            sprite.Margins = new SliceMargins(fill.Image == null ? cornerMargin : 0);
            sprite.Tint = fill.Image == null ? fill.Color : Color.White;
            owner.SizeChanged += (sender, size) => fill.Resize(sprite, size);
            fill.Resize(sprite, owner.Size);
        }

        public static void Bind(RoundedButton button, SkinV2Fill fill)
        {
            if (fill.Image == null)
                button.Tint = fill.Color;
            else
                new SkinV2StateFill(button).Apply(fill);
        }
    }
}
