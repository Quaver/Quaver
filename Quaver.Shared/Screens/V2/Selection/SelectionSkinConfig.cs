using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;
using Wobble.Graphics;
using Wobble.Graphics.UI.Navigation;

namespace Quaver.Shared.Screens.V2.Selection
{
    public enum SkinV2SelectionMapsetDisplayStyle
    {
        PartialBanner,
        FullBackground
    }

    public enum SkinV2SelectionBackgroundType
    {
        SolidColor,
        Image,
        Gradient,
        MapBackground
    }

    public sealed class SkinV2SelectionBackgroundConfig
    {
        [EnumDataType(typeof(SkinV2SelectionBackgroundType))]
        public SkinV2SelectionBackgroundType Type { get; set; } = SkinV2SelectionBackgroundType.SolidColor;

        [SkinVisibleWhen(nameof(Type), SkinV2SelectionBackgroundType.SolidColor)]
        [SkinColor] public string SolidColor { get; set; } = "#080D13FF";
        [SkinVisibleWhen(nameof(Type), SkinV2SelectionBackgroundType.Image)]
        [Required] public SkinV2BackgroundImageConfig Image { get; set; } = new();
        [SkinVisibleWhen(nameof(Type), SkinV2SelectionBackgroundType.Gradient)]
        [Required] public SkinV2BackgroundGradientConfig Gradient { get; set; } = new();
        // 0 is black and 100 is full brightness, matching the V1 setting.
        [SkinVisibleWhen(nameof(Type), SkinV2SelectionBackgroundType.MapBackground)]
        [Range(0, 100)] public int MapBackgroundBrightness { get; set; } = 15;

        internal SkinV2BackgroundConfig ToStandardBackground() => new()
        {
            Type = Type switch
            {
                SkinV2SelectionBackgroundType.Image => NavigationBarBackgroundType.Image,
                SkinV2SelectionBackgroundType.Gradient => NavigationBarBackgroundType.Gradient,
                _ => NavigationBarBackgroundType.SolidColor
            },
            SolidColor = SolidColor,
            Image = Image,
            Gradient = Gradient
        };
    }

    public sealed class SkinV2SelectionConfig
    {
        [Required, ConfigEditable]
        public SkinV2SelectionBackgroundConfig Background { get; set; } = new();

        // Reads Song Select skins saved before map backgrounds became a background type.
        [ConfigEditable, SkinEditorIgnore] public bool UseMapBackground { get; set; }

        [Required] public SkinV2SelectionLayoutConfig Layout { get; set; } = new();
        [Required] public SkinV2SelectionListConfig List { get; set; } = new();
        [Required] public SkinV2SelectionFilterConfig Filter { get; set; } = new();
        [Required] public SkinV2SelectionPlaylistConfig Playlist { get; set; } = new();
        [Required] public SkinV2SelectionLeftPanelConfig LeftPanel { get; set; } = new();
        [Required] public SkinV2SelectionLeaderboardConfig Leaderboard { get; set; } = new();
        [Required] public SkinV2SelectionPersonalBestConfig PersonalBest { get; set; } = new();
        [Required] public SkinV2SelectionModifiersConfig Modifiers { get; set; } = new();
        [Required] public SkinV2SelectionMapsetRowConfig Mapset { get; set; } = new()
        {
            Width = 955,
            Height = 98,
            TitleFont = SkinV2FontWeightsConfig.Bold,
            TitleFontSize = 22,
            Background = new("#181D25FF"),
            HoveredBackgroundColor = "#222C3AFF"
        };
        [Required] public SkinV2SelectionRowConfig Difficulty { get; set; } = new()
        {
            Width = 935,
            Height = 60,
            TitleFontSize = 20,
            Background = new("#181D25FF"),
            HoveredBackgroundColor = "#364E67FF",
            SelectedBackgroundColor = "#6B83B2FF"
        };
        [Required] public SkinV2SelectionSingleDifficultyConfig SingleDifficulty { get; set; } = new();
        [Required] public SkinV2SelectionDetailsConfig Details { get; set; } = new();

        [ConfigEditable, SkinV2CustomImages]
        public List<SkinV2CustomImageConfig> CustomElements { get; set; } = new();
    }

    public sealed class SkinV2SelectionPlaylistConfig
    {
        [Required, ConfigEditable]
        public SkinV2FillConfig Background { get; set; } = new("#26323CFF");
        [ConfigEditable, SkinColor] public string SelectedBackgroundColor { get; set; } = "#405D75FF";
        [ConfigEditable, SkinColor] public string TitleColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string DescriptionColor { get; set; } = "#C3C3C3FF";
        [ConfigEditable, SkinColor] public string CreatorColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string PillTextColor { get; set; } = "#FFFFFFFF";
        [Required, ConfigEditable]
        public SkinV2FillConfig MapCountPill { get; set; } = new("#181E25FF");
        [Required, ConfigEditable]
        public SkinV2FillConfig DifficultyPill { get; set; } = new("#181E25FF");
        [ConfigEditable, SkinColor] public string ModePillColor { get; set; } = "#137DD0FF";
        [ConfigEditable, SkinColor] public string RankedStatusPillColor { get; set; } = "#27B06EFF";
        [ConfigEditable, SkinColor] public string UnrankedStatusPillColor { get; set; } = "#F05280FF";
        [ConfigEditable, SkinColor] public string OtherStatusPillColor { get; set; } = "#778391FF";
        [ConfigEditable, SkinColor] public string EmptyTextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string ScrollbarColor { get; set; } = "#C5D3E7FF";
        [ConfigEditable, SkinColor] public string ScrollbarTrackColor { get; set; } = "#181E25FF";
    }

    public sealed class SkinV2SelectionLayoutConfig
    {
        public const float MinLeftPanelWidth = 320f;
        public const float MinRightPanelWidth = 658f;

        [Range(0, 2048)] public float HorizontalPadding { get; set; } = SkinV2Spacing.Spacing2Xs;
        [Range(0, 2048)] public float VerticalPadding { get; set; } = SkinV2Spacing.Spacing2Xs;
        [Range(0, 2048)] public float FooterGap { get; set; } = SkinV2Spacing.Spacing2Xs;
        [Range(0, 2048)] public float ContentGap { get; set; } = SkinV2Spacing.SpacingXl;
        [ConfigEditable, Range(MinLeftPanelWidth, 4096)] public float LeftPanelWidth { get; set; } = 665;
        [ConfigEditable, Range(MinRightPanelWidth, 4096)] public float RightPanelWidth { get; set; } = 1040;
        [Range(0, 256)] public float FilterListGap { get; set; } = 10;
    }

    public sealed class SkinV2SelectionFilterConfig
    {
        [Range(1, 512)] public float Height { get; set; } = 60;
        [Range(0, 128)] public float CornerRadius { get; set; } = 6;
        [Range(1, 256)] public float ExpandButtonSize { get; set; } = 40;
        [Range(0, 256)] public float ExpandButtonRightInset { get; set; } = 10;
        [Range(0, 256)] public float RowGap { get; set; } = 10;
        [Range(1, 256)] public float ExpandIconSize { get; set; } = 30;
        [Range(1, 1024)] public float SearchWidth { get; set; } = 492;
        [Range(1, 128)] public int SearchFontSize { get; set; } = 18;
        [Range(1, 128)] public float SearchIconSize { get; set; } = 22;
        [Range(1, 128)] public float SearchHelpIconSize { get; set; } = 32;
        [Range(2, 1024)] public float GroupToggleWidth { get; set; } = 204;
        [Range(1, 1024)] public float KeymodeDropdownWidth { get; set; } = 214;
        [Range(1, 1024)] public float DifficultyRangeWidth { get; set; } = 542;
        [Range(1, 512)] public float DifficultyInputWidth { get; set; } = 80;
        [Range(1, 1024)] public float GameDropdownWidth { get; set; } = 204;
        [Range(1, 256)] public float RangeTrackHeight { get; set; } = 30;
        [Range(1, 256)] public float RangeThumbWidth { get; set; } = 16;
        [Range(1, 256)] public float RangeThumbHeight { get; set; } = 40;
        [Range(1, 1024)] public float SortDropdownWidth { get; set; } = 264;
        [Range(0, 10000)] public int ExpansionMilliseconds { get; set; } = 180;
        [Required, ConfigEditable]
        public SkinV2FillConfig Background { get; set; } = new("#26313BFF");
        [ConfigEditable, SkinColor, Display(Name = "Button Color")]
        public string ExpandButtonColor { get; set; } = "#161D26FF";
        [ConfigEditable, SkinColor] public string ExpandIconColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string SearchTextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string SearchPlaceholderColor { get; set; } = "#6B83B2FF";
        [ConfigEditable, SkinColor] public string SelectedControlColor { get; set; } = "#6B83B2FF";
        [ConfigEditable, SkinColor] public string RangeTrackColor { get; set; } = "#161D26FF";
        [ConfigEditable, SkinColor] public string RangeSelectedColor { get; set; } = "#6B83B2FF";
        [ConfigEditable, SkinColor] public string RangeThumbColor { get; set; } = "#FFFFFFFF";
    }

    public sealed class SkinV2SelectionLeftPanelConfig
    {
        [Range(1, 512)] public float HeaderHeight { get; set; } = 60;
        [Range(1, 2048)] public float LeaderboardContentHeight { get; set; } = 700;
        [Range(1, 512)] public float LeaderboardFooterHeight { get; set; } = 130;
        [Range(1, 512)] public float ModifiersFooterHeight { get; set; } = 60;
        [Range(0, 256)] public float Gap { get; set; } = 10;
        [Range(0, 256)] public float Padding { get; set; } = 10;
        [Range(0, 256)] public float ButtonGap { get; set; } = 10;
        [Range(0, 256)] public float ButtonHorizontalPadding { get; set; } = 10;
        [Range(1, 512)] public float ButtonHeight { get; set; } = 40;
        [Range(0, 128)] public float CornerRadius { get; set; } = 6;
        [SkinFont] public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;
        [Range(1, 256)] public int FontSize { get; set; } = 18;
        [Required, ConfigEditable]
        public SkinV2FillConfig Header { get; set; } = new("#273038FF");
        [Required, ConfigEditable]
        public SkinV2FillConfig Content { get; set; } = new("#273038FF");
        [Required, ConfigEditable]
        public SkinV2FillConfig Footer { get; set; } = new("#273038FF");
        [ConfigEditable, SkinColor] public string SelectedButtonColor { get; set; } = "#6B83B2FF";
        [ConfigEditable, SkinColor] public string UnselectedButtonColor { get; set; } = "#181E25FF";
        [ConfigEditable, SkinColor] public string TextColor { get; set; } = "#FFFFFFFF";
    }

    public sealed class SkinV2SelectionLeaderboardConfig
    {
        [Range(0, 256)] public float Padding { get; set; } = 10;
        [Range(0, 256)] public float Gap { get; set; } = 10;
        [Range(1, 512)] public float HeaderHeight { get; set; } = 40;
        [Range(1, 512)] public float RowHeight { get; set; } = 60;
        [Range(1, 2048)] public float TypeDropdownWidth { get; set; } = 204;
        [Range(1, 256)] public float GradeSize { get; set; } = 40;
        [Range(1, 256)] public float AvatarSize { get; set; } = 50;
        [Range(1, 256)] public float FlagSize { get; set; } = 24;
        [Range(1, 256)] public float RankWidth { get; set; } = 40;
        [Range(1, 256)] public float ModifierIconWidth { get; set; } = 45;
        [Range(1, 256)] public float ModifierIconHeight { get; set; } = 18;
        [Range(1, 256)] public float BeatabilityBarWidth { get; set; } = 5;
        [Range(1, 256)] public float BeatabilityBarHeight { get; set; } = 50;
        [Range(0, 128)] public float BeatabilityBarRadius { get; set; } = 2;
        [Range(0, 128)] public float CornerRadius { get; set; } = 6;
        [Range(1, 128)] public float ScrollbarWidth { get; set; } = 10;
        [SkinFont] public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;
        [Range(1, 256)] public int FontSize { get; set; } = 18;
        [Range(1, 256)] public int MetadataFontSize { get; set; } = 14;
        [Range(1, 256)] public int RatingFontSize { get; set; } = 22;
        [Required, ConfigEditable] public SkinV2FillConfig RowBackground { get; set; } = new("#181E25FF");
        [SkinColor, SkinEditorIgnore] public string FooterLabelColor { get; set; } = "#4B5973FF";
        [Required, ConfigEditable] public SkinV2FillConfig RowHover { get; set; } = new("#354451FF");
        [ConfigEditable, SkinColor] public string SelectedColor { get; set; } = "#6B83B2FF";
        [ConfigEditable, SkinColor] public string TextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string MetadataColor { get; set; } = "#A3B2CDFF";
        [ConfigEditable, SkinColor] public string RecentScoreColor { get; set; } = "#6EF7F7FF";
        [ConfigEditable, SkinColor] public string RatingColor { get; set; } = "#F2C94CFF";
        [ConfigEditable, SkinColor] public string BeatableColor { get; set; } = "#5DC7F9FF";
        [ConfigEditable, SkinColor] public string UnbeatableColor { get; set; } = "#FF3A6FFF";
        [ConfigEditable, SkinColor] public string ScrollbarColor { get; set; } = "#D9E3F4FF";
        [ConfigEditable, SkinColor] public string ScrollbarTrackColor { get; set; } = "#181E25FF";
        [Required, ConfigEditable] public SkinV2FillConfig WatchButtonBackground { get; set; } = new("#364E67FF");
        [Required, ConfigEditable] public SkinV2FillConfig UpdateButtonBackground { get; set; } = new("#F4B15BFF");
    }

    public sealed class SkinV2SelectionPersonalBestConfig
    {
        [Required, ConfigEditable] public SkinV2FillConfig Background { get; set; } = new("#273038FF");
        [ConfigEditable, SkinColor] public string LabelColor { get; set; } = "#4B5973FF";
        [ConfigEditable, SkinColor] public string ComponentColor { get; set; } = "#181E25FF";
        [Required, ConfigEditable] public SkinV2FillConfig RowBackground { get; set; } = new("#181E25FF");
        [Required, ConfigEditable] public SkinV2FillConfig RowHover { get; set; } = new("#354451FF");
        [ConfigEditable, SkinColor] public string TextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string MetadataColor { get; set; } = "#A3B2CDFF";
        [ConfigEditable, SkinColor] public string RecentScoreColor { get; set; } = "#6EF7F7FF";
        [ConfigEditable, SkinColor] public string RatingColor { get; set; } = "#F2C94CFF";
        [ConfigEditable, SkinColor] public string BeatableColor { get; set; } = "#5DC7F9FF";
        [ConfigEditable, SkinColor] public string UnbeatableColor { get; set; } = "#FF3A6FFF";

        internal SkinV2SelectionLeaderboardConfig ToLeaderboardRowConfig(SkinV2SelectionLeaderboardConfig leaderboard) => new()
        {
            Padding = leaderboard.Padding,
            Gap = leaderboard.Gap,
            HeaderHeight = leaderboard.HeaderHeight,
            RowHeight = leaderboard.RowHeight,
            TypeDropdownWidth = leaderboard.TypeDropdownWidth,
            GradeSize = leaderboard.GradeSize,
            AvatarSize = leaderboard.AvatarSize,
            FlagSize = leaderboard.FlagSize,
            RankWidth = leaderboard.RankWidth,
            ModifierIconWidth = leaderboard.ModifierIconWidth,
            ModifierIconHeight = leaderboard.ModifierIconHeight,
            BeatabilityBarWidth = leaderboard.BeatabilityBarWidth,
            BeatabilityBarHeight = leaderboard.BeatabilityBarHeight,
            BeatabilityBarRadius = leaderboard.BeatabilityBarRadius,
            CornerRadius = leaderboard.CornerRadius,
            ScrollbarWidth = leaderboard.ScrollbarWidth,
            Font = leaderboard.Font,
            FontSize = leaderboard.FontSize,
            MetadataFontSize = leaderboard.MetadataFontSize,
            RatingFontSize = leaderboard.RatingFontSize,
            RowBackground = RowBackground,
            FooterLabelColor = LabelColor,
            RowHover = RowHover,
            SelectedColor = leaderboard.SelectedColor,
            TextColor = TextColor,
            MetadataColor = MetadataColor,
            RecentScoreColor = RecentScoreColor,
            RatingColor = RatingColor,
            BeatableColor = BeatableColor,
            UnbeatableColor = UnbeatableColor,
            ScrollbarColor = leaderboard.ScrollbarColor,
            ScrollbarTrackColor = leaderboard.ScrollbarTrackColor,
            WatchButtonBackground = leaderboard.WatchButtonBackground,
            UpdateButtonBackground = leaderboard.UpdateButtonBackground
        };
    }

    public sealed class SkinV2SelectionModifiersConfig
    {
        [Range(1, 256)] public float RowHeight { get; set; } = 40;
        [Range(0, 256)] public float RowGap { get; set; } = 10;
        [Range(0, 256)] public float HorizontalInset { get; set; } = 10;
        [Range(1, 2048)] public float JudgementLabelWidth { get; set; } = 420;
        [Range(1, 2048)] public float SpeedLabelWidth { get; set; } = 303;
        [Range(0, 128)] public float CornerRadius { get; set; } = 6;
        [Range(0, 256)] public float LabelPadding { get; set; } = 10;
        [Range(0, 256)] public float ControlPadding { get; set; } = 10;
        [Range(1, 1024)] public float SpeedTrackWidth { get; set; } = 230;
        [Range(1, 256)] public float SpeedTrackHeight { get; set; } = 22;
        [Range(1, 512)] public float ResetButtonWidth { get; set; } = 205;
        [SkinFont] public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;
        [Range(1, 256)] public int FontSize { get; set; } = 18;
        [ConfigEditable, SkinColor] public string RowColor { get; set; } = "#181E25FF";
        [ConfigEditable, SkinColor] public string SectionColor { get; set; } = "#53617FFF";
        [ConfigEditable, SkinColor] public string SectionTextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string DescriptionColor { get; set; } = "#B9C8E5FF";
        [ConfigEditable, SkinColor] public string DropdownItemColor { get; set; } = "#4A607BFF";
        [ConfigEditable, SkinColor] public string DropdownHoverColor { get; set; } = "#354451FF";
        [ConfigEditable, SkinColor] public string DropdownSelectedItemColor { get; set; } = "#6B83B2FF";
        [ConfigEditable, SkinColor] public string DropdownTextColor { get; set; } = "#F2C94CFF";
        [ConfigEditable, SkinColor] public string DropdownDividerColor { get; set; } = "#FFFFFF80";
        [ConfigEditable, SkinColor] public string DropdownScrollbarColor { get; set; } = "#D9E3F4FF";
        [ConfigEditable, SkinColor] public string DropdownScrollbarTrackColor { get; set; } = "#181E25FF";
    }

    public sealed class SkinV2SelectionListConfig
    {
        [ConfigEditable] public bool ShowBanners { get; set; } = true;
        [Range(0, 128)] public int Gap { get; set; } = 10;
        [Range(40, 512)] public int SingleDifficultyRowHeight { get; set; } = 110;
        [Range(1, 256)] public int SingleDifficultyContentHeight { get; set; } = 40;
        [Range(0, 256)] public int SingleDifficultyTopInset { get; set; } = 12;
        [Range(0, 256)] public int SingleDifficultyHeaderGap { get; set; } = 10;
        [Range(0, 256)] public int SingleDifficultyBottomInset { get; set; } = 10;
        [Range(1, 256)] public int SingleDifficultyGradeSize { get; set; } = 30;
        [Range(1, 256)] public int SingleDifficultyPillHeight { get; set; } = 30;
        [Range(0, 256)] public int SingleDifficultyLeftPadding { get; set; } = 5;
        [Range(0, 256)] public int SingleDifficultyContentInset { get; set; } = 10;
        [Range(1, 8192)] public int ScrollSpeed { get; set; } = 220;
        [Range(1, 10000)] public int ScrollMilliseconds { get; set; } = 1200;
        [Range(1, 64)] public int OverscanRows { get; set; } = 4;
        [Range(1, 64)] public float ScrollbarWidth { get; set; } = 10;
        [ConfigEditable, SkinColor] public string ScrollbarColor { get; set; } = "#C5D3E7FF";
        [ConfigEditable, SkinColor] public string ScrollbarTrackColor { get; set; } = "#181E25FF";
        [ConfigEditable, SkinColor] public string ExpandedMapsetBackgroundColor { get; set; } = "#273038FF";
    }

    public class SkinV2SelectionRowConfig
    {
        [Range(1, 4096)] public int Width { get; set; } = 900;
        [Range(40, 512)] public int Height { get; set; } = 80;
        [Range(0, 128)] public float CornerRadius { get; set; } = 6;
        [Range(0, 128)] public float Padding { get; set; } = SkinV2Spacing.SpacingBase;
        [SkinFont] public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;
        [SkinFont] public string TitleFont { get; set; } = SkinV2FontWeightsConfig.Bold;
        [Range(1, 256)] public int TitleFontSize { get; set; } = SkinV2FontSizesConfig.TextLg;
        [Range(1, 256)] public int ArtistFontSize { get; set; } = 18;
        [Range(1, 256)] public int CreatorFontSize { get; set; } = 16;
        [Range(1, 256)] public float PillHeight { get; set; } = 30;
        [Range(1, 4096)] public float PillMinimumWidth { get; set; } = 90;
        [Range(0, 256)] public float PillGap { get; set; } = 8;
        [Range(0, 256)] public float PillHorizontalPadding { get; set; } = 24;
        [Range(1, 256)] public int PillFontSize { get; set; } = 14;
        [Range(1, 256)] public float DifficultyPillHeight { get; set; } = 36;
        [Range(1, 256)] public float DifficultyGradeSize { get; set; } = 40;
        [Range(0, 256)] public float DifficultyLeftPadding { get; set; } = 10;
        [Range(0, 256)] public float DifficultyGradeGap { get; set; } = 10;
        [Range(1, 4096)] public float DifficultyPillMinimumWidth { get; set; } = 90;
        [Range(0, 256)] public float DifficultyPillHorizontalPadding { get; set; } = 20;
        [Range(1, 256)] public int DifficultyPillFontSize { get; set; } = 16;
        [Range(0, 256)] public float DifficultyContentGap { get; set; } = 12;
        [Range(0, 256)] public float DifficultyStatsGap { get; set; } = 24;
        [Range(0, 256)] public float DifficultyStatGroupGap { get; set; } = 15;
        [Range(0, 256)] public float DifficultyStatItemGap { get; set; } = 8;
        [Range(0, 256)] public float DifficultyRightPadding { get; set; } = 10;
        [Range(1, 256)] public float DifficultyStatIconSize { get; set; } = 24;
        [Range(1, 256)] public int DifficultyStatFontSize { get; set; } = 18;
        [Range(1, 256)] public float BannerStatPillHeight { get; set; } = 30;
        [Range(0, 256)] public float BannerStatPillPadding { get; set; } = 16;
        [Range(0, 256)] public float BannerStatInset { get; set; } = 8;
        [Range(1, 256)] public float BannerStatIconSize { get; set; } = 18;
        [Range(1, 256)] public int BannerStatFontSize { get; set; } = 14;
        [Required, ConfigEditable]
        public SkinV2FillConfig Background { get; set; } = new("#162333FF");
        [ConfigEditable, SkinColor] public string HoveredBackgroundColor { get; set; } = "#263C55FF";
        [ConfigEditable, SkinColor] public string SelectedBackgroundColor { get; set; } = "#44618CFF";
        [ConfigEditable, SkinColor] public string TextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string SecondaryTextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string CreatorTextColor { get; set; } = "#F2C94CFF";
        [ConfigEditable, SkinColor] public string PillTextColor { get; set; } = "#FFFFFFFF";
        [Required, ConfigEditable] public SkinV2FillConfig DifficultyPill { get; set; } = new("#273038FF");
        [ConfigEditable, SkinColor] public string DifficultyStatColor { get; set; } = "#FFFFFFFF";
    }

    public class SkinV2SelectionMapsetRowConfig : SkinV2SelectionRowConfig
    {
        [Required, ConfigEditable] public SkinV2FillConfig FourKeysPill { get; set; } = new("#0587E5FF");
        [Required, ConfigEditable] public SkinV2FillConfig SevenKeysPill { get; set; } = new("#9B51E0FF");
        [Required, ConfigEditable] public SkinV2FillConfig MixedKeysPill { get; set; } = new("#808080FF");
        [Required, ConfigEditable] public SkinV2FillConfig RankedPill { get; set; } = new("#27B06EFF");
        [Required, ConfigEditable] public SkinV2FillConfig UnrankedPill { get; set; } = new("#F9645DFF");
        [Required, ConfigEditable] public SkinV2FillConfig UnsubmittedPill { get; set; } = new("#808080FF");
        [Required, ConfigEditable] public SkinV2FillConfig LengthPill { get; set; } = new("#111820E6");
        [Required, ConfigEditable] public SkinV2FillConfig BpmPill { get; set; } = new("#111820E6");
        [Required, ConfigEditable] public SkinV2FillConfig FourSevenKeysPill { get; set; } = new("#5969E2FF");
        [Required, ConfigEditable] public SkinV2FillConfig VariousPill { get; set; } = new("#0FBAE5FF");
        [Required, ConfigEditable] public SkinV2FillConfig OsuPill { get; set; } = new("#EE5FACFF");
        [Required, ConfigEditable] public SkinV2FillConfig EtternaPill { get; set; } = new("#60407FFF");

        [ConfigEditable, EnumDataType(typeof(SkinV2SelectionMapsetDisplayStyle))]
        public SkinV2SelectionMapsetDisplayStyle DisplayStyle { get; set; } =
            SkinV2SelectionMapsetDisplayStyle.FullBackground;
        [Range(1, 4096)] public int PartialBannerWidth { get; set; } = 360;
        [Range(1, 4096)] public int PartialBannerHeight { get; set; } = 70;
        [Range(0, 256)] public int PartialBannerRightInset { get; set; } = 10;
        [Range(0, 128)] public float PartialBannerCornerRadius { get; set; } = 6;
        [Range(1, 256)] public float PartialBannerStatPillHeight { get; set; } = 30;
        [Range(0, 256)] public int LeftBorderWidth { get; set; } = 10;
        [Range(0, 256)] public int ContentStripGap { get; set; } = 15;
        [ConfigEditable, SkinColor] public string LeftBorderColor { get; set; } = "#181D25FF";
        [ConfigEditable, SkinColor] public string SelectedLeftBorderColor { get; set; } = "#6B83B2FF";
        [Required, ConfigEditable] public SkinV2SelectionRowGradientConfig NormalGradient { get; set; } =
            new("#181D25F5", "#181D25D9", "#181D2559", "#181D2540");
        [Required, ConfigEditable] public SkinV2SelectionRowGradientConfig HoveredGradient { get; set; } =
            new("#222C3AF5", "#222C3AE3", "#222C3A7D", "#222C3A66");
        [Required, ConfigEditable] public SkinV2SelectionRowGradientConfig SelectedGradient { get; set; } =
            new("#394458FF", "#394458E3", "#3944587D", "#3944585C");
    }

    public sealed class SkinV2SelectionSingleDifficultyConfig
    {
        [Required, ConfigEditable]
        public SkinV2FillConfig DifficultyBackground { get; set; } = new("#181D25FF");
        [Required, ConfigEditable] public SkinV2FillConfig DifficultyPill { get; set; } = new("#273038FF");
        [ConfigEditable, SkinColor] public string DifficultyStatColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable] public bool ShowLengthStat { get; set; } = true;
        [ConfigEditable] public bool ShowBpmStat { get; set; } = true;
        [ConfigEditable] public bool ShowLongNoteStat { get; set; } = true;
        [Required, ConfigEditable]
        public SkinV2FillConfig Background { get; set; } = new("#181D25FF");
        [ConfigEditable, SkinColor] public string TextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string CreatorTextColor { get; set; } = "#F2C94CFF";
        [ConfigEditable, SkinColor] public string PillTextColor { get; set; } = "#FFFFFFFF";
        [ConfigEditable, SkinColor] public string LeftBorderColor { get; set; } = "#181D25FF";
        [ConfigEditable, SkinColor] public string SelectedLeftBorderColor { get; set; } = "#6B83B2FF";
        [Required, ConfigEditable] public SkinV2SelectionRowGradientConfig NormalGradient { get; set; } =
            new("#181D25F5", "#181D25D9", "#181D2559", "#181D2540");
        [Required, ConfigEditable] public SkinV2SelectionRowGradientConfig HoveredGradient { get; set; } =
            new("#222C3AF5", "#222C3AE3", "#222C3A7D", "#222C3A66");
        [Required, ConfigEditable] public SkinV2SelectionRowGradientConfig SelectedGradient { get; set; } =
            new("#394458FF", "#394458E3", "#3944587D", "#3944585C");

        internal SkinV2SelectionMapsetRowConfig ToMapsetRowConfig(SkinV2SelectionMapsetRowConfig mapset) => new()
        {
            Width = mapset.Width,
            Height = mapset.Height,
            CornerRadius = mapset.CornerRadius,
            Padding = mapset.Padding,
            Font = mapset.Font,
            TitleFont = mapset.TitleFont,
            TitleFontSize = mapset.TitleFontSize,
            ArtistFontSize = mapset.ArtistFontSize,
            CreatorFontSize = mapset.CreatorFontSize,
            PillHeight = mapset.PillHeight,
            PillMinimumWidth = mapset.PillMinimumWidth,
            PillGap = mapset.PillGap,
            PillHorizontalPadding = mapset.PillHorizontalPadding,
            PillFontSize = mapset.PillFontSize,
            DifficultyPillHeight = mapset.DifficultyPillHeight,
            DifficultyGradeSize = mapset.DifficultyGradeSize,
            DifficultyLeftPadding = mapset.DifficultyLeftPadding,
            DifficultyGradeGap = mapset.DifficultyGradeGap,
            DifficultyPillMinimumWidth = mapset.DifficultyPillMinimumWidth,
            DifficultyPillHorizontalPadding = mapset.DifficultyPillHorizontalPadding,
            DifficultyPillFontSize = mapset.DifficultyPillFontSize,
            DifficultyContentGap = mapset.DifficultyContentGap,
            DifficultyStatsGap = mapset.DifficultyStatsGap,
            DifficultyStatGroupGap = mapset.DifficultyStatGroupGap,
            DifficultyStatItemGap = mapset.DifficultyStatItemGap,
            DifficultyRightPadding = mapset.DifficultyRightPadding,
            DifficultyStatIconSize = mapset.DifficultyStatIconSize,
            DifficultyStatFontSize = mapset.DifficultyStatFontSize,
            BannerStatPillHeight = mapset.BannerStatPillHeight,
            BannerStatPillPadding = mapset.BannerStatPillPadding,
            BannerStatInset = mapset.BannerStatInset,
            BannerStatIconSize = mapset.BannerStatIconSize,
            BannerStatFontSize = mapset.BannerStatFontSize,
            DisplayStyle = mapset.DisplayStyle,
            PartialBannerWidth = mapset.PartialBannerWidth,
            PartialBannerHeight = mapset.PartialBannerHeight,
            PartialBannerRightInset = mapset.PartialBannerRightInset,
            PartialBannerCornerRadius = mapset.PartialBannerCornerRadius,
            PartialBannerStatPillHeight = mapset.PartialBannerStatPillHeight,
            LeftBorderWidth = mapset.LeftBorderWidth,
            ContentStripGap = mapset.ContentStripGap,
            Background = Background,
            HoveredBackgroundColor = mapset.HoveredBackgroundColor,
            SelectedBackgroundColor = mapset.SelectedBackgroundColor,
            TextColor = TextColor,
            SecondaryTextColor = mapset.SecondaryTextColor,
            CreatorTextColor = CreatorTextColor,
            PillTextColor = PillTextColor,
            DifficultyPill = DifficultyPill,
            DifficultyStatColor = DifficultyStatColor,
            LeftBorderColor = LeftBorderColor,
            SelectedLeftBorderColor = SelectedLeftBorderColor,
            NormalGradient = NormalGradient,
            HoveredGradient = HoveredGradient,
            SelectedGradient = SelectedGradient
        };

        internal SkinV2SelectionRowConfig ToDifficultyRowConfig(SkinV2SelectionRowConfig difficulty) => new()
        {
            Width = difficulty.Width,
            Height = difficulty.Height,
            CornerRadius = difficulty.CornerRadius,
            Padding = difficulty.Padding,
            Font = difficulty.Font,
            TitleFont = difficulty.TitleFont,
            TitleFontSize = difficulty.TitleFontSize,
            ArtistFontSize = difficulty.ArtistFontSize,
            CreatorFontSize = difficulty.CreatorFontSize,
            PillHeight = difficulty.PillHeight,
            PillMinimumWidth = difficulty.PillMinimumWidth,
            PillGap = difficulty.PillGap,
            PillHorizontalPadding = difficulty.PillHorizontalPadding,
            PillFontSize = difficulty.PillFontSize,
            DifficultyPillHeight = difficulty.DifficultyPillHeight,
            DifficultyGradeSize = difficulty.DifficultyGradeSize,
            DifficultyLeftPadding = difficulty.DifficultyLeftPadding,
            DifficultyGradeGap = difficulty.DifficultyGradeGap,
            DifficultyPillMinimumWidth = difficulty.DifficultyPillMinimumWidth,
            DifficultyPillHorizontalPadding = difficulty.DifficultyPillHorizontalPadding,
            DifficultyPillFontSize = difficulty.DifficultyPillFontSize,
            DifficultyContentGap = difficulty.DifficultyContentGap,
            DifficultyStatsGap = difficulty.DifficultyStatsGap,
            DifficultyStatGroupGap = difficulty.DifficultyStatGroupGap,
            DifficultyStatItemGap = difficulty.DifficultyStatItemGap,
            DifficultyRightPadding = difficulty.DifficultyRightPadding,
            DifficultyStatIconSize = difficulty.DifficultyStatIconSize,
            DifficultyStatFontSize = difficulty.DifficultyStatFontSize,
            BannerStatPillHeight = difficulty.BannerStatPillHeight,
            BannerStatPillPadding = difficulty.BannerStatPillPadding,
            BannerStatInset = difficulty.BannerStatInset,
            BannerStatIconSize = difficulty.BannerStatIconSize,
            BannerStatFontSize = difficulty.BannerStatFontSize,
            Background = DifficultyBackground,
            HoveredBackgroundColor = difficulty.HoveredBackgroundColor,
            SelectedBackgroundColor = difficulty.SelectedBackgroundColor,
            TextColor = difficulty.TextColor,
            SecondaryTextColor = difficulty.SecondaryTextColor,
            CreatorTextColor = difficulty.CreatorTextColor,
            PillTextColor = difficulty.PillTextColor,
            DifficultyPill = DifficultyPill,
            DifficultyStatColor = DifficultyStatColor
        };
    }

    public sealed class SkinV2SelectionRowGradientConfig
    {
        [SkinV2GradientStops]
        public List<SkinV2GradientStopConfig> Stops { get; set; } = new()
        {
            new SkinV2GradientStopConfig(0, "#FFFFFFFF"),
            new SkinV2GradientStopConfig(1, "#FFFFFF00")
        };

        public SkinV2SelectionRowGradientConfig()
        {
        }

        public SkinV2SelectionRowGradientConfig(string start, string firstMiddle,
            string secondMiddle, string end)
        {
            Stops = new List<SkinV2GradientStopConfig>
            {
                new(0, start),
                new(0.35f, firstMiddle),
                new(0.85f, secondMiddle),
                new(1, end)
            };
        }
    }

    public sealed class SkinV2SelectionDetailsConfig
    {
        [SkinFont] public string Font { get; set; } = SkinV2FontWeightsConfig.SemiBold;
        [Range(1, 256)] public int FontSize { get; set; } = SkinV2FontSizesConfig.TextBase;
        [ConfigEditable, SkinColor] public string SecondaryTextColor { get; set; } = "#B8C4D1FF";
    }
}
