using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby
{
    /// <summary>
    ///     Skin configuration owned by the V2 Multiplayer Lobby screen.
    /// </summary>
    public sealed class SkinV2MultiplayerLobbyConfig
    {
        [Required]
        [ConfigEditable]
        public SkinV2BackgroundConfig Background { get; set; } =
            new SkinV2BackgroundConfig { SolidColor = "#080D13FF" };

        [Required]
        public SkinV2MultiplayerLobbyLayoutConfig Layout { get; set; } =
            new SkinV2MultiplayerLobbyLayoutConfig();

        [Required]
        public SkinV2MultiplayerLobbySearchAreaConfig SearchArea { get; set; } =
            new SkinV2MultiplayerLobbySearchAreaConfig();

        [Required]
        public SkinV2MultiplayerLobbyFilterStyleConfig FilterStyle { get; set; } =
            new SkinV2MultiplayerLobbyFilterStyleConfig();

        [Required]
        public SkinV2MultiplayerLobbyFieldConfig Field { get; set; } =
            new SkinV2MultiplayerLobbyFieldConfig();

        [Required]
        public SkinV2MultiplayerLobbyButtonConfig Button { get; set; } =
            new SkinV2MultiplayerLobbyButtonConfig();

        [Required]
        public SkinV2MultiplayerLobbyDropdownConfig Dropdown { get; set; } =
            new SkinV2MultiplayerLobbyDropdownConfig();

        [Required]
        public SkinV2MultiplayerLobbyGameListConfig GameList { get; set; } =
            new SkinV2MultiplayerLobbyGameListConfig();

        [Required]
        public SkinV2SelectionMapsetRowConfig GameRow { get; set; } =
            new SkinV2SelectionMapsetRowConfig
            {
                DisplayStyle = SkinV2SelectionMapsetDisplayStyle.PartialBanner,
                Height = 86,
                PartialBannerHeight = 74,
                LeftBorderWidth = 10,
                TitleFontSize = SkinV2FontSizesConfig.Text2Xl,
                ArtistFontSize = SkinV2FontSizesConfig.TextBase,
                CreatorFontSize = SkinV2FontSizesConfig.TextBase,
                SecondaryTextColor = "#A3B2CDFF"
            };

        [Required]
        public SkinV2MultiplayerLobbyMatchInfoConfig MatchInfo { get; set; } =
            new SkinV2MultiplayerLobbyMatchInfoConfig();
    }

    public sealed class SkinV2MultiplayerLobbyLayoutConfig
    {
        [Range(0, 2048)]
        public float HorizontalPadding { get; set; } = SkinV2Spacing.SpacingXl;

        [Range(0, 2048)]
        public float TopPadding { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(1, 8192)]
        public float ReflowBreakpoint { get; set; } = 1120;

        [Range(0, 2048)]
        public float ListTopGap { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(0, 2048)]
        public float ListBottomPadding { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(1, 8192)]
        public float MatchInfoPanelWidth { get; set; } = 600;

        [Range(0, 2048)]
        public float MatchInfoPanelGap { get; set; } = 25;
    }

    public sealed class SkinV2MultiplayerLobbySearchAreaConfig
    {
        [Range(0, 2048)]
        public float Padding { get; set; } = SkinV2MarginsConfig.Md;

        [Range(0, 2048)]
        public float ColumnGap { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(0, 2048)]
        public float RowGap { get; set; } = SkinV2Spacing.Spacing2Xs;

        [Range(1, 8192)]
        public float CompactHeight { get; set; } = 60;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;
    }

    public sealed class SkinV2MultiplayerLobbyFilterStyleConfig
    {
        [ConfigEditable, SkinColor]
        public string BackgroundColor { get; set; } = "#26313BFF";

        [ConfigEditable, SkinColor]
        public string ControlColor { get; set; } = "#161D26FF";

        [ConfigEditable, SkinColor]
        public string SelectedControlColor { get; set; } = "#6B83B2FF";

        [ConfigEditable, SkinColor]
        public string TextColor { get; set; } = "#FFFFFFFF";

        [ConfigEditable, SkinColor]
        public string PlaceholderColor { get; set; } = "#6B83B2FF";
    }

    public sealed class SkinV2MultiplayerLobbyFieldConfig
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

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [SkinFont]
        public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int FontSize { get; set; } = SkinV2FontSizesConfig.TextLg;
    }

    public sealed class SkinV2MultiplayerLobbyButtonConfig
    {
        [Range(1, 8192)]
        public float Height { get; set; } = 40;

        [Range(1, 8192)]
        public float ModeWidth { get; set; } = 204;

        [Range(1, 8192)]
        public float MapStatusWidth { get; set; } = 204;

        [Range(1, 8192)]
        public float VisibilityWidth { get; set; } = 204;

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
    }

    public sealed class SkinV2MultiplayerLobbyDropdownConfig
    {
        [Range(1, 8192)]
        public float ItemHeight { get; set; } = 40;

        [Range(0, 4096)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;
    }

    public sealed class SkinV2MultiplayerLobbyGameListConfig
    {
        [Range(0, 128)]
        public int Gap { get; set; } = 10;

        [Range(1, 8192)]
        public int ScrollSpeed { get; set; } = 220;

        [Range(1, 10000)]
        public int ScrollMilliseconds { get; set; } = 1200;

        [Range(1, 64)]
        public int OverscanRows { get; set; } = 4;

        [Range(1, 64)]
        public float ScrollbarWidth { get; set; } = 10;

        [Range(1, 256)]
        public int StatusFontSize { get; set; } = SkinV2FontSizesConfig.TextLg;

        [ConfigEditable, SkinColor]
        public string ScrollbarColor { get; set; } = "#C5D3E7FF";

        [ConfigEditable, SkinColor]
        public string ScrollbarTrackColor { get; set; } = "#181E25FF";

        [ConfigEditable, SkinColor]
        public string StatusTextColor { get; set; } = "#A3B2CDFF";

        [ConfigEditable, SkinColor]
        public string InProgressPillColor { get; set; } = "#E58B35FF";

        [ConfigEditable, SkinColor]
        public string RulesetPillColor { get; set; } = "#53617FFF";

        [ConfigEditable, SkinColor]
        public string LockPillColor { get; set; } = "#D94A64FF";
    }

    public sealed class SkinV2MultiplayerLobbyMatchInfoConfig
    {
        [Range(1, 512)]
        public float HeaderHeight { get; set; } = 60;

        [Range(1, 512)]
        public float BannerHeight { get; set; } = 136;

        [Range(1, 256)]
        public float RowHeight { get; set; } = 40;

        [Range(0, 128)]
        public float RowGap { get; set; } = 6;

        [Range(1, 512)]
        public float FooterHeight { get; set; } = 60;

        [Range(0, 256)]
        public float Gap { get; set; } = 10;

        [Range(0, 256)]
        public float Padding { get; set; } = 10;

        [Range(1, 256)]
        public float ActionButtonHeight { get; set; } = 40;

        [Range(0, 128)]
        public float CornerRadius { get; set; } = SkinV2BorderRadiusConfig.Normal;

        [Range(1, 64)]
        public float ScrollbarWidth { get; set; } = 10;

        [SkinFont]
        public string Font { get; set; } = SkinV2FontWeightsConfig.Bold;

        [Range(1, 256)]
        public int TitleFontSize { get; set; } = SkinV2FontSizesConfig.TextXl;

        [Range(1, 256)]
        public int FontSize { get; set; } = SkinV2FontSizesConfig.TextLg;

        [ConfigEditable, SkinColor]
        public string HeaderColor { get; set; } = "#273038FF";

        [ConfigEditable, SkinColor]
        public string ContentColor { get; set; } = "#273038FF";

        [ConfigEditable, SkinColor]
        public string FooterColor { get; set; } = "#273038FF";

        [ConfigEditable, SkinColor]
        public string RowColor { get; set; } = "#181E25FF";

        [ConfigEditable, SkinColor]
        public string AlternateRowColor { get; set; } = "#1D242DFF";

        [ConfigEditable, SkinColor]
        public string TextColor { get; set; } = "#FFFFFFFF";

        [ConfigEditable, SkinColor]
        public string LabelColor { get; set; } = "#A3B2CDFF";

        [ConfigEditable, SkinColor]
        public string EnabledValueColor { get; set; } = "#27B06EFF";

        [ConfigEditable, SkinColor]
        public string JoinButtonColor { get; set; } = "#27B06EFF";

        [ConfigEditable, SkinColor]
        public string SpectateButtonColor { get; set; } = "#6B83B2FF";

        [ConfigEditable, SkinColor]
        public string HistoryButtonColor { get; set; } = "#181E25FF";

        [ConfigEditable, SkinColor]
        public string ScrollbarColor { get; set; } = "#C5D3E7FF";

        [ConfigEditable, SkinColor]
        public string ScrollbarTrackColor { get; set; } = "#181E25FF";
    }
}
