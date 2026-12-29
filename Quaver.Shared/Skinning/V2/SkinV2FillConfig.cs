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
        public Texture2D Image { get; }

        public bool IsGradient { get; }

        public SkinV2Fill(Color color, Texture2D image, bool isGradient)
        {
            Color = color;
            Image = image;
            IsGradient = isGradient;
        }

        public void Resize(Sprite sprite, ScalableVector2 size)
        {
            if (Image == null || IsGradient)
                sprite.Size = size;
            else
                SkinV2ImageFit.Apply(sprite, Image, size);
        }
    }

    internal static class SkinV2FillRenderer
    {
        public static SkinV2Fill Resolve(SkinStoreV2Lease skin, SkinV2FillConfig fill)
        {
            var texture = fill.Mode switch
            {
                NavigationBarBackgroundType.Image when fill.AllowImage => skin.LoadTexture(fill.Image, null),
                NavigationBarBackgroundType.Gradient when fill.AllowImage => skin.GetGradient(fill.Gradient),
                _ => null
            };
            return new SkinV2Fill(SkinV2Color.Parse(fill.Color), texture, fill.Mode == NavigationBarBackgroundType.Gradient);
        }

        public static void Bind(NineSliceSprite sprite, Container owner, SkinV2Fill fill, Texture2D defaultTexture, int cornerMargin)
        {
            sprite.Image = fill.Image ?? defaultTexture;
            sprite.Margins = new SliceMargins(fill.Image == null ? cornerMargin : 0);
            sprite.Tint = fill.Image == null ? fill.Color : Color.White;
            owner.SizeChanged += (sender, size) => fill.Resize(sprite, size);
            fill.Resize(sprite, owner.Size);
        }

        public static void Bind(RoundedButton button, SkinV2Fill fill)
        {
            button.Tint = fill.Image == null ? fill.Color : Color.Transparent;
            SkinV2ImageFit.AddToButton(button, fill);
        }
    }
}
