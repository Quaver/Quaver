using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.V2.Importing
{
    /// <summary>
    ///     Skin configuration owned by the V2 importing screen.
    /// </summary>
    public sealed class SkinV2ImportingConfig
    {
        [Required]
        [ConfigEditable]
        public SkinV2BackgroundConfig Background { get; set; } =
            new SkinV2BackgroundConfig { SolidColor = "#080D13FF" };

        [Required]
        public SkinV2ImportingOverlayConfig Overlay { get; set; } =
            new SkinV2ImportingOverlayConfig();

        [Required]
        public SkinV2ImportingCardConfig Card { get; set; } =
            new SkinV2ImportingCardConfig();

        [Required]
        public SkinV2ImportingProgressBarConfig ProgressBar { get; set; } =
            new SkinV2ImportingProgressBarConfig();

        [ConfigEditable]
        public List<SkinV2CustomImageConfig> CustomElements { get; set; } = new();
    }

    public sealed class SkinV2ImportingOverlayConfig
    {
        [ConfigEditable, SkinColor]
        public string Color { get; set; } = "#080D13FF";

        [ConfigEditable, Range(0d, 1d)]
        public float Opacity { get; set; } = 0.80f;

        [Range(1, 5000)]
        public int AnimationDurationMilliseconds { get; set; } = 180;
    }

    public sealed class SkinV2ImportingCardConfig
    {
        public const float MinWidth = 460f;
        public const float MaxWidth = 1200f;

        [Required, ConfigEditable]
        public SkinV2PlacementConfig Placement { get; set; } = new SkinV2PlacementConfig(Alignment.MidCenter);

        [ConfigEditable, Range(MinWidth, MaxWidth)]
        public float Width { get; set; } = 660;

        [Range(1, 256)]
        public float TitleHeight { get; set; } = 36;

        [Range(0, 256)]
        public float TitleHorizontalPadding { get; set; } = 40;

        [Range(64, 320)]
        public float BannerHeight { get; set; } = 128;

        [Range(4, 64)]
        public float SectionGap { get; set; } = SkinV2MarginsConfig.Md;

        [Range(8, 128)]
        public float Padding { get; set; } = SkinV2Spacing.SpacingXl;

        [Range(1, 128)]
        public float PillHeight { get; set; } = 34;

        [Range(0, 256)]
        public float PillHorizontalPadding { get; set; } = 32;

        [Range(24, 128)]
        public float DetailBoxHeight { get; set; } = 40;

        [Range(4, 64)]
        public float ItemGap { get; set; } = SkinV2MarginsConfig.Md;

        [Range(4, 64)]
        public float GroupGap { get; set; } = SkinV2Spacing.SpacingBase;

        [Range(0, 32)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [ConfigEditable, SkinColor]
        public string TitleColor { get; set; } = "#4B5973FF";

        [ConfigEditable, SkinColor]
        public string BackgroundColor { get; set; } = "#273038FF";

        [ConfigEditable, SkinColor]
        public string DetailBoxColor { get; set; } = "#181E25FF";

        [ConfigEditable, SkinColor]
        public string BannerShadeColor { get; set; } = "#00000073";

        [SkinAssetPath]
        public string BannerImage { get; set; } = "";

        [SkinFont]
        public string TitleFont { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int TitleFontSize { get; set; } = SkinV2FontSizesConfig.TextXl;

        [SkinFont]
        public string SubtitleFont { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int SubtitleFontSize { get; set; } = SkinV2FontSizesConfig.TextBase;

        [SkinFont]
        public string StatusFont { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int StatusFontSize { get; set; } = SkinV2FontSizesConfig.TextBase;

        [SkinFont]
        public string DetailsFont { get; set; } = SkinV2FontWeightsConfig.Medium;

        [Range(1, 256)]
        public int DetailsFontSize { get; set; } = SkinV2FontSizesConfig.TextSm;

        [ConfigEditable, SkinColor]
        public string TitleTextColor { get; set; } = "#FFFFFFFF";

        [ConfigEditable, SkinColor]
        public string BannerTextColor { get; set; } = "#FFFFFFFF";

        [ConfigEditable, SkinColor]
        public string DetailsColor { get; set; } = "#D0DBEDFF";

        [ConfigEditable, SkinColor]
        public string CounterColor { get; set; } = "#8CAFEAFF";
    }

    public sealed class SkinV2ImportingProgressBarConfig
    {
        [ConfigEditable, Range(4, 48)]
        public float Height { get; set; } = 14;

        [Range(0, 24)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [ConfigEditable, SkinColor]
        public string TrackColor { get; set; } = "#181E25FF";

        [ConfigEditable, SkinColor]
        public string FillColor { get; set; } = SkinV2BrandConfig.DefaultAccentColor;

        [Range(0.1d, 0.8d)]
        public float IndeterminateWidthRatio { get; set; } = 0.32f;
    }
}
