using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.MultiplayerLobby.UI.Filter;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Screens.V2.UI.Filters;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     Top search and filter bar for the V2 Multiplayer Lobby screen,
    ///     modeled on the V2 Download screen search panel.
    /// </summary>
    internal sealed class MultiplayerLobbySearchPanel : Sprite
    {
        private MultiplayerLobbyState State { get; }
        private SkinV2MultiplayerLobbyConfig Config { get; }
        private WobbleFontStore FieldFont { get; }
        private WobbleFontStore ButtonFont { get; }
        private V2FilterFieldStyle SearchStyle { get; }
        private SkinV2DropdownConfig DropdownStyle { get; }
        private Container OverlayHost { get; }

        private V2FilterSearchTextbox SearchBox { get; set; }
        private List<V2DropdownBase> Dropdowns { get; } = new List<V2DropdownBase>();
        private Bindable<MultiplayerLobbyGameMode> FallbackMode { get; } =
            new Bindable<MultiplayerLobbyGameMode>(MultiplayerLobbyGameMode.All);
        private Bindable<MultiplayerLobbyMapStatus> FallbackMapStatus { get; } =
            new Bindable<MultiplayerLobbyMapStatus>(MultiplayerLobbyMapStatus.All);
        private Bindable<MultiplayerLobbyRoomVisibility> FallbackVisibility { get; } =
            new Bindable<MultiplayerLobbyRoomVisibility>(MultiplayerLobbyRoomVisibility.All);

        private Container LayoutRoot { get; set; }
        private FlexContainer TopRow { get; set; }
        private FlexItemOptions SearchItemOptions { get; set; }
        private List<float> TopRowItemBases { get; } = new List<float>();
        private float LastLayoutWidth { get; set; } = -1;
        private int TopRowLineCount { get; set; } = 1;
        private int LastResultCount { get; set; }

        internal bool HasFocusedFilter => SearchBox?.Focused == true;

        internal MultiplayerLobbySearchPanel(float width, MultiplayerLobbyState state,
            SkinV2MultiplayerLobbyConfig config, SkinV2DropdownConfig sharedDropdownConfig,
            Container overlayHost)
        {
            State = state;
            Config = config;
            OverlayHost = overlayHost;
            FieldFont = FontManager.GetWobbleFont(config.Field.Font);
            ButtonFont = FontManager.GetWobbleFont(config.Button.Font);
            SearchStyle = CreateFieldStyle(config);
            DropdownStyle = CreateDropdownStyle(config, sharedDropdownConfig);
            Size = new ScalableVector2(width, config.SearchArea.CompactHeight);
            Tint = SkinV2Color.Parse(config.FilterStyle.BackgroundColor);

            RebuildLayout();
        }

        public override void Update(GameTime gameTime)
        {
            if (SearchBox != null && SearchBox.Focused && !DialogManager.IsInputAllowed(SearchBox))
                SearchBox.Focused = false;

            UpdateResponsiveLayout();
            base.Update(gameTime);
        }

        internal void SetResultCount(int count)
        {
            LastResultCount = Math.Max(0, count);
            var suffix = MultiplayerLobbyLocalization.Get(LastResultCount == 1 ? "GameFound" : "GamesFound");
            SearchBox?.SetResultsText($"{LastResultCount:N0} {suffix}");
        }

        public override void Destroy()
        {
            CloseDropdowns();
            FallbackMode.Dispose();
            FallbackMapStatus.Dispose();
            FallbackVisibility.Dispose();
            base.Destroy();
        }

        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();
            if (Config != null && Width > 0 && Height > 0)
            {
                var texture = RoundedRectTextureCache.Get(Width, Height, Config.SearchArea.CornerRadius);
                if (Image != texture)
                    Image = texture;
            }
        }

        private void RebuildLayout()
        {
            CloseDropdowns();
            LayoutRoot?.Destroy();
            Dropdowns.Clear();
            TopRowItemBases.Clear();

            LayoutRoot = new Container
            {
                Parent = this,
                Size = Size
            };

            TopRow = new FlexContainer
            {
                Parent = LayoutRoot,
                Direction = FlexDirection.Row,
                Wrap = FlexWrap.Wrap,
                JustifyContent = FlexJustifyContent.FlexStart,
                AlignItems = FlexAlignItems.Center,
                AlignContent = FlexAlignContent.FlexStart,
                RowGap = Config.SearchArea.RowGap,
                ColumnGap = Config.SearchArea.ColumnGap
            };

            SearchBox = new V2FilterSearchTextbox(
                State.SearchQuery,
                MultiplayerLobbyLocalization.Get("SearchForGames"),
                FieldFont,
                Config.Field.FontSize,
                SearchStyle,
                Config.Field.SearchWidth,
                showClearButton: true)
            {
                Parent = TopRow
            };
            SetResultCount(LastResultCount);
            SearchItemOptions = new FlexItemOptions
            {
                Basis = Config.Field.SearchWidth,
                Grow = 1,
                Shrink = 1
            };
            TopRow.SetItemOptions(SearchBox, SearchItemOptions);
            TopRowItemBases.Add(Config.Field.SearchWidth);

            var modeDropdown = CreateDropdown(
                Config.Button.ModeWidth,
                ConfigManager.MultiplayerLobbyGameModeType ?? FallbackMode,
                GetModeOptions());
            var mapStatusDropdown = CreateDropdown(
                Config.Button.MapStatusWidth,
                ConfigManager.MultiplayerLobbyMapStatusType ?? FallbackMapStatus,
                GetMapStatusOptions());
            var visibilityDropdown = CreateDropdown(
                Config.Button.VisibilityWidth,
                ConfigManager.MultiplayerLobbyVisibilityType ?? FallbackVisibility,
                GetVisibilityOptions());

            AddFixed(modeDropdown, Config.Button.ModeWidth);
            AddFixed(mapStatusDropdown, Config.Button.MapStatusWidth);
            AddFixed(visibilityDropdown, Config.Button.VisibilityWidth);

            LastLayoutWidth = -1;
            UpdateResponsiveLayout(true);
        }

        private void AddFixed(Drawable child, float basis)
        {
            child.Parent = TopRow;
            TopRow.SetItemOptions(child, new FlexItemOptions
            {
                Basis = basis,
                Grow = 0,
                Shrink = 0
            });
            TopRowItemBases.Add(basis);
        }

        private V2Dropdown<T> CreateDropdown<T>(float width, Bindable<T> value,
            IReadOnlyList<KeyValuePair<T, string>> options)
        {
            var entries = options.Select(option =>
                (DropdownEntry<T>) new DropdownOption<T>(option.Key, option.Value)).ToList();

            var dropdown = new V2Dropdown<T>(width, value, entries, ButtonFont, DropdownStyle, OverlayHost)
            {
                MaxVisibleItems = entries.Count
            };
            Dropdowns.Add(dropdown);
            return dropdown;
        }

        private void UpdateResponsiveLayout(bool force = false)
        {
            if (!force && Math.Abs(Width - LastLayoutWidth) < 0.001f)
                return;

            LastLayoutWidth = Width;
            var padding = Config.SearchArea.Padding;
            var contentWidth = Math.Max(1, Width - padding * 2);
            var searchBasis = Width < Config.Layout.ReflowBreakpoint
                ? Config.Field.SearchMinimumWidth
                : Config.Field.SearchWidth;

            if (SearchItemOptions != null)
                SearchItemOptions.Basis = searchBasis;
            if (TopRowItemBases.Count > 0)
                TopRowItemBases[0] = searchBasis;

            TopRowLineCount = CountWrappedLines(TopRowItemBases, contentWidth);
            var targetHeight = Config.SearchArea.CompactHeight +
                               Math.Max(0, TopRowLineCount - 1) * (Config.Button.Height + Config.SearchArea.RowGap);

            if (Math.Abs(Height - targetHeight) > 0.001f)
                Height = targetHeight;

            LayoutRoot.Size = new ScalableVector2(Width, Height);
            TopRow.Position = new ScalableVector2(padding, padding);
            TopRow.Size = new ScalableVector2(contentWidth, Math.Max(1, Height - padding * 2));
            TopRow.RefreshLayout();
        }

        private int CountWrappedLines(IReadOnlyList<float> itemBases, float availableWidth)
        {
            if (itemBases.Count == 0)
                return 1;

            var lineCount = 1;
            var occupiedWidth = 0f;
            foreach (var itemBasis in itemBases)
            {
                var requiredWidth = occupiedWidth +
                                    (occupiedWidth > 0 ? Config.SearchArea.ColumnGap : 0) + itemBasis;
                if (occupiedWidth > 0 && requiredWidth > availableWidth)
                {
                    lineCount++;
                    occupiedWidth = itemBasis;
                    continue;
                }

                occupiedWidth = requiredWidth;
            }

            return lineCount;
        }

        private void CloseDropdowns()
        {
            foreach (var dropdown in Dropdowns)
                dropdown.CloseImmediatelyFromRegistry();
        }

        private static IReadOnlyList<KeyValuePair<MultiplayerLobbyGameMode, string>> GetModeOptions() => new[]
        {
            new KeyValuePair<MultiplayerLobbyGameMode, string>(
                MultiplayerLobbyGameMode.All,
                LocalizationManager.Get("Screen_Download_AllKeymodes")),
            new KeyValuePair<MultiplayerLobbyGameMode, string>(
                MultiplayerLobbyGameMode.Keys4,
                MultiplayerLobbyLocalization.Get("4Keys")),
            new KeyValuePair<MultiplayerLobbyGameMode, string>(
                MultiplayerLobbyGameMode.Keys7,
                MultiplayerLobbyLocalization.Get("7Keys"))
        };

        private static IReadOnlyList<KeyValuePair<MultiplayerLobbyMapStatus, string>> GetMapStatusOptions() => new[]
        {
            new KeyValuePair<MultiplayerLobbyMapStatus, string>(
                MultiplayerLobbyMapStatus.All,
                MultiplayerLobbyLocalization.Get("AllMaps")),
            new KeyValuePair<MultiplayerLobbyMapStatus, string>(
                MultiplayerLobbyMapStatus.Imported,
                MultiplayerLobbyLocalization.Get("Imported")),
            new KeyValuePair<MultiplayerLobbyMapStatus, string>(
                MultiplayerLobbyMapStatus.Uploaded,
                MultiplayerLobbyLocalization.Get("Uploaded")),
            new KeyValuePair<MultiplayerLobbyMapStatus, string>(
                MultiplayerLobbyMapStatus.Unsubmitted,
                MultiplayerLobbyLocalization.Get("Unsubmitted"))
        };

        private static IReadOnlyList<KeyValuePair<MultiplayerLobbyRoomVisibility, string>> GetVisibilityOptions() => new[]
        {
            new KeyValuePair<MultiplayerLobbyRoomVisibility, string>(
                MultiplayerLobbyRoomVisibility.All,
                MultiplayerLobbyLocalization.Get("AllRooms")),
            new KeyValuePair<MultiplayerLobbyRoomVisibility, string>(
                MultiplayerLobbyRoomVisibility.Open,
                MultiplayerLobbyLocalization.Get("Open")),
            new KeyValuePair<MultiplayerLobbyRoomVisibility, string>(
                MultiplayerLobbyRoomVisibility.Full,
                MultiplayerLobbyLocalization.Get("Full")),
            new KeyValuePair<MultiplayerLobbyRoomVisibility, string>(
                MultiplayerLobbyRoomVisibility.Password,
                MultiplayerLobbyLocalization.Get("Password"))
        };

        private static V2FilterFieldStyle CreateFieldStyle(SkinV2MultiplayerLobbyConfig config) =>
            new V2FilterFieldStyle
            {
                Height = config.Field.Height,
                SearchIconSize = config.Field.SearchIconSize,
                SearchIconInset = config.Field.SearchIconInset,
                CornerRadius = config.Field.CornerRadius,
                BackgroundColor = SkinV2Color.Parse(config.FilterStyle.ControlColor),
                TextColor = SkinV2Color.Parse(config.FilterStyle.TextColor),
                PlaceholderColor = SkinV2Color.Parse(config.FilterStyle.PlaceholderColor),
                CursorColor = SkinV2Color.Parse(config.FilterStyle.TextColor)
            };

        private static SkinV2DropdownConfig CreateDropdownStyle(SkinV2MultiplayerLobbyConfig config,
            SkinV2DropdownConfig sharedConfig) => new SkinV2DropdownConfig
        {
            Height = config.Button.Height,
            ItemHeight = config.Dropdown.ItemHeight,
            HorizontalPadding = config.Button.HorizontalPadding,
            MenuGap = sharedConfig.MenuGap,
            ItemSpacing = sharedConfig.ItemSpacing,
            CornerRadius = config.Dropdown.CornerRadius,
            IconSize = config.Button.IconSize,
            ChevronWidth = sharedConfig.ChevronWidth,
            ChevronHeight = sharedConfig.ChevronHeight,
            DividerInset = sharedConfig.DividerInset,
            DividerThickness = sharedConfig.DividerThickness,
            DefaultMaxVisibleItems = sharedConfig.DefaultMaxVisibleItems,
            ScrollbarWidth = sharedConfig.ScrollbarWidth,
            AnimationDurationMilliseconds = sharedConfig.AnimationDurationMilliseconds,
            Font = config.Button.Font,
            FontSize = config.Button.FontSize,
            TriggerColor = config.FilterStyle.ControlColor,
            ItemColor = SkinV2DropdownConfig.DefaultItemColor,
            HoverColor = sharedConfig.HoverColor,
            SelectedItemColor = sharedConfig.SelectedItemColor,
            TextColor = sharedConfig.TextColor,
            SelectedTextColor = sharedConfig.SelectedTextColor,
            IconColor = sharedConfig.IconColor,
            DividerColor = sharedConfig.DividerColor,
            ScrollbarColor = sharedConfig.ScrollbarColor,
            ScrollbarTrackColor = sharedConfig.ScrollbarTrackColor
        };
    }
}
