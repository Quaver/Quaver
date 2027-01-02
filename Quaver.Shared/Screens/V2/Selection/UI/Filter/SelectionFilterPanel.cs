using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Screens.V2.UI.Filters;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Filter
{
    /// <summary>
    ///     Owns the Song Select filter controls and their displays.
    ///     Filter values are bound to ConfigManager so SelectionScreen can apply them through MapsetHelper
    /// </summary>
    internal sealed partial class SelectionFilterPanel : Container
    {
        private const float ExpandedContentRevealStart = 0.2f;
        private const float MinimumSearchWidth = 100f;
        private const float HideResultsTextWidth = 220f;

        private SkinV2SelectionFilterConfig Config { get; }
        private Bindable<string> SearchQuery { get; }
        private Bindable<string> PlaylistSearchQuery { get; }
        private Func<bool> CanAutoFocusSearch { get; }
        private Func<bool> IsPlaylistOpen { get; }
        private SkinV2FillSprite Background { get; }
        private RoundedButton RandomButton { get; }
        private V2FilterSearchTextbox SearchBox { get; }
        private FlexContainer GroupToggle { get; }
        private RoundedButton MapsetsButton { get; }
        private RoundedButton PlaylistsButton { get; }
        private V2Dropdown<GameMode> KeymodeDropdown { get; }
        private RoundedButton ExpandButton { get; }
        private FlexContainer DifficultyRange { get; }
        private V2FilterNumericTextbox MinimumDifficultyInput { get; set; } = null!;
        private V2FilterRangeSlider DifficultySlider { get; set; } = null!;
        private V2FilterNumericTextbox MaximumDifficultyInput { get; set; } = null!;
        private V2Dropdown<SelectionMapOriginFilter> GameDropdown { get; }
        private V2Dropdown<OrderMapsetsBy> SortDropdown { get; }
        private V2Dropdown<OrderPlaylistsBy> PlaylistSortDropdown { get; }

        private float ExpandedHeight => SortDropdown.Y + SortDropdown.Height + Config.ExpandButtonRightInset;

        private bool Expanded { get; set; }
        private bool FocusSearchWhenAvailable { get; set; } = true;
        private bool PlaylistsSelected => ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists;
        private bool IsSearchingPlaylists => PlaylistsSelected && !IsPlaylistOpen();
        internal bool IsTextInputFocused => SearchBox.Focused || MinimumDifficultyInput.Focused || MaximumDifficultyInput.Focused;
        
        internal SelectionFilterPanel(SkinStoreV2Lease skin, SkinV2SelectionFilterConfig config, SkinV2DropdownConfig sharedDropdownConfig, Container overlayHost, Bindable<string> searchQuery, Bindable<string> playlistSearchQuery,
            BindableFloat minimumDifficulty, BindableFloat maximumDifficulty, Bindable<SelectionMapOriginFilter> mapOrigin, Action selectRandomMap, Func<bool> canAutoFocusSearch, Func<bool> isPlaylistOpen)
        {
            Config = config;
            SearchQuery = searchQuery;
            PlaylistSearchQuery = playlistSearchQuery;
            CanAutoFocusSearch = canAutoFocusSearch;
            IsPlaylistOpen = isPlaylistOpen;
            Size = new ScalableVector2(1, Config.Height);

            var margin = (int) Math.Ceiling(Config.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            var defaultBackground = RoundedRectTextureCache.Get(textureSize, textureSize, new RoundedRectCornerRadii(Config.CornerRadius, 0, 0, Config.CornerRadius));
            Background = new SkinV2FillSprite
            {
                Parent = this,
                UsePreviousSpriteBatchOptions = true
            };
            SkinV2FillRenderer.Bind(Background, this, SkinV2FillRenderer.Resolve(skin, Config.Background), defaultBackground, margin);

            RandomButton = new RoundedButton((sender, args) => selectRandomMap())
            {
                Parent = this,
                X = Config.ExpandButtonRightInset,
                Y = Config.ExpandButtonRightInset,
                Size = new ScalableVector2(Config.ExpandButtonSize, Config.ExpandButtonSize),
                CornerRadius = Config.CornerRadius,
                Tint = SkinV2Color.Parse(Config.ExpandButtonColor),
                UsePreviousSpriteBatchOptions = true
            };
            RandomButton.SetIcon(GlobalIcons.Get(GlobalIcon.Random), new Vector2(Config.ExpandButtonSize));
            RandomButton.Icon.Tint = SkinV2Color.Parse(Config.ExpandIconColor);

            SearchBox = new V2FilterSearchTextbox(GetActiveSearchQuery(), GetSearchPlaceholder(), FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), Config.SearchFontSize,
                CreateSearchStyle(), Config.SearchWidth, resultsAction: SelectionSearchHelpDialog.Show, resultsActionIconSize: Config.SearchHelpIconSize, resultsActionGap: Config.RowGap,
                resultsActionTooltip: "View search filters")
            {
                Parent = this,
                X = RandomButton.X + RandomButton.Width + Config.RowGap,
                Y = Config.ExpandButtonRightInset
            };

            GroupToggle = new FlexContainer
            {
                Parent = this,
                Position = new ScalableVector2(SearchBox.X + SearchBox.Width + Config.RowGap, Config.ExpandButtonRightInset),
                Size = new ScalableVector2(Config.GroupToggleWidth, Config.ExpandButtonSize),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Stretch,
                JustifyContent = FlexJustifyContent.FlexStart,
                ColumnGap = 0
            };

            var groupButtonWidth = Config.GroupToggleWidth / 2f;
            MapsetsButton = CreateGroupButton(GroupToggle, LocalizationManager.Get("Screen_Download_Mapsets"), false, new RoundedRectCornerRadii(Config.CornerRadius, 0, 0, Config.CornerRadius));
            GroupToggle.SetItemOptions(MapsetsButton, new FlexItemOptions { Basis = groupButtonWidth, Grow = 1, Shrink = 1 });

            PlaylistsButton = CreateGroupButton(GroupToggle, LocalizationManager.Get("Screen_Selection_Playlists"), true, new RoundedRectCornerRadii(0, Config.CornerRadius, Config.CornerRadius, 0));
            GroupToggle.SetItemOptions(PlaylistsButton, new FlexItemOptions { Basis = groupButtonWidth, Grow = 1, Shrink = 1 });

            UpdateGroupButtonTints();
            GroupToggle.RefreshLayout();

            KeymodeDropdown = new V2Dropdown<GameMode>(Config.KeymodeDropdownWidth, ConfigManager.SelectFilterGameModeBy, CreateKeymodeEntries(),
                FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), CreateDropdownStyle(sharedDropdownConfig), overlayHost)
            {
                Parent = this,
                Position = new ScalableVector2(GroupToggle.X + GroupToggle.Width + Config.RowGap, Config.ExpandButtonRightInset),
                Size = new ScalableVector2(Config.KeymodeDropdownWidth, Config.ExpandButtonSize)
            };

            ExpandButton = new RoundedButton((sender, args) => ToggleExpansion())
            {
                Parent = this,
                Alignment = Alignment.TopRight,
                X = -Config.ExpandButtonRightInset,
                Y = Config.ExpandButtonRightInset,
                Size = new ScalableVector2(Config.ExpandButtonSize, Config.ExpandButtonSize),
                CornerRadius = Config.CornerRadius,
                Tint = SkinV2Color.Parse(Config.ExpandButtonColor),
                UsePreviousSpriteBatchOptions = true
            };

            SortDropdown = new V2Dropdown<OrderMapsetsBy>(Config.SortDropdownWidth, ConfigManager.SelectOrderMapsetsBy, CreateSortEntries(),
                FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), CreateDropdownStyle(sharedDropdownConfig), overlayHost, GlobalIcons.Get(GlobalIcon.ReverseSortAscending))
            {
                Parent = this,
                Alignment = Alignment.TopRight,
                X = -Config.ExpandButtonRightInset,
                Y = ExpandButton.Y + ExpandButton.Height + Config.RowGap,
                Size = new ScalableVector2(Config.SortDropdownWidth, Config.ExpandButtonSize),
                MaxVisibleItems = 0,
                Visible = false,
                UpdateWhenInvisible = false
            };
            SortDropdown.SetExternalAlpha(0);

            PlaylistSortDropdown = new V2Dropdown<OrderPlaylistsBy>(Config.SortDropdownWidth, ConfigManager.SelectOrderPlaylistsBy, CreatePlaylistSortEntries(),
                FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), CreateDropdownStyle(sharedDropdownConfig), overlayHost, GlobalIcons.Get(GlobalIcon.ReverseSortAscending))
            {
                Parent = this,
                Alignment = Alignment.TopRight,
                X = SortDropdown.X,
                Y = SortDropdown.Y,
                Size = SortDropdown.Size,
                MaxVisibleItems = 0,
                Visible = false,
                UpdateWhenInvisible = false
            };
            PlaylistSortDropdown.SetExternalAlpha(0);

            DifficultyRange = CreateDifficultyRange(minimumDifficulty, maximumDifficulty);
            DifficultyRange.Parent = this;
            DifficultyRange.Position = new ScalableVector2(Config.ExpandButtonRightInset, SortDropdown.Y);
            DifficultyRange.Visible = false;
            DifficultyRange.UpdateWhenInvisible = false;
            SetDifficultyRangeAlpha(0);

            GameDropdown = new V2Dropdown<SelectionMapOriginFilter>(Config.GameDropdownWidth, mapOrigin, CreateGameEntries(),
                FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), CreateDropdownStyle(sharedDropdownConfig), overlayHost)
            {
                Parent = this,
                Position = new ScalableVector2(DifficultyRange.X + DifficultyRange.Width + Config.RowGap, SortDropdown.Y),
                Size = new ScalableVector2(Config.GameDropdownWidth, Config.ExpandButtonSize),
                Visible = false,
                UpdateWhenInvisible = false
            };
            GameDropdown.SetExternalAlpha(0);

            SetExpansionIcon();
            UpdateSearchOwnedControls(SearchQuery.Value);

            SearchQuery.ValueChanged += OnSearchQueryChanged;
            ConfigManager.SelectGroupMapsetsBy.ValueChanged += OnGroupChanged;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            UpdateSearchFocus();
            UpdateExpandedContentVisibility();
        }

        internal float GetMinimumWidth() =>
            Config.ExpandButtonRightInset * 2 +
            Config.ExpandButtonSize * 2 +
            Config.RowGap * 4 +
            MinimumSearchWidth +
            Config.GroupToggleWidth +
            Config.KeymodeDropdownWidth;

        internal void Resize(float width)
        {
            Width = Math.Max(1, width);

            var rightEdge = Width - Config.ExpandButtonRightInset - ExpandButton.Width - Config.RowGap;
            var searchX = RandomButton.X + RandomButton.Width + Config.RowGap;
            var rightControlsWidth = GroupToggle.Width + Config.RowGap + KeymodeDropdown.Width;
            var availableSearchWidth = rightEdge - searchX - rightControlsWidth - Config.RowGap;
            var searchWidth = Math.Clamp(availableSearchWidth, MinimumSearchWidth, Config.SearchWidth);

            SearchBox.SetWidth(searchWidth);
            SearchBox.SetResultsTextVisible(searchWidth >= HideResultsTextWidth);
            GroupToggle.X = SearchBox.X + SearchBox.Width + Config.RowGap;
            KeymodeDropdown.X = GroupToggle.X + GroupToggle.Width + Config.RowGap;
        }

        internal void SetMapCount(int count) => SearchBox.SetResultsText($"{count:N0} {LocalizationManager.Get("Screen_Main_Menu_Maps")}");

        /// <summary>
        ///     Keeps search ready for typing while allowing the difficulty inputs and dialogs to own text input
        /// </summary>
        private void UpdateSearchFocus()
        {
            var focusSearch = CanAutoFocusSearch() && !MinimumDifficultyInput.Focused && !MaximumDifficultyInput.Focused;

            SearchBox.AlwaysFocused = focusSearch;
            if (!focusSearch)
            {
                SearchBox.Focused = false;
                FocusSearchWhenAvailable = true;
                return;
            }

            if (!FocusSearchWhenAvailable)
                return;

            SearchBox.FocusAtEnd();
            FocusSearchWhenAvailable = false;
        }

        private void ToggleExpansion()
        {
            Expanded = !Expanded;
            SetExpansionIcon();

            if (Expanded)
            {
                SortDropdown.Visible = !PlaylistsSelected || IsPlaylistOpen();
                SortDropdown.UpdateWhenInvisible = SortDropdown.Visible;
                SortDropdown.SetExternalAlpha(0);
                PlaylistSortDropdown.Visible = PlaylistsSelected && !IsPlaylistOpen();
                PlaylistSortDropdown.UpdateWhenInvisible = PlaylistSortDropdown.Visible;
                PlaylistSortDropdown.SetExternalAlpha(0);

                DifficultyRange.Visible = true;
                DifficultyRange.UpdateWhenInvisible = true;
                SetDifficultyRangeAlpha(0);

                GameDropdown.Visible = true;
                GameDropdown.UpdateWhenInvisible = true;
                GameDropdown.SetExternalAlpha(0);
            }
            else
            {
                SortDropdown.CloseImmediately();
                PlaylistSortDropdown.CloseImmediately();
                GameDropdown.CloseImmediately();
            }

            ClearAnimations(AnimationProperty.Height);
            ChangeHeightTo((int) Math.Round(Expanded ? ExpandedHeight : Config.Height), Easing.OutCubic, Config.ExpansionMilliseconds);
        }

        internal void Collapse()
        {
            if (Expanded)
                ToggleExpansion();
        }

        internal void Expand()
        {
            if (!Expanded)
                ToggleExpansion();
        }

        private void SetExpansionIcon()
        {
            var icon = Expanded ? GlobalIcon.LessOptions : GlobalIcon.MoreOptions;
            ExpandButton.SetIcon(GlobalIcons.Get(icon), new Vector2(Config.ExpandIconSize));
            ExpandButton.Icon.Tint = SkinV2Color.Parse(Config.ExpandIconColor);
        }

        private RoundedButton CreateGroupButton(Container parent, string label, bool playlists, RoundedRectCornerRadii cornerRadii)
        {
            var button = new RoundedButton((sender, args) => SelectGroup(playlists))
            {
                Parent = parent,
                Size = new ScalableVector2(Config.GroupToggleWidth / 2f, Config.ExpandButtonSize),
                CornerRadii = cornerRadii,
                PerformHoverFade = true,
                UsePreviousSpriteBatchOptions = true
            };
            button.SetLabel(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), label, Config.SearchFontSize, SkinV2Color.Parse(Config.SearchTextColor));
            return button;
        }

        internal void SelectGroup(bool playlists)
        {
            if (PlaylistsSelected == playlists)
                return;

            ConfigManager.SelectGroupMapsetsBy.Value = playlists ? GroupMapsetsBy.Playlists : GroupMapsetsBy.None;
        }

        private void UpdateGroupButtonTints()
        {
            MapsetsButton.Tint = SkinV2Color.Parse(PlaylistsSelected ? Config.ExpandButtonColor : Config.SelectedControlColor);
            PlaylistsButton.Tint = SkinV2Color.Parse(PlaylistsSelected ? Config.SelectedControlColor : Config.ExpandButtonColor);
        }

        /// <summary>
        ///     Display the second filter row only after the panel growing animation started
        /// </summary>
        private void UpdateExpandedContentVisibility()
        {
            if (!SortDropdown.Visible && !PlaylistSortDropdown.Visible)
                return;

            var range = ExpandedHeight - Config.Height;
            var progress = range <= 0 ? (Expanded ? 1f : 0f) : MathHelper.Clamp((Height - Config.Height) / range, 0, 1);
            var alpha = MathHelper.Clamp((progress - ExpandedContentRevealStart) / (1 - ExpandedContentRevealStart), 0, 1);

            SortDropdown.SetExternalAlpha(alpha);
            PlaylistSortDropdown.SetExternalAlpha(alpha);
            SetDifficultyRangeAlpha(alpha);
            GameDropdown.SetExternalAlpha(alpha);

            if (Expanded || alpha > 0.001f)
                return;

            SortDropdown.Visible = false;
            SortDropdown.UpdateWhenInvisible = false;
            PlaylistSortDropdown.Visible = false;
            PlaylistSortDropdown.UpdateWhenInvisible = false;

            DifficultyRange.Visible = false;
            DifficultyRange.UpdateWhenInvisible = false;
            
            GameDropdown.Visible = false;
            GameDropdown.UpdateWhenInvisible = false;
        }

        private static IReadOnlyList<DropdownEntry<OrderMapsetsBy>> CreateSortEntries() =>
            new List<DropdownEntry<OrderMapsetsBy>>
            {
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Artist,
                    SelectionLocalization.Get("Artist")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Title,
                    SelectionLocalization.Get("Title")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Creator,
                    SelectionLocalization.Get("Creator")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.DateAdded,
                    SelectionLocalization.Get("Date Added")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Status,
                    SelectionLocalization.Get("Ranked Status")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.BPM,
                    SelectionLocalization.Get("BPM")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.TimesPlayed,
                    SelectionLocalization.Get("Times Played")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.RecentlyPlayed,
                    SelectionLocalization.Get("Recently Played")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Game,
                    SelectionLocalization.Get("Game")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Length,
                    SelectionLocalization.Get("Length")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Source,
                    SelectionLocalization.Get("Source")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Difficulty,
                    SelectionLocalization.Get("Difficulty")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.OnlineGrade,
                    SelectionLocalization.Get("Online Grade")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.LongNotePercentage,
                    SelectionLocalization.Get("Long Note %")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.NotesPerSecond,
                    SelectionLocalization.Get("Notes Per Sec."))
            };

        private static IReadOnlyList<DropdownEntry<OrderPlaylistsBy>> CreatePlaylistSortEntries() =>
            new List<DropdownEntry<OrderPlaylistsBy>>
            {
                new DropdownOption<OrderPlaylistsBy>(OrderPlaylistsBy.Title, SelectionLocalization.Get("Title")),
                new DropdownOption<OrderPlaylistsBy>(OrderPlaylistsBy.Creator, SelectionLocalization.Get("Creator")),
                new DropdownOption<OrderPlaylistsBy>(OrderPlaylistsBy.DateAdded, SelectionLocalization.Get("Date Added")),
                new DropdownOption<OrderPlaylistsBy>(OrderPlaylistsBy.Game, SelectionLocalization.Get("Game")),
                new DropdownOption<OrderPlaylistsBy>(OrderPlaylistsBy.Length, SelectionLocalization.Get("Length")),
                new DropdownOption<OrderPlaylistsBy>(OrderPlaylistsBy.Difficulty, SelectionLocalization.Get("Difficulty"))
            };

        private static IReadOnlyList<DropdownEntry<GameMode>> CreateKeymodeEntries()
        {
            var entries = new List<DropdownEntry<GameMode>>
            {
                new DropdownOption<GameMode>((GameMode) 0, LocalizationManager.Get("Screen_Download_AllKeymodes"))
            };
            entries.AddRange(Quaver.API.Helpers.ModeHelper.AllModes.Select(mode =>
                new DropdownOption<GameMode>(mode, LocalizationManager.Get("Screen_Download_" + Quaver.API.Helpers.ModeHelper.ToLongHand(mode) .Replace(" ", string.Empty)))));

            return entries;
        }

        private static IReadOnlyList<DropdownEntry<SelectionMapOriginFilter>>
            CreateGameEntries() => new DropdownEntry<SelectionMapOriginFilter>[]
        {
            new DropdownOption<SelectionMapOriginFilter>(SelectionMapOriginFilter.All, "All Games"),
            new DropdownOption<SelectionMapOriginFilter>(SelectionMapOriginFilter.Quaver, "Quaver"),
            new DropdownOption<SelectionMapOriginFilter>(SelectionMapOriginFilter.Osu, "osu!"),
            new DropdownOption<SelectionMapOriginFilter>(SelectionMapOriginFilter.Etterna, "Etterna")
        };

        private FlexContainer CreateDifficultyRange(BindableFloat minimum, BindableFloat maximum)
        {
            var group = new FlexContainer
            {
                Size = new ScalableVector2(Config.DifficultyRangeWidth, Config.ExpandButtonSize),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                JustifyContent = FlexJustifyContent.FlexStart,
                ColumnGap = Config.RowGap
            };

            var fieldStyle = CreateSearchStyle();
            var font = FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold);

            MinimumDifficultyInput = new V2FilterNumericTextbox(minimum, string.Empty, font, Config.SearchFontSize, fieldStyle, Config.DifficultyInputWidth,
                "00.00", true, value => Math.Min(value, maximum.Value - SelectionScreen.MinimumDifficultyGap), valueColor: ColorHelper.DifficultyToColor)
            {
                Parent = group
            };
            group.SetItemOptions(MinimumDifficultyInput, new FlexItemOptions { Basis = Config.DifficultyInputWidth, Shrink = 0 });

            var sliderWidth = Math.Max(1, Config.DifficultyRangeWidth - Config.DifficultyInputWidth * 2 - Config.RowGap * 2);
            DifficultySlider = new V2FilterRangeSlider(minimum, maximum, CreateRangeStyle(sliderWidth), SelectionScreen.MinimumDifficultyGap)
            {
                Parent = group
            };
            group.SetItemOptions(DifficultySlider, new FlexItemOptions { Basis = sliderWidth, Shrink = 0 });

            MaximumDifficultyInput = new V2FilterNumericTextbox(maximum, string.Empty, font, Config.SearchFontSize, fieldStyle, Config.DifficultyInputWidth,
                "00.00", true, value => Math.Max(value, minimum.Value + SelectionScreen.MinimumDifficultyGap), valueColor: ColorHelper.DifficultyToColor)
            {
                Parent = group
            };
            group.SetItemOptions(MaximumDifficultyInput, new FlexItemOptions { Basis = Config.DifficultyInputWidth, Shrink = 0 });
            group.RefreshLayout();

            return group;
        }

        private void SetDifficultyRangeAlpha(float alpha)
        {
            MinimumDifficultyInput.SetExternalAlpha(alpha);
            DifficultySlider.SetExternalAlpha(alpha);
            MaximumDifficultyInput.SetExternalAlpha(alpha);
        }

        /// <summary>
        ///     Locks controls when search query already uses it's filter
        /// </summary>
        private void UpdateSearchOwnedControls(string query)
        {
            var filters = MapsetHelper.GetSearchFilterOptions(query);
            var difficultyEnabled = !filters.Contains(SearchFilterOption.Difficulty);
            MinimumDifficultyInput.SetInteractionEnabled(difficultyEnabled);
            DifficultySlider.SetInteractionEnabled(difficultyEnabled);
            MaximumDifficultyInput.SetInteractionEnabled(difficultyEnabled);
            KeymodeDropdown.SetInteractionEnabled(!filters.Contains(SearchFilterOption.Keys));
            GameDropdown.SetInteractionEnabled(!filters.Contains(SearchFilterOption.Game));
        }

        private void OnSearchQueryChanged(object? sender, BindableValueChangedEventArgs<string> args) => UpdateSearchOwnedControls(args.Value);

        private void OnGroupChanged(object? sender, BindableValueChangedEventArgs<GroupMapsetsBy> args)
        {
            UpdateGroupButtonTints();
            RefreshSortDropdown();
        }

        internal void RefreshSortDropdown()
        {
            SortDropdown.CloseImmediately();
            PlaylistSortDropdown.CloseImmediately();
            SortDropdown.Visible = Expanded && (!PlaylistsSelected || IsPlaylistOpen());
            SortDropdown.UpdateWhenInvisible = SortDropdown.Visible;
            PlaylistSortDropdown.Visible = Expanded && PlaylistsSelected && !IsPlaylistOpen();
            PlaylistSortDropdown.UpdateWhenInvisible = PlaylistSortDropdown.Visible;
            RefreshSearchBox();
        }

        private Bindable<string> GetActiveSearchQuery() => IsSearchingPlaylists ? PlaylistSearchQuery : SearchQuery;

        private string GetSearchPlaceholder() => LocalizationManager.Get(
            IsSearchingPlaylists ? "Screen_Download_SearchPlaylists" : "Screen_Download_SearchMaps");

        internal void RefreshSearchBox() => SearchBox.SetQuery(GetActiveSearchQuery(), GetSearchPlaceholder());

        private V2FilterRangeStyle CreateRangeStyle(float width) => new()
        {
            Width = width,
            TrackHeight = Config.RangeTrackHeight,
            ThumbWidth = Config.RangeThumbWidth,
            ThumbHeight = Config.RangeThumbHeight,
            TrackCornerRadius = Config.CornerRadius,
            ThumbCornerRadius = Config.CornerRadius,
            TrackColor = SkinV2Color.Parse(Config.RangeTrackColor),
            SelectedTrackColor = SkinV2Color.Parse(Config.RangeSelectedColor),
            ThumbColor = SkinV2Color.Parse(Config.RangeThumbColor)
        };

        private SkinV2DropdownConfig CreateDropdownStyle(SkinV2DropdownConfig sharedConfig) => new()
        {
            Height = Config.ExpandButtonSize,
            ItemHeight = Config.ExpandButtonSize,
            HorizontalPadding = Config.ExpandButtonRightInset,
            MenuGap = sharedConfig.MenuGap,
            ItemSpacing = sharedConfig.ItemSpacing,
            CornerRadius = Config.CornerRadius,
            IconSize = Config.ExpandIconSize,
            ChevronWidth = sharedConfig.ChevronWidth,
            ChevronHeight = sharedConfig.ChevronHeight,
            DividerInset = sharedConfig.DividerInset,
            DividerThickness = sharedConfig.DividerThickness,
            DefaultMaxVisibleItems = sharedConfig.DefaultMaxVisibleItems,
            ScrollbarWidth = sharedConfig.ScrollbarWidth,
            AnimationDurationMilliseconds = sharedConfig.AnimationDurationMilliseconds,
            Font = SkinV2FontWeightsConfig.Bold,
            FontSize = SkinV2FontSizesConfig.TextLg,
            TriggerColor = Config.ExpandButtonColor,
            ItemColor = sharedConfig.ItemColor,
            HoverColor = sharedConfig.HoverColor,
            SelectedItemColor = sharedConfig.SelectedItemColor,
            TextColor = sharedConfig.TextColor,
            SelectedTextColor = sharedConfig.SelectedTextColor,
            IconColor = sharedConfig.IconColor,
            DividerColor = sharedConfig.DividerColor,
            ScrollbarColor = sharedConfig.ScrollbarColor,
            ScrollbarTrackColor = sharedConfig.ScrollbarTrackColor
        };

        private V2FilterFieldStyle CreateSearchStyle() => new()
        {
            Height = Config.ExpandButtonSize,
            SearchIconSize = Config.SearchIconSize,
            SearchIconInset = Config.ExpandButtonRightInset,
            CornerRadius = Config.CornerRadius,
            BackgroundColor = SkinV2Color.Parse(Config.ExpandButtonColor),
            TextColor = SkinV2Color.Parse(Config.SearchTextColor),
            PlaceholderColor = SkinV2Color.Parse(Config.SearchPlaceholderColor),
            CursorColor = SkinV2Color.Parse(Config.SearchTextColor)
        };

        public override void Destroy()
        {
            SearchQuery.ValueChanged -= OnSearchQueryChanged;
            ConfigManager.SelectGroupMapsetsBy.ValueChanged -= OnGroupChanged;

            base.Destroy();
        }
    }
}
