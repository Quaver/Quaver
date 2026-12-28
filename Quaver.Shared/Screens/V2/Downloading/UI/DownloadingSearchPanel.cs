using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.Filter;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Screens.V2.UI.Filters;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     Search and filter header for the first V2 Download screen slice.
    /// </summary>
    internal sealed class DownloadingSearchPanel : Sprite
    {
        private DownloadingSearchState State { get; }

        private SkinV2DownloadingConfig Config { get; }

        private WobbleFontStore FieldFont { get; }

        private WobbleFontStore ButtonFont { get; }

        private V2FilterFieldStyle SearchStyle { get; }

        private V2FilterRangeStyle RangeStyle { get; }

        private SkinV2DropdownConfig DropdownStyle { get; }

        private Container OverlayHost { get; }

        private V2FilterSearchTextbox SearchBox { get; set; }

        private List<V2FilterTextbox> Textboxes { get; } = new List<V2FilterTextbox>();

        internal bool HasFocusedFilter => Textboxes.Any(textbox => textbox.Focused);

        private List<V2DropdownBase> ExtraDropdowns { get; } = new List<V2DropdownBase>();

        private Container LayoutRoot { get; set; }

        private FlexContainer TopRow { get; set; }

        private FlexContainer ExtraRow { get; set; }

        private bool LayoutDirty { get; set; }

        private bool IsNarrow { get; set; }

        private float LastLayoutWidth { get; set; } = -1;

        private float MapsetRightControlsWidth { get; set; }

        private List<float> TopRowItemBases { get; } = new List<float>();

        private List<float> ExtraRowItemBases { get; } = new List<float>();

        private FlexItemOptions SearchItemOptions { get; set; }

        private int TopRowLineCount { get; set; } = 1;

        private int ExtraRowLineCount { get; set; } = 1;

        public DownloadingSearchPanel(float width, DownloadingSearchState state, SkinV2DownloadingConfig config, SkinV2DropdownConfig sharedDropdownConfig, Container overlayHost)
        {
            State = state;
            Config = config;
            OverlayHost = overlayHost;
            FieldFont = FontManager.GetWobbleFont(config.Field.Font);
            ButtonFont = FontManager.GetWobbleFont(config.Button.Font);
            SearchStyle = CreateFieldStyle(config);
            RangeStyle = CreateRangeStyle(config);
            DropdownStyle = CreateDropdownStyle(config, sharedDropdownConfig);
            Size = new ScalableVector2(width, config.SearchArea.CompactHeight);
            Tint = SkinV2Color.Parse(config.FilterStyle.BackgroundColor);

            State.ActiveTab.ValueChanged += OnTabChanged;
            State.ShowOwnedMapsets.ValueChanged += OnOwnedChanged;
            State.ShowOwnedPlaylists.ValueChanged += OnOwnedChanged;
            State.ShowExplicitMapsets.ValueChanged += OnOwnedChanged;
            State.MapsetRankedStatuses.ValueChanged += OnMapsetRankedChanged;

            RebuildLayout();
        }

        public override void Update(GameTime gameTime)
        {
            if (LayoutDirty)
                RebuildLayout();

            UpdateResponsiveLayout();
            base.Update(gameTime);
        }

        public void SetResultCount(long count)
        {
            SearchBox?.SetResultsText($"{Math.Max(0, count):N0} {LocalizationManager.Get("Screen_Selection_ResultsFound")}");
        }

        public override void Destroy()
        {
            State.ActiveTab.ValueChanged -= OnTabChanged;
            State.ShowOwnedMapsets.ValueChanged -= OnOwnedChanged;
            State.ShowOwnedPlaylists.ValueChanged -= OnOwnedChanged;
            State.ShowExplicitMapsets.ValueChanged -= OnOwnedChanged;
            State.MapsetRankedStatuses.ValueChanged -= OnMapsetRankedChanged;
            CloseExtraDropdowns();
            base.Destroy();
        }

        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();
            if (Config != null)
            {
                var texture = RoundedRectTextureCache.Get(Width, Height,
                    Config.SearchArea.CornerRadius);
                if (Image != texture)
                    Image = texture;
            }
        }

        private void RebuildLayout()
        {
            LayoutDirty = false;
            CloseExtraDropdowns();
            LayoutRoot?.Destroy();
            ExtraDropdowns.Clear();
            Textboxes.Clear();
            TopRowItemBases.Clear();
            ExtraRowItemBases.Clear();
            SearchItemOptions = null;
            LayoutRoot = new Container
            {
                Parent = this,
                Size = Size
            };

            TopRow = CreateFlexRow(LayoutRoot);
            if (State.ActiveTab.Value == DownloadSearchTab.Mapsets)
            {
                BuildMapsetTopRow();
                ExtraRow = CreateFlexRow(LayoutRoot);
                ExtraRow.DrawOrder = 0;
                BuildMapsetExtraRow();
            }
            else
            {
                BuildPlaylistTopRow();
                ExtraRow = null;
            }

            TopRow.DrawOrder = 10;
            LastLayoutWidth = -1;
            UpdateResponsiveLayout(true);
        }

        private FlexContainer CreateFlexRow(Drawable parent) => new FlexContainer
        {
            Parent = parent,
            Direction = FlexDirection.Row,
            Wrap = FlexWrap.Wrap,
            JustifyContent = FlexJustifyContent.FlexStart,
            AlignItems = FlexAlignItems.Center,
            AlignContent = FlexAlignContent.FlexStart,
            RowGap = Config.SearchArea.RowGap,
            ColumnGap = Config.SearchArea.ColumnGap
        };

        private void BuildMapsetTopRow()
        {
            var rightControls = CreateMapsetRightControls();
            MapsetRightControlsWidth = rightControls.Width;
            AddFixed(TopRow, CreateTabs());
            AddSearchBox(TopRow, State.MapsetQuery, "Screen_Download_SearchMaps", SelectionSearchHelpDialog.ShowDownloading, GetMapsetSearchWidth());
            AddFixed(TopRow, CreateDifficultyRange(), GetDifficultyRangeWidth());
            
            rightControls.Parent = TopRow;
            TopRow.SetItemOptions(rightControls, new FlexItemOptions { Basis = rightControls.Width, Grow = 1, Shrink = 0 });
            TopRowItemBases.Add(rightControls.Width);
        }

        private FlexContainer CreateMapsetRightControls()
        {
            var keymode = CreateKeymodeDropdown();
            var owned = CreateToggle("Screen_Download_OwnedMaps", Config.Button.OwnedMapsetsWidth, State.ShowOwnedMapsets.Value, () => State.ShowOwnedMapsets.Value = !State.ShowOwnedMapsets.Value);
            var explicitToggle = CreateExplicitToggle();
            var group = new FlexContainer
            {
                Size = new ScalableVector2(keymode.Width + owned.Width + explicitToggle.Width + Config.SearchArea.ColumnGap * 2, Config.Button.Height),
                Direction = FlexDirection.Row,
                Wrap = FlexWrap.NoWrap,
                JustifyContent = FlexJustifyContent.FlexEnd,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.SearchArea.ColumnGap
            };
            AddFixed(group, keymode);
            AddFixed(group, owned);
            AddFixed(group, explicitToggle);
            
            group.RefreshLayout();
            return group;
        }

        private void BuildMapsetExtraRow()
        {
            AddFixed(ExtraRow, CreateRankedButtons());
            AddFixed(ExtraRow, CreateDropdown(Config.Button.StaticSelectorWidth, State.Length, GetLengthOptions(), true));
            AddFixed(ExtraRow, CreateDropdown(Config.Button.StaticSelectorWidth, State.Combo, GetComboOptions(), true));
            var spacer = new Container
            {
                Parent = ExtraRow,
                Size = new ScalableVector2(1, Config.Button.Height)
            };
            ExtraRow.SetItemOptions(spacer, new FlexItemOptions { Basis = 1, Grow = 1, Shrink = 1 });
            ExtraRowItemBases.Add(1);

            AddFixed(ExtraRow, CreateSortControls(true));
        }

        private FlexContainer CreateRankedButtons()
        {
            var selected = State.MapsetRankedStatuses.Value;
            var ranked = CreateRankedButton(DownloadSearchRankedStatuses.Ranked, "Screen_Download_Ranked", selected);
            var unranked = CreateRankedButton(DownloadSearchRankedStatuses.Unranked, "Screen_Download_Unranked", selected);
            var clanRanked = CreateRankedButton(DownloadSearchRankedStatuses.ClanRanked, "Screen_Download_ClanRanked", selected);
            var group = new FlexContainer
            {
                Size = new ScalableVector2(ranked.Width + unranked.Width + clanRanked.Width + Config.SearchArea.ColumnGap * 2, Config.Button.Height),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.SearchArea.ColumnGap
            };
            AddFixed(group, ranked);
            AddFixed(group, unranked);
            AddFixed(group, clanRanked);

            group.RefreshLayout();
            return group;
        }

        private RoundedButton CreateRankedButton(DownloadSearchRankedStatuses status, string label, DownloadSearchRankedStatuses selected)
        {
            var active = (selected & status) != 0;
            var button = CreateButton(label, 1, false, () => ToggleRankedStatus(status));
            if (active)
            {
                button.Tint = SkinV2Color.Parse(status switch
                {
                    DownloadSearchRankedStatuses.Unranked => Config.FilterStyle.UnrankedControlColor,
                    DownloadSearchRankedStatuses.Ranked => Config.FilterStyle.RankedControlColor,
                    _ => Config.FilterStyle.ClanRankedControlColor
                });
            }

            return button;
        }

        private void ToggleRankedStatus(DownloadSearchRankedStatuses status)
        {
            var selected = State.MapsetRankedStatuses.Value;
            selected ^= status;
            if (status == DownloadSearchRankedStatuses.ClanRanked &&
                (selected & DownloadSearchRankedStatuses.ClanRanked) != 0)
                selected &= ~DownloadSearchRankedStatuses.Unranked;
            if (status == DownloadSearchRankedStatuses.Unranked &&
                (selected & DownloadSearchRankedStatuses.Unranked) != 0)
                selected &= ~DownloadSearchRankedStatuses.ClanRanked;

            State.MapsetRankedStatuses.Value = selected;
        }

        private void BuildPlaylistTopRow()
        {
            AddFixed(TopRow, CreateTabs());
            AddSearchBox(TopRow, State.PlaylistQuery, "Screen_Download_SearchPlaylists");
            AddFixed(TopRow, CreateRankedDropdown(Config.Button.RankedWidth), Config.Button.RankedWidth);
            AddFixed(TopRow, CreateKeymodeDropdown(), Config.Button.KeymodeWidth);
            AddFixed(TopRow, CreateToggle("Screen_Download_OwnedPlaylists", Config.Button.OwnedPlaylistsWidth, State.ShowOwnedPlaylists.Value, () => State.ShowOwnedPlaylists.Value = !State.ShowOwnedPlaylists.Value));
            AddFixed(TopRow, CreateDropdown(Config.Button.StaticSelectorWidth, State.MapCount, GetMapCountOptions()));
            AddFixed(TopRow, CreateSortControls(false));
        }

        private FlexContainer CreateSortControls(bool inExtraRow)
        {
            var group = new FlexContainer
            {
                Size = new ScalableVector2(Config.Button.SortWidth + Config.Button.SortOrderWidth + Config.SearchArea.ColumnGap, Config.Button.Height),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.SearchArea.ColumnGap
            };
            AddFixed(group, CreateDropdown(Config.Button.SortWidth, State.SortBy, GetSortOptions(), inExtraRow, showAllOptions: true), Config.Button.SortWidth);
            AddFixed(group, CreateDropdown(Config.Button.SortOrderWidth, State.SortDescending, GetSortOrderOptions(), inExtraRow), Config.Button.SortOrderWidth);
            
            group.RefreshLayout();
            return group;
        }

        private void AddSearchBox(FlexContainer parent, Bindable<string> query, string placeholderKey,
            Action searchHelp = null, float? preferredWidth = null)
        {
            var searchWidth = preferredWidth ?? Config.Field.SearchWidth;
            SearchBox = new V2FilterSearchTextbox(query, LocalizationManager.Get(placeholderKey), FieldFont,
                Config.Field.FontSize, SearchStyle, searchWidth, resultsAction: searchHelp,
                resultsActionIconSize: Config.Button.IconSize, resultsActionGap: Config.SearchArea.ColumnGap,
                resultsActionTooltip: searchHelp == null ? null : "View search filters")
            {
                Parent = parent
            };
            Textboxes.Add(SearchBox);
            SetResultCount(0);
            SearchItemOptions = new FlexItemOptions
            {
                Basis = searchWidth,
                Grow = State.ActiveTab.Value == DownloadSearchTab.Mapsets ? 0 : 1,
                Shrink = 1
            };
            parent.SetItemOptions(SearchBox, SearchItemOptions);
            TopRowItemBases.Add(searchWidth);
        }

        private FlexContainer CreateDifficultyRange()
        {
            var group = new FlexContainer
            {
                Size = new ScalableVector2(GetDifficultyRangeWidth(), Config.Field.Height),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.SearchArea.ColumnGap
            };
            var minimum = new V2FilterNumericTextbox(State.MinimumDifficulty, string.Empty, FieldFont, Config.Field.FontSize, SearchStyle,
                Config.Field.NumericWidth, "00.00", true,
                value => Math.Min(value, State.MaximumDifficulty.Value - SelectionScreen.MinimumDifficultyGap), valueColor: ColorHelper.DifficultyToColor)
            {
                Parent = group
            };
            Textboxes.Add(minimum);
            AddFixed(group, minimum, Config.Field.NumericWidth);

            var slider = new V2FilterRangeSlider(State.MinimumDifficulty, State.MaximumDifficulty,
                RangeStyle, SelectionScreen.MinimumDifficultyGap, fadeThumbOnHover: false)
            {
                Parent = group
            };
            AddFixed(group, slider, Config.Range.Width);

            var maximum = new V2FilterNumericTextbox(State.MaximumDifficulty, string.Empty, FieldFont, Config.Field.FontSize, SearchStyle,
                Config.Field.NumericWidth, "00.00", true,
                value => Math.Max(value, State.MinimumDifficulty.Value + SelectionScreen.MinimumDifficultyGap), valueColor: ColorHelper.DifficultyToColor)
            {
                Parent = group
            };
            Textboxes.Add(maximum);
            AddFixed(group, maximum, Config.Field.NumericWidth);
            group.RefreshLayout();
            return group;
        }

        private FlexContainer CreateTabs()
        {
            var tabs = new FlexContainer
            {
                Size = new ScalableVector2(GetTabsWidth(), Config.Button.Height),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = 0
            };
            var mapsets = CreateButton("Screen_Download_Mapsets", Config.Button.MapsetsTabWidth,
                State.ActiveTab.Value == DownloadSearchTab.Mapsets,
                () => State.ActiveTab.Value = DownloadSearchTab.Mapsets);
            mapsets.Parent = tabs;
            mapsets.CornerRadii = new RoundedRectCornerRadii(Config.Button.CornerRadius, 0, 0, Config.Button.CornerRadius);
            AddFixed(tabs, mapsets);

            var playlists = CreateButton("Screen_Selection_Playlists",
                Config.Button.PlaylistsTabWidth,
                State.ActiveTab.Value == DownloadSearchTab.Playlists,
                () => NotificationManager.Show(NotificationLevel.Info, LocalizationManager.Get("Screen_Download_PlaylistsWorkInProgress")));
            playlists.Parent = tabs;
            playlists.CornerRadii = new RoundedRectCornerRadii(0, Config.Button.CornerRadius, Config.Button.CornerRadius, 0);
            AddFixed(tabs, playlists);
            tabs.Width = mapsets.Width + playlists.Width;
            tabs.RefreshLayout();
            return tabs;
        }

        private V2Dropdown<int> CreateKeymodeDropdown() =>
            CreateDropdown(Config.Button.KeymodeWidth, State.Keymode, GetKeymodeOptions(),
                showAllOptions: true);

        private V2Dropdown<DownloadSearchRankedStatus> CreateRankedDropdown(float width) =>
            CreateDropdown(width, State.RankedStatus, GetRankedOptions());

        private RoundedButton CreateToggle(string localizationKey, float width, bool active,
            Action clicked) => CreateButton(localizationKey, width, active, clicked, GlobalIcons.Get(GlobalIcon.MoreOptions));

        private RoundedButton CreateExplicitToggle() =>
            CreateButton("Screen_Download_Explicit", Config.Button.ExplicitWidth, State.ShowExplicitMapsets.Value,
                () => State.ShowExplicitMapsets.Value = !State.ShowExplicitMapsets.Value);

        private V2Dropdown<T> CreateDropdown<T>(float width, Bindable<T> value,
            IReadOnlyList<KeyValuePair<T, string>> options, bool inExtraRow = false,
            TextureRegion? icon = null, bool showAllOptions = false)
        {
            var entries = options.Select(option => (DropdownEntry<T>)
                new DropdownOption<T>(option.Key, option.Value)).ToList();
            
            var dropdown = new V2Dropdown<T>(width, value, entries, ButtonFont, DropdownStyle, OverlayHost, icon);
            if (showAllOptions)
                dropdown.MaxVisibleItems = entries.Count;
            if (inExtraRow)
                ExtraDropdowns.Add(dropdown);
            
            return dropdown;
        }

        private RoundedButton CreateButton(string localizationKey, float width, bool active,
            Action clicked, TextureRegion? icon = null)
        {
            var button = new RoundedButton(clicked == null
                ? null
                : (EventHandler) ((sender, args) => clicked()))
            {
                Size = new ScalableVector2(width, Config.Button.Height),
                CornerRadius = Config.Button.CornerRadius,
                Tint = SkinV2Color.Parse(active
                    ? Config.FilterStyle.SelectedControlColor
                    : Config.FilterStyle.ControlColor),
                PerformHoverFade = true
            };

            if (icon.HasValue)
                button.SetIcon(icon.Value, new Vector2(Config.Button.IconSize, Config.Button.IconSize));
            if (!string.IsNullOrEmpty(localizationKey))
                button.SetLabel(ButtonFont, LocalizationManager.Get(localizationKey),
                    Config.Button.FontSize, SkinV2Color.Parse(Config.FilterStyle.TextColor));

            if (button.Label != null)
            {
                var contentWidth = button.Label.Width + Config.Button.HorizontalPadding * 2;
                if (button.Icon != null)
                    contentWidth += button.Icon.Width + 8;
                button.Width = Math.Max(button.Width, contentWidth);
            }

            return button;
        }

        private void UpdateResponsiveLayout(bool force = false)
        {
            if (!force && Math.Abs(Width - LastLayoutWidth) < 0.001f)
                return;

            LastLayoutWidth = Width;
            IsNarrow = Width < Config.Layout.ReflowBreakpoint;
            var padding = Config.SearchArea.Padding;
            var contentWidth = Math.Max(1, Width - padding * 2);
            var searchBasis = IsNarrow
                ? Config.Field.SearchMinimumWidth
                : State.ActiveTab.Value == DownloadSearchTab.Mapsets ? GetMapsetSearchWidth() : Config.Field.SearchWidth;
            
            if (SearchItemOptions != null)
                SearchItemOptions.Basis = searchBasis;
            
            if (TopRowItemBases.Count > 1)
                TopRowItemBases[1] = searchBasis;

            TopRowLineCount = CountWrappedLines(TopRowItemBases, contentWidth);
            ExtraRowLineCount = CountWrappedLines(ExtraRowItemBases, contentWidth);
            var compactHeight = GetCompactHeight();
            var expandedHeight = GetExpandedHeight();
            var topHeight = Math.Max(1, compactHeight - padding * 2);

            LayoutRoot.Size = new ScalableVector2(Width, Height);
            TopRow.Position = new ScalableVector2(padding, padding);
            TopRow.Size = new ScalableVector2(contentWidth, topHeight);
            TopRow.RefreshLayout();

            if (ExtraRow != null)
            {
                ExtraRow.Position = new ScalableVector2(padding,
                    padding + topHeight + Config.SearchArea.RowGap);
                ExtraRow.Size = new ScalableVector2(contentWidth,
                    Math.Max(1, expandedHeight - compactHeight - Config.SearchArea.RowGap));
                ExtraRow.RefreshLayout();
            }

            UpdatePanelHeight();
        }

        private void UpdatePanelHeight()
        {
            var targetHeight = GetExpandedHeight();
            if (Math.Abs(Height - targetHeight) > 0.001f)
            {
                Height = targetHeight;
                LayoutRoot.Height = targetHeight;
            }
        }

        private float GetCompactHeight()
        {
            var baseHeight = State.ActiveTab.Value == DownloadSearchTab.Playlists
                ? Config.SearchArea.PlaylistHeight
                : Config.SearchArea.CompactHeight;
            return baseHeight + Math.Max(0, TopRowLineCount - 1) *
                (Config.Button.Height + Config.SearchArea.RowGap);
        }

        private float GetExpandedHeight() =>
            (ExtraRow == null ? Config.SearchArea.PlaylistHeight : Config.SearchArea.ExpandedHeight) +
            Math.Max(0, TopRowLineCount - 1) *
            (Config.Button.Height + Config.SearchArea.RowGap) +
            Math.Max(0, ExtraRowLineCount - 1) *
            (Config.Button.Height + Config.SearchArea.RowGap);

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

        private float GetDifficultyRangeWidth() =>
            Config.Field.NumericWidth * 2 + Config.Range.Width +
            Config.SearchArea.ColumnGap * 2;

        private float GetMapsetSearchWidth()
        {
            var preferredWidth = GetDifficultyRangeWidth() + Config.Button.StaticSelectorWidth * 2 + Config.SearchArea.ColumnGap - GetTabsWidth();
            var availableWidth = Width - Config.SearchArea.Padding * 2 - GetTabsWidth() - GetDifficultyRangeWidth() - MapsetRightControlsWidth - Config.SearchArea.ColumnGap * 3;
            
            return Math.Max(1, Math.Min(preferredWidth, Math.Max(Config.Field.SearchMinimumWidth, availableWidth)));
        }

        private float GetTabsWidth() =>
            Config.Button.MapsetsTabWidth + Config.Button.PlaylistsTabWidth;

        private void OnTabChanged(object sender, BindableValueChangedEventArgs<DownloadSearchTab> args) =>
            LayoutDirty = true;

        private void OnOwnedChanged(object sender, BindableValueChangedEventArgs<bool> args) =>
            LayoutDirty = true;

        private void OnMapsetRankedChanged(object sender, BindableValueChangedEventArgs<DownloadSearchRankedStatuses> args) => 
            LayoutDirty = true;

        private void AddFixed(FlexContainer parent, Drawable child, float basis)
        {
            if (child.Parent == null)
                child.Parent = parent;
            parent.SetItemOptions(child, new FlexItemOptions
            {
                Basis = basis,
                Grow = 0,
                Shrink = 0
            });

            if (parent == TopRow)
                TopRowItemBases.Add(basis);
            else if (parent == ExtraRow)
                ExtraRowItemBases.Add(basis);
        }

        private void AddFixed(FlexContainer parent, Drawable child) =>
            AddFixed(parent, child, child.Width);

        private static IReadOnlyList<KeyValuePair<int, string>> GetKeymodeOptions()
        {
            var options = new List<KeyValuePair<int, string>>
            {
                new KeyValuePair<int, string>(0,
                    LocalizationManager.Get("Screen_Download_AllKeymodes"))
            };
            options.AddRange(ModeHelper.AllModes.Select(mode =>
                new KeyValuePair<int, string>((int) mode,
                    LocalizationManager.Get("Screen_Download_" +
                                            ModeHelper.ToLongHand(mode).Replace(" ", string.Empty)))));
            return options;
        }

        private static IReadOnlyList<KeyValuePair<DownloadSearchRankedStatus, string>>
            GetRankedOptions() => new[]
        {
            new KeyValuePair<DownloadSearchRankedStatus, string>(
                DownloadSearchRankedStatus.All,
                LocalizationManager.Get("Screen_Download_All")),
            new KeyValuePair<DownloadSearchRankedStatus, string>(
                DownloadSearchRankedStatus.Unranked,
                LocalizationManager.Get("Screen_Download_Unranked")),
            new KeyValuePair<DownloadSearchRankedStatus, string>(
                DownloadSearchRankedStatus.Ranked,
                LocalizationManager.Get("Screen_Download_Ranked")),
            new KeyValuePair<DownloadSearchRankedStatus, string>(
                DownloadSearchRankedStatus.ClanRanked,
                LocalizationManager.Get("Screen_Download_ClanRanked"))
        };

        private static IReadOnlyList<KeyValuePair<DownloadSearchLengthFilter, string>>
            GetLengthOptions() => new[]
        {
            new KeyValuePair<DownloadSearchLengthFilter, string>(DownloadSearchLengthFilter.Any,
                LocalizationManager.Get("Screen_Download_AnyLength")),
            new KeyValuePair<DownloadSearchLengthFilter, string>(DownloadSearchLengthFilter.UnderThirtySeconds,
                LocalizationManager.Get("Screen_Download_LengthUnder30Seconds")),
            new KeyValuePair<DownloadSearchLengthFilter, string>(DownloadSearchLengthFilter.ThirtyToNinetySeconds,
                LocalizationManager.Get("Screen_Download_Length30To90Seconds")),
            new KeyValuePair<DownloadSearchLengthFilter, string>(DownloadSearchLengthFilter.NinetyToThreeHundredSeconds,
                LocalizationManager.Get("Screen_Download_Length90To300Seconds")),
            new KeyValuePair<DownloadSearchLengthFilter, string>(DownloadSearchLengthFilter.OverThreeHundredSeconds,
                LocalizationManager.Get("Screen_Download_LengthOver300Seconds"))
        };

        private static IReadOnlyList<KeyValuePair<DownloadSearchComboFilter, string>>
            GetComboOptions() => new[]
        {
            new KeyValuePair<DownloadSearchComboFilter, string>(DownloadSearchComboFilter.Any,
                LocalizationManager.Get("Screen_Download_AnyCombo")),
            new KeyValuePair<DownloadSearchComboFilter, string>(DownloadSearchComboFilter.UnderFiveHundred,
                LocalizationManager.Get("Screen_Download_ComboUnder500")),
            new KeyValuePair<DownloadSearchComboFilter, string>(DownloadSearchComboFilter.FiveHundredToOneThousand,
                LocalizationManager.Get("Screen_Download_Combo500To1000")),
            new KeyValuePair<DownloadSearchComboFilter, string>(DownloadSearchComboFilter.OneThousandToTwoThousand,
                LocalizationManager.Get("Screen_Download_Combo1000To2000")),
            new KeyValuePair<DownloadSearchComboFilter, string>(DownloadSearchComboFilter.OverTwoThousand,
                LocalizationManager.Get("Screen_Download_ComboOver2000"))
        };

        private static IReadOnlyList<KeyValuePair<DownloadSearchMapCountFilter, string>>
            GetMapCountOptions() => new[]
        {
            new KeyValuePair<DownloadSearchMapCountFilter, string>(DownloadSearchMapCountFilter.Any,
                LocalizationManager.Get("Screen_Download_AnyMapCount")),
            new KeyValuePair<DownloadSearchMapCountFilter, string>(DownloadSearchMapCountFilter.One,
                LocalizationManager.Get("Screen_Download_OneMap")),
            new KeyValuePair<DownloadSearchMapCountFilter, string>(DownloadSearchMapCountFilter.TwoToFive,
                LocalizationManager.Get("Screen_Download_TwoToFiveMaps")),
            new KeyValuePair<DownloadSearchMapCountFilter, string>(DownloadSearchMapCountFilter.MoreThanFive,
                LocalizationManager.Get("Screen_Download_MoreThanFiveMaps"))
        };

        private static IReadOnlyList<KeyValuePair<DownloadSearchSortBy, string>>
            GetSortOptions() => new[]
        {
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.Newest,
                LocalizationManager.Get("Screen_Download_Newest")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.DateSubmitted,
                LocalizationManager.Get("Screen_Download_DateSubmitted")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.Length,
                LocalizationManager.Get("Screen_Download_Length")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.Difficulty,
                LocalizationManager.Get("Screen_Download_DIFFICULTY")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.MaxCombo,
                LocalizationManager.Get("Screen_Download_MaxCombo")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.Bpm,
                LocalizationManager.Get("Screen_Download_BPM")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.LongNotePercentage,
                LocalizationManager.Get("Screen_Download_LongNotePercentage")),
            new KeyValuePair<DownloadSearchSortBy, string>(DownloadSearchSortBy.PlayCount,
                LocalizationManager.Get("Screen_Download_PlayCount"))
        };

        private static IReadOnlyList<KeyValuePair<bool, string>> GetSortOrderOptions() => new[]
        {
            new KeyValuePair<bool, string>(false, LocalizationManager.Get("Screen_Download_Ascending")),
            new KeyValuePair<bool, string>(true, LocalizationManager.Get("Screen_Download_Descending"))
        };

        private static V2FilterFieldStyle CreateFieldStyle(SkinV2DownloadingConfig config) =>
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

        private static V2FilterRangeStyle CreateRangeStyle(SkinV2DownloadingConfig config) =>
            new V2FilterRangeStyle
            {
                Width = config.Range.Width,
                TrackHeight = config.Range.TrackHeight,
                ThumbWidth = config.Range.ThumbWidth,
                ThumbHeight = config.Range.ThumbHeight,
                TrackCornerRadius = config.Range.TrackCornerRadius,
                ThumbCornerRadius = config.Range.ThumbCornerRadius,
                TrackColor = SkinV2Color.Parse(config.FilterStyle.RangeTrackColor),
                SelectedTrackColor = SkinV2Color.Parse(config.FilterStyle.RangeSelectedColor),
                ThumbColor = SkinV2Color.Parse(config.FilterStyle.RangeThumbColor)
            };

        private static SkinV2DropdownConfig CreateDropdownStyle(SkinV2DownloadingConfig config,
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

        private void CloseExtraDropdowns()
        {
            foreach (var dropdown in ExtraDropdowns)
                dropdown.CloseImmediatelyFromRegistry();
        }
    }
}
