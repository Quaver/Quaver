using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;
using Wobble.Graphics;
using Wobble.Graphics.UI.Navigation;

namespace Quaver.Shared.Screens.V2.Main
{
    /// <summary>
    ///     Skin configuration owned by the V2 main menu.
    /// </summary>
    public sealed class SkinV2MainConfig
    {
        [Required]
        public SkinV2MainLayoutConfig Layout { get; set; } = new SkinV2MainLayoutConfig();

        [Required]
        [ConfigEditable]
        public SkinV2BackgroundConfig Background { get; set; } =
            new SkinV2BackgroundConfig
            {
                Type = NavigationBarBackgroundType.Image,
                SolidColor = "#1F88FF26",
                Image = new SkinV2BackgroundImageConfig { Fit = NavigationBarImageFit.Cover }
            };

        [Required]
        [ConfigEditable]
        public SkinV2MainBackgroundEffectsConfig BackgroundEffects { get; set; } =
            new SkinV2MainBackgroundEffectsConfig();

        [Required]
        public SkinV2MainLogoConfig Logo { get; set; } = new SkinV2MainLogoConfig();

        [Required]
        public SkinV2MainActionsConfig Actions { get; set; } = new SkinV2MainActionsConfig();

        [Required]
        public SkinV2MainNewsConfig News { get; set; } = new SkinV2MainNewsConfig();

        [ConfigEditable]
        public List<SkinV2CustomImageConfig> CustomElements { get; set; } = new();
    }

    public enum SkinV2MainBackgroundEffect
    {
        None,
        Particles,
        SoftPop,
        Matrix,
        RibbonTrail,
        Snowfall,
        StreakRain
    }

    public sealed class SkinV2MainBackgroundEffectsConfig
    {
        [EnumDataType(typeof(SkinV2MainBackgroundEffect))]
        public SkinV2MainBackgroundEffect Effect { get; set; } = SkinV2MainBackgroundEffect.Particles;

        [SkinColor]
        public string PrimaryColor { get; set; } = "#D9E3F4FF";

        [SkinColor]
        public string SecondaryColor { get; set; } = "#1FBBFFFF";

        [Required]
        public SkinV2MainBackgroundEffectIconsConfig Icons { get; set; } =
            new SkinV2MainBackgroundEffectIconsConfig();
    }

    public sealed class SkinV2MainBackgroundEffectIconsConfig
    {
        [SkinAssetPath]
        public string Primary { get; set; } = "";

        [SkinAssetPath]
        public string Secondary { get; set; } = "";

        [SkinAssetPath]
        public string Tertiary { get; set; } = "";
    }

    public sealed class SkinV2MainLayoutConfig
    {
        [Range(0, 2048)]
        public float HorizontalPadding { get; set; } = 160;

        [Range(1, 8192)]
        public float MinimumContentWidth { get; set; } = 640;

        [Range(1, 8192)]
        public float MinimumContentHeight { get; set; } = 620;

        [Range(0, 2048)]
        public float RowGap { get; set; } = 55;
    }

    public sealed class SkinV2MainLogoConfig
    {
        public const float MinScale = 0.8f;
        public const float MaxScale = 1.2f;

        [Required, ConfigEditable]
        public SkinV2PlacementConfig Placement { get; set; } = new SkinV2PlacementConfig(Alignment.MidCenter);

        [SkinAssetPath]
        public string Image { get; set; } = "";

        [Range(MinScale, MaxScale)]
        [ConfigEditable]
        public float Scale { get; set; } = 1;

        [Range(1, 8192)]
        public float MinimumWidth { get; set; } = 320;

        [Range(0, 2048)]
        public float HorizontalMargin { get; set; } = 40;

        [Range(0.01, 1)]
        public float ViewportWidthRatio { get; set; } = 0.4166667f;
    }

    public enum SkinV2MainActionsLayout
    {
        Horizontal,
        Vertical
    }

    public enum SkinV2MainActionsTextAlignment
    {
        Left,
        Center,
        Right
    }

    public sealed class SkinV2MainActionsConfig
    {
        public const float MinButtonWidth = 260f;
        public const float MaxButtonWidth = 960f;
        public const float MinButtonHeight = 52f;
        public const float MaxButtonHeight = 540f;

        [Required, ConfigEditable]
        public SkinV2PlacementConfig Placement { get; set; } = new SkinV2PlacementConfig(Alignment.MidCenter);

        [ConfigEditable, EnumDataType(typeof(SkinV2MainActionsLayout))]
        public SkinV2MainActionsLayout Layout { get; set; } = SkinV2MainActionsLayout.Horizontal;

        [ConfigEditable, EnumDataType(typeof(SkinV2MainActionsTextAlignment))]
        public SkinV2MainActionsTextAlignment TextAlignment { get; set; } = SkinV2MainActionsTextAlignment.Center;

        [ConfigEditable, Range(-180, 180)]
        public float RotationDegrees { get; set; }

        [Range(0, 2048)]
        public float Gap { get; set; } = 34;

        [Range(0, 2048)]
        public float RowGap { get; set; } = SkinV2Spacing.SpacingXl;

        [ConfigEditable, Range(MinButtonWidth, MaxButtonWidth)]
        public float ButtonWidth { get; set; } = 340;

        [ConfigEditable, Range(MinButtonHeight, MaxButtonHeight)]
        public float ButtonHeight { get; set; } = 64;

        [Range(1, 8192)]
        public float SingleRowHeight { get; set; } = 76;

        [Range(1, 8192)]
        public float WrappedRowHeight { get; set; } = 160;

        [Range(1, 8192)]
        public float FourColumnBreakpoint { get; set; } = 1400;

        [Range(0, 2048)]
        public float TwoColumnMargin { get; set; } = 80;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [Required, ConfigEditable]
        public SkinV2FillConfig Background { get; set; } = new("#1F88FF26");

        [Required, ConfigEditable]
        public SkinV2FillConfig HoverBackground { get; set; } = new("#1F88FF0F");

        [SkinColor]
        [ConfigEditable]
        public string AccentColor { get; set; } = "#1FBBFFFF";

        [SkinColor]
        [ConfigEditable]
        public string TextColor { get; set; } = "#D9E3F4";

        [SkinFont]
        public string Font { get; set; } = SkinV2FontWeightsConfig.SemiBold;

        [Range(1, 256)]
        public int FontSize { get; set; } = SkinV2FontSizesConfig.Text2Xl;

        [Range(1, 8192)]
        public float IconSize { get; set; } = 40;

        [Range(1, 8192)]
        public float IndicatorWidth { get; set; } = 60;

        [Range(1, 8192)]
        public float IndicatorHeight { get; set; } = 15;

        [Range(0, 2048)]
        public float IndicatorSpacing { get; set; } = 4;

        [Range(0d, 1d)]
        public float IndicatorIdleOpacity { get; set; } = 0.45f;
    }

    public sealed class SkinV2MainNewsConfig
    {
        public const float DefaultBottomOffset = -127;
        public const float DefaultOffsetY = -57;
        public const float MinMaximumWidth = 420f;
        public const float MaxMaximumWidth = 570f;

        [Required, ConfigEditable]
        public SkinV2PlacementConfig Placement { get; set; } =
            new SkinV2PlacementConfig(Alignment.BotCenter, 0, DefaultOffsetY);

        [Range(MinMaximumWidth, MaxMaximumWidth)]
        [ConfigEditable]
        public float MaximumWidth { get; set; } = MaxMaximumWidth;

        [Range(1, 8192)]
        public float MinimumWidth { get; set; } = 320;

        [Range(0, 2048)]
        public float HorizontalMargin { get; set; } = 40;

        // Reads Main Menu skins saved before news positioning used Placement.
        [Range(-4096, 4096)]
        [ConfigEditable, SkinEditorIgnore]
        public float BottomOffset { get; set; } = DefaultBottomOffset;

        [Range(1, 8192)]
        public float BannerHeight { get; set; } = 128;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [SkinColor]
        public string HoverOverlayColor { get; set; } = "#000000FF";

        [Range(0d, 1d)]
        public float HoverOverlayOpacity { get; set; } = 0.35f;

        [Range(1, 10000)]
        public int HoverTransitionMilliseconds { get; set; } = 100;

        [SkinAssetPath]
        public string FallbackImage { get; set; } = "";
    }
}
