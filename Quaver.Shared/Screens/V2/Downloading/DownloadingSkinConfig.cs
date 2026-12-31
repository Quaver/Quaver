using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;

namespace Quaver.Shared.Screens.V2.Downloading
{
    /// <summary>
    ///     Skin configuration owned by the V2 Download screen.
    /// </summary>
    public sealed class SkinV2DownloadingConfig
    {
        [Required]
        [ConfigEditable]
        public SkinV2BackgroundConfig Background { get; set; } =
            new SkinV2BackgroundConfig { SolidColor = "#080D13FF" };

        [Required]
        public SkinV2DownloadingLayoutConfig Layout { get; set; } =
            new SkinV2DownloadingLayoutConfig();

        [Required]
        public SkinV2DownloadingSearchAreaConfig SearchArea { get; set; } =
            new SkinV2DownloadingSearchAreaConfig();

        [Required]
        public SkinV2DownloadingFilterStyleConfig FilterStyle { get; set; } =
            new SkinV2DownloadingFilterStyleConfig();

        [Required]
        public SkinV2DownloadingFieldConfig Field { get; set; } =
            new SkinV2DownloadingFieldConfig();

        [Required]
        public SkinV2DownloadingButtonConfig Button { get; set; } =
            new SkinV2DownloadingButtonConfig();

        [Required]
        public SkinV2DropdownConfig Dropdown { get; set; } = new()
        {
            Height = 40,
            ItemHeight = 40,
            HorizontalPadding = 10,
            CornerRadius = SkinV2BorderRadiusConfig.Normal,
            IconSize = 30,
            Font = SkinV2FontWeightsConfig.Bold,
            FontSize = 18,
            TriggerColor = "#161D26FF"
        };

        [Required]
        public SkinV2SelectionLeftPanelConfig LeftPanel { get; set; } = new();

        [Required]
        public SkinV2SelectionLeaderboardConfig Leaderboard { get; set; } = new();

        [Required]
        public SkinV2DropdownConfig LeaderboardDropdown { get; set; } = new()
        {
            Height = 40,
            ItemHeight = 40,
            HorizontalPadding = 10,
            CornerRadius = SkinV2BorderRadiusConfig.Normal,
            IconSize = 30,
            Font = SkinV2FontWeightsConfig.Bold,
            FontSize = 18,
            TriggerColor = "#6B83B2FF",
            HoverColor = "#354451FF",
            SelectedItemColor = "#6B83B2FF"
        };

        [Required]
        public SkinV2DownloadingDifficultyConfig Difficulty { get; set; } = new();

        [Required]
        public SkinV2DownloadingRangeConfig Range { get; set; } =
            new SkinV2DownloadingRangeConfig();

        [Required]
        public SkinV2DownloadingMapsetListConfig MapsetList { get; set; } =
            new SkinV2DownloadingMapsetListConfig();

        [Required]
        public SkinV2DownloadingMapsetRowConfig MapsetRow { get; set; } =
            new SkinV2DownloadingMapsetRowConfig
            {
                DisplayStyle = SkinV2SelectionMapsetDisplayStyle.PartialBanner,
                LeftBorderWidth = 10
            };

        [ConfigEditable]
        public List<SkinV2CustomImageConfig> CustomElements { get; set; } = new();
    }

    public sealed class SkinV2DownloadingLayoutConfig
    {
        public const float MinLeaderboardPanelWidth = 320f;

        [Range(0, 2048)]
        public float HorizontalPadding { get; set; } = SkinV2Spacing.SpacingXl;

        [Range(0, 2048)]
        public float TopPadding { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(1, 8192)]
        public float ReflowBreakpoint { get; set; } = 1120;

        [Range(0, 2048)]
        public float MapsetListTopGap { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(0, 2048)]
        public float MapsetListBottomPadding { get; set; } = SkinV2Spacing.Spacing2Xs;

        [ConfigEditable, Range(MinLeaderboardPanelWidth, 4096)]
        public float LeaderboardPanelWidth { get; set; } = 600;

        [Range(0, 2048)]
        public float LeaderboardPanelGap { get; set; } = 25;
    }

    public sealed class SkinV2DownloadingMapsetListConfig
    {
        [Range(0, 128)]
        public int Gap { get; set; } = 10;

        [Range(1, 8192)]
        public int ScrollSpeed { get; set; } = 220;

        [Range(1, 10000)]
        public int ScrollMilliseconds { get; set; } = 1200;

        [Range(1, 64)]
        public int OverscanRows { get; set; } = 4;

        [Range(0, 4096)]
        public float LoadMoreThreshold { get; set; } = 500;

        [Range(1, 64)]
        public float ScrollbarWidth { get; set; } = 10;

        [Range(1, 256)]
        public int StatusFontSize { get; set; } = SkinV2FontSizesConfig.TextLg;

        [Range(1, 8192)]
        public float StatusButtonWidth { get; set; } = 340;

        [Range(1, 512)]
        public float StatusButtonHeight { get; set; } = 44;

        [ConfigEditable, SkinColor]
        public string ScrollbarColor { get; set; } = "#C5D3E7FF";

        [ConfigEditable, SkinColor]
        public string ScrollbarTrackColor { get; set; } = "#181E25FF";

        [ConfigEditable, SkinColor]
        public string StatusTextColor { get; set; } = "#A3B2CDFF";

        [ConfigEditable, SkinColor]
        public string DisabledButtonColor { get; set; } = "#273038FF";

        [ConfigEditable, SkinColor]
        public string OwnedOverlayColor { get; set; } = "#80808066";

        [ConfigEditable, SkinColor]
        public string ProgressColor { get; set; } = "#6B83B2B0";
    }

    public sealed class SkinV2DownloadingSearchAreaConfig
    {
        [Range(0, 2048)]
        public float Padding { get; set; } = SkinV2MarginsConfig.Md;

        [Range(0, 2048)]
        public float ColumnGap { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(0, 2048)]
        public float RowGap { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(1, 8192)]
        public float CompactHeight { get; set; } = 60;

        [Range(1, 8192)]
        public float ExpandedHeight { get; set; } = 110;

        [Range(1, 8192)]
        public float PlaylistHeight { get; set; } = 60;

        [Range(1, 10000)]
        public int ExpansionDurationMilliseconds { get; set; } = 180;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        // Legacy skin.yml color; FilterStyle owns the visible filter colors.
        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string BackgroundColor { get; set; } = "#26313BFF";
    }

    public sealed class SkinV2DownloadingFilterStyleConfig
    {
        [ConfigEditable, SkinColor]
        public string BackgroundColor { get; set; } = "#26313BFF";

        [ConfigEditable, SkinColor]
        public string ControlColor { get; set; } = "#161D26FF";

        [ConfigEditable, SkinColor]
        public string SelectedControlColor { get; set; } = "#6B83B2FF";

        [ConfigEditable, SkinColor]
        public string UnrankedControlColor { get; set; } = "#F9645DFF";

        [ConfigEditable, SkinColor]
        public string RankedControlColor { get; set; } = "#27B06EFF";

        [ConfigEditable, SkinColor]
        public string ClanRankedControlColor { get; set; } = "#44D6F5FF";

        [ConfigEditable, SkinColor]
        public string TextColor { get; set; } = "#FFFFFFFF";

        [ConfigEditable, SkinColor]
        public string PlaceholderColor { get; set; } = "#6B83B2FF";

        [ConfigEditable, SkinColor]
        public string RangeTrackColor { get; set; } = "#161D26FF";

        [ConfigEditable, SkinColor]
        public string RangeSelectedColor { get; set; } = "#6B83B2FF";

        [ConfigEditable, SkinColor]
        public string RangeThumbColor { get; set; } = "#FFFFFFFF";
    }

    public sealed class SkinV2DownloadingFieldConfig
    {
        [Range(1, 8192)]
        public float Height { get; set; } = 40;

        [Range(1, 8192)]
        public float SearchWidth { get; set; } = 430;

        [Range(1, 8192)]
        public float SearchMinimumWidth { get; set; } = 220;

        [Range(1, 8192)]
        public float SearchIconSize { get; set; } = 22;

        [Range(0, 2048)]
        public float SearchIconInset { get; set; } = SkinV2MarginsConfig.Md;

        [Range(1, 8192)]
        public float NumericWidth { get; set; } = 74;

        [Range(1, 8192)]
        public float NumericCompactWidth { get; set; } = 74;

        [Range(0, 2048)]
        public float TextInset { get; set; } = SkinV2MarginsConfig.Md;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [SkinFont]
        public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int FontSize { get; set; } = SkinV2FontSizesConfig.TextLg;

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string BackgroundColor { get; set; } = "#161D26FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string TextColor { get; set; } = "#FFFFFFFF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string PlaceholderColor { get; set; } = "#6B83B2FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string SearchPlaceholderColor { get; set; } = "#6B83B2FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string CursorColor { get; set; } = "#FFFFFFFF";
    }

    public sealed class SkinV2DownloadingButtonConfig
    {
        [Range(1, 8192)]
        public float Height { get; set; } = 40;

        [Range(1, 8192)]
        public float OwnedMapsetsWidth { get; set; } = 165;

        [Range(1, 8192)]
        public float OwnedPlaylistsWidth { get; set; } = 190;

        [Range(1, 8192)]
        public float ExplicitWidth { get; set; } = 130;

        [Range(1, 8192)]
        public float MapsetsTabWidth { get; set; } = 102;

        [Range(1, 8192)]
        public float PlaylistsTabWidth { get; set; } = 102;

        [Range(1, 8192)]
        public float KeymodeWidth { get; set; } = 204;

        [Range(1, 8192)]
        public float RankedWidth { get; set; } = 204;

        [Range(1, 8192)]
        public float StaticSelectorWidth { get; set; } = 204;

        [Range(1, 8192)]
        public float SortWidth { get; set; } = 220;

        [Range(1, 8192)]
        public float SortOrderWidth { get; set; } = 155;

        [Range(1, 8192)]
        public float ExpandWidth { get; set; } = 40;

        [Range(1, 8192)]
        public float IconSize { get; set; } = 30;

        [Range(0, 2048)]
        public float HorizontalPadding { get; set; } = SkinV2MarginsConfig.Md;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [SkinFont]
        public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int FontSize { get; set; } = SkinV2FontSizesConfig.TextLg;

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string BackgroundColor { get; set; } = "#161D26FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string ActiveColor { get; set; } = "#6B83B2FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string TextColor { get; set; } = "#FFFFFFFF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string ActiveTextColor { get; set; } = "#FFFFFFFF";
    }

    public sealed class SkinV2DownloadingMapsetRowConfig : SkinV2SelectionMapsetRowConfig
    {
        public SkinV2DownloadingMapsetRowConfig() => DifficultyPill = new SkinV2FillConfig("#111820E6");

        [Required, ConfigEditable] public SkinV2FillConfig CountPill { get; set; } = new("#111820E6");
        [Required, ConfigEditable] public SkinV2FillConfig LongNotePill { get; set; } = new("#111820E6");
    }

    public sealed class SkinV2DownloadingDifficultyConfig : SkinV2SelectionRowConfig
    {
        public SkinV2DownloadingDifficultyConfig()
        {
            Height = 60;
            TitleFontSize = 20;
            Background = new SkinV2FillConfig("#181D25FF");
            HoveredBackgroundColor = "#364E67FF";
            SelectedBackgroundColor = "#6B83B2FF";
        }

        [ConfigEditable] public bool ShowLongNoteStat { get; set; } = true;
        [Range(0, 128)] public int Gap { get; set; } = 10;
        [Range(0, 256)] public int ContentInset { get; set; } = 10;
        [Range(1, 8192)] public int ScrollSpeed { get; set; } = 220;
        [Range(1, 10000)] public int ScrollMilliseconds { get; set; } = 1200;
        [Range(1, 64)] public float ScrollbarWidth { get; set; } = 10;
        [ConfigEditable, SkinColor] public string ScrollbarColor { get; set; } = "#C5D3E7FF";
        [ConfigEditable, SkinColor] public string ScrollbarTrackColor { get; set; } = "#181E25FF";
    }

    public sealed class SkinV2DownloadingRangeConfig
    {
        [Range(1, 8192)]
        public float Width { get; set; } = 320;

        [Range(1, 8192)]
        public float TrackHeight { get; set; } = 30;

        [Range(1, 8192)]
        public float ThumbWidth { get; set; } = 16;

        [Range(1, 8192)]
        public float ThumbHeight { get; set; } = 40;

        [Range(0, 4096)]
        public float TrackCornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [Range(0, 4096)]
        public float ThumbCornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string TrackColor { get; set; } = "#161D26FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string SelectedTrackColor { get; set; } = "#6B83B2FF";

        [SkinEditorIgnore]
        [ConfigEditable]
        [SkinColor]
        public string ThumbColor { get; set; } = "#FFFFFFFF";
    }
}
