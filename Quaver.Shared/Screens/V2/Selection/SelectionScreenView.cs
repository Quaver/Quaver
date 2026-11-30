using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Screens.V2.Selection.UI.Panel;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Navigation;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Selection
{
    /// <summary>
    ///     Builds and sets the Song Select interface and its skin editor preview
    /// </summary>
    internal sealed class SelectionScreenView : ScreenView, ISkinV2EditorHost
    {
        private SelectionScreen SelectionScreen => (SelectionScreen)Screen;
        private SkinStoreV2Lease Skin { get; }
        private SkinV2Config RootConfig { get; set; }
        private SkinV2SelectionConfig Config => RootConfig.Screens.Selection;
        private Color BackgroundClearColor { get; set; }
        private Container ContentRoot { get; set; }
        private NavigationBar Background { get; set; }
        private FlexContainer Columns { get; set; }
        private Container DropdownOverlay { get; set; }
        private Panel LeftPanel { get; set; }
        private Container RightPanel { get; set; }
        private Container FilterContainer { get; set; }
        private NineSliceSprite FilterBackground { get; set; }
        private RoundedButton FilterExpandButton { get; set; }
        private V2Dropdown<OrderMapsetsBy> SortDropdown { get; set; }
        private Container ListRegion { get; set; }
        private MapsetList List { get; set; }
        private SpriteTextPlus EmptyState { get; set; }
        private float LastWidth { get; set; } = -1;
        private float LastHeight { get; set; } = -1;
        private bool Destroyed { get; set; }
        private bool FilterExpanded { get; set; }
        private bool EditorLayoutActive { get; set; }
        private float EditorLeftWidth { get; set; }
        private float EditorRightWidth { get; set; }
        private float EditorBottomHeight { get; set; }
        private List<SkinEditorTarget> Targets { get; set; } = new();

        public Container PreviewRoot { get; }
        public Container EditorRoot { get; }
        public string EditorGroupLabel => LocalizationManager.Get("Screen_V2_SelectionScreen");
        public IReadOnlyList<SkinEditorTarget> EditorTargets => Targets;

        internal SelectionScreenView(SelectionScreen screen) : base(screen)
        {
            Skin = SkinManager.AcquireV2();
            RootConfig = Skin.Config;
            PreviewRoot = new Container { Parent = Container, Pivot = Vector2.Zero };
            EditorRoot = new Container
            {
                Parent = Container,
                Visible = false,
                UpdateWhenInvisible = false
            };

            BuildContent();
            screen.LibraryChanged += OnLibraryChanged;
            MapManager.Selected.ValueChanged += OnSelectedMapChanged;
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            Container.Update(gameTime);
        }

        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(BackgroundClearColor);
            Container.Draw(gameTime);
        }

        public void EnsureNavigation()
        {
            var navigation = ScreenNavigation.EnsureAttached(PreviewRoot);
            ConfigureNavigation(navigation);
            SetEditorTargets(navigation);
        }

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            RootConfig = config;
            BuildContent();
            var navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
            ConfigureNavigation(navigation);
            SetEditorTargets(navigation);
        }

        public void SetSkinEditorLayout(bool active, float leftPanelWidth = 0, float rightPanelWidth = 0, float assetPanelHeight = 0)
        {
            EditorLayoutActive = active;
            EditorLeftWidth = leftPanelWidth;
            EditorRightWidth = rightPanelWidth;
            EditorBottomHeight = assetPanelHeight;
            EditorRoot.Visible = active;
            UpdateEditorLayout();
        }

        private void BuildContent()
        {
            ContentRoot?.Destroy();
            ContentRoot = new Container { Parent = PreviewRoot };
            BackgroundClearColor = SkinV2Color.Parse(Config.Background.SolidColor);
            
            Background = new NavigationBar(WindowManager.Width, WindowManager.Height)
            {
                Parent = ContentRoot,
                Background = SkinV2Background.Create(Skin, Config.Background)
            };
            
            Columns = new FlexContainer
            {
                Parent = ContentRoot,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Stretch,
                JustifyContent = FlexJustifyContent.SpaceBetween
            };
            DropdownOverlay = new Container { Parent = ContentRoot };
            LeftPanel = new Panel(SelectionScreen.ActiveLeftPanel, Config.LeftPanel,
                Config.Leaderboard, Config.Modifiers, DropdownOverlay)
            {
                Parent = Columns
            };
            Columns.SetItemOptions(LeftPanel, new FlexItemOptions { Basis = Config.Layout.LeftPanelWidth, Shrink = 1 });

            RightPanel = new Container { Parent = Columns };
            Columns.SetItemOptions(RightPanel, new FlexItemOptions { Basis = Config.Layout.RightPanelWidth, Shrink = 1 });

            ListRegion = new Container { Parent = RightPanel };
            
            List = new MapsetList(Config.List, Config.Mapset, Config.Difficulty, () => SelectionScreen.CanHandleInput && (FilterContainer == null || !FilterContainer.IsHovered()), SelectionScreen.SelectMapset, SelectionScreen.SelectMap)
            {
                Parent = ListRegion
            };

            EmptyState = new SpriteTextPlus(FontManager.GetWobbleFont(Config.Details.Font), SelectionLocalization.Get("No maps found!"), Config.Details.FontSize)
            {
                Parent = ListRegion,
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(Config.Details.SecondaryTextColor)
            };

            CreateFilterContainer();
            LastWidth = LastHeight = -1;
            UpdateResponsiveLayout();
            List.Initialize(List.Size, SelectionScreen.AvailableMapsets, MapManager.Selected.Value, SelectionScreen.UsesSingleDifficultyRows);
            EmptyState.Visible = SelectionScreen.AvailableMapsets.Count == 0;
        }

        private void ConfigureNavigation(ScreenNavigation navigation)
        {
            navigation.ShowApplicationTopBar(QuaverScreenType.Select);
            navigation.ShowSelectionFooter(SelectionScreen.HandleBackAction,
                SelectionScreen.ExitToGameplay);
        }

        private void SetEditorTargets(ScreenNavigation navigation)
        {
            Targets = new List<SkinEditorTarget>
            {
                new("selection-background", LocalizationManager.Get("SkinEditor_Component_Background"), "Screens.Selection.Background", Background),
                new("selection-left-panel", LocalizationManager.Get("Screen_V2_SelectionScreen"), "Screens.Selection.LeftPanel", LeftPanel),
                new("selection-filters", LocalizationManager.Get("Screen_Editor_Filter"), "Screens.Selection.Filter", FilterContainer),
                new("selection-list", LocalizationManager.Get("Screen_Download_Mapsets"), "Screens.Selection.List", List),
                new("selection-mapset", LocalizationManager.Get("Screen_Download_Mapsets"), "Screens.Selection.Mapset", List),
                new("selection-difficulty", LocalizationManager.Get("Screen_Selection_Difficulty"), "Screens.Selection.Difficulty", List)
            };
            Targets.AddRange(navigation.GetSkinEditorTargets());
        }

        internal bool TryMoveDifficultySelection(int direction) => List.TryMoveDifficultySelection(direction);

        private void CreateFilterContainer()
        {
            FilterContainer = new Container
            {
                Parent = RightPanel,
                Size = new ScalableVector2(Config.Layout.RightPanelWidth, Config.Filter.Height)
            };

            var margin = (int) Math.Ceiling(Config.Filter.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            FilterBackground = new NineSliceSprite
            {
                Parent = FilterContainer,
                Size = FilterContainer.Size,
                Image = RoundedRectTextureCache.Get(textureSize, textureSize, new RoundedRectCornerRadii(Config.Filter.CornerRadius, 0, 0, Config.Filter.CornerRadius)),
                Margins = new SliceMargins(margin),
                Tint = SkinV2Color.Parse(Config.Filter.BackgroundColor),
                UsePreviousSpriteBatchOptions = true
            };

            FilterExpandButton = new RoundedButton((sender, args) => ToggleFilterExpansion())
            {
                Parent = FilterContainer,
                Alignment = Alignment.TopRight,
                X = -Config.Filter.ExpandButtonRightInset,
                Y = (Config.Filter.Height - Config.Filter.ExpandButtonSize) / 2f,
                Size = new ScalableVector2(Config.Filter.ExpandButtonSize, Config.Filter.ExpandButtonSize),
                CornerRadius = Config.Filter.CornerRadius,
                Tint = SkinV2Color.Parse(Config.Filter.ExpandButtonColor),
                UsePreviousSpriteBatchOptions = true
            };

            SetFilterExpansionIcon();
            CreateSortDropdown();
            FilterContainer.SizeChanged += (sender, size) => FilterBackground.Size = size;
        }

        private void ToggleFilterExpansion()
        {
            FilterExpanded = !FilterExpanded;
            SetFilterExpansionIcon();
            SortDropdown.Visible = FilterExpanded;
            SortDropdown.UpdateWhenInvisible = FilterExpanded;
            if (!FilterExpanded)
                SortDropdown.CloseImmediately();

            FilterContainer.ClearAnimations(AnimationProperty.Height);
            FilterContainer.ChangeHeightTo((int) Math.Round(FilterExpanded ? Config.Filter.ExpandedHeight : Config.Filter.Height), Easing.OutCubic, Config.Filter.ExpansionMilliseconds);
        }

        private void SetFilterExpansionIcon()
        {
            var icon = FilterExpanded ? GlobalIcon.LessOptions : GlobalIcon.MoreOptions;
            FilterExpandButton.SetIcon(GlobalIcons.Get(icon), new Vector2(Config.Filter.ExpandIconSize));
            FilterExpandButton.Icon.Tint = SkinV2Color.Parse(Config.Filter.ExpandIconColor);
        }

        private void CreateSortDropdown()
        {
            SortDropdown = new V2Dropdown<OrderMapsetsBy>(Config.Filter.SortDropdownWidth,
                ConfigManager.SelectOrderMapsetsBy, CreateSortEntries(),
                FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), CreateSortDropdownStyle(),
                DropdownOverlay, GlobalIcons.Get(GlobalIcon.ReverseSortAscending))
            {
                Parent = FilterContainer,
                Alignment = Alignment.TopRight,
                X = -Config.Filter.ExpandButtonRightInset,
                Y = Config.Filter.ExpandedHeight - Config.Filter.ExpandButtonRightInset - Config.Filter.ExpandButtonSize,
                Size = new ScalableVector2(Config.Filter.SortDropdownWidth, Config.Filter.ExpandButtonSize),
                Visible = FilterExpanded,
                UpdateWhenInvisible = false
            };
        }

        private static IReadOnlyList<DropdownEntry<OrderMapsetsBy>> CreateSortEntries() =>
            new List<DropdownEntry<OrderMapsetsBy>>
            {
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Artist, SelectionLocalization.Get("Artist")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Title, SelectionLocalization.Get("Title")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Creator, SelectionLocalization.Get("Creator")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.DateAdded, SelectionLocalization.Get("Date Added")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Status, SelectionLocalization.Get("Ranked Status")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.BPM, SelectionLocalization.Get("BPM")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.TimesPlayed, SelectionLocalization.Get("Times Played")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.RecentlyPlayed, SelectionLocalization.Get("Recently Played")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Game, SelectionLocalization.Get("Game")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Length, SelectionLocalization.Get("Length")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Source, SelectionLocalization.Get("Source")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.Difficulty, SelectionLocalization.Get("Difficulty")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.OnlineGrade, SelectionLocalization.Get("Online Grade")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.LongNotePercentage, SelectionLocalization.Get("Long Note %")),
                new DropdownOption<OrderMapsetsBy>(OrderMapsetsBy.NotesPerSecond, SelectionLocalization.Get("Notes Per Sec."))
            };

        private SkinV2DropdownConfig CreateSortDropdownStyle()
        {
            var shared = RootConfig.Shared.Dropdown;
            return new SkinV2DropdownConfig
            {
                Height = Config.Filter.ExpandButtonSize,
                ItemHeight = Config.Filter.ExpandButtonSize,
                HorizontalPadding = Config.Filter.ExpandButtonRightInset,
                MenuGap = shared.MenuGap,
                ItemSpacing = shared.ItemSpacing,
                CornerRadius = Config.Filter.CornerRadius,
                IconSize = Config.Filter.ExpandIconSize,
                ChevronWidth = shared.ChevronWidth,
                ChevronHeight = shared.ChevronHeight,
                DividerInset = shared.DividerInset,
                DividerThickness = shared.DividerThickness,
                DefaultMaxVisibleItems = shared.DefaultMaxVisibleItems,
                ScrollbarWidth = shared.ScrollbarWidth,
                AnimationDurationMilliseconds = shared.AnimationDurationMilliseconds,
                Font = SkinV2FontWeightsConfig.Bold,
                FontSize = SkinV2FontSizesConfig.TextLg,
                TriggerColor = Config.Filter.ExpandButtonColor,
                ItemColor = shared.ItemColor,
                HoverColor = shared.HoverColor,
                SelectedItemColor = shared.SelectedItemColor,
                TextColor = shared.TextColor,
                SelectedTextColor = shared.SelectedTextColor,
                IconColor = shared.IconColor,
                DividerColor = shared.DividerColor,
                ScrollbarColor = shared.ScrollbarColor,
                ScrollbarTrackColor = shared.ScrollbarTrackColor
            };
        }

        private void UpdateResponsiveLayout()
        {
            var width = WindowManager.Width;
            var height = WindowManager.Height;
            if (LastWidth.Equals(width) && LastHeight.Equals(height))
                return;

            LastWidth = width;
            LastHeight = height;
            Container.Size = new ScalableVector2(width, height);
            PreviewRoot.Size = ContentRoot.Size = Background.Size = DropdownOverlay.Size = Container.Size;

            var navigation = RootConfig.Shared.Navigation;
            var barHeight = navigation.GetBarHeight();
            var horizontalPadding = Math.Min(Config.Layout.HorizontalPadding, width / 4f);
            var verticalPadding = Config.Layout.VerticalPadding;

            Columns.Position = new ScalableVector2(horizontalPadding, barHeight + verticalPadding);
            Columns.Size = new ScalableVector2(
                Math.Max(1, width - horizontalPadding * 2),
                Math.Max(1, height - barHeight * 2 - verticalPadding - Config.Layout.FooterGap));
            Columns.ColumnGap = Math.Min(Config.Layout.ContentGap, Columns.Width / 4f);
            Columns.RefreshLayout();

            FilterContainer.Size = new ScalableVector2(RightPanel.Width + horizontalPadding, FilterExpanded ? Config.Filter.ExpandedHeight : Config.Filter.Height);
            ListRegion.Position = new ScalableVector2(0, Config.Filter.Height + Config.Layout.FilterListGap);
            ListRegion.Size = new ScalableVector2(RightPanel.Width, Math.Max(1, RightPanel.Height - ListRegion.Y));
            List.Size = new ScalableVector2(ListRegion.Width + horizontalPadding, ListRegion.Height);

            EmptyState.Text = SelectionLocalization.Get("No maps found!");
            EmptyState.TruncateWithEllipsis((int)Math.Max(1, RightPanel.Width));

            UpdateEditorLayout();
        }

        private void OnLibraryChanged()
        {
            List.SetMapsets(SelectionScreen.AvailableMapsets, MapManager.Selected.Value, SelectionScreen.UsesSingleDifficultyRows);
            EmptyState.Visible = SelectionScreen.AvailableMapsets.Count == 0;
        }

        private void OnSelectedMapChanged(object sender, BindableValueChangedEventArgs<Map> args)
        {
            Container.AddScheduledUpdate(() =>
            {
                if (Destroyed)
                    return;
                List.SetSelectedMap(MapManager.Selected.Value, true);
            });
        }

        private void UpdateEditorLayout()
        {
            EditorRoot.Size = Container.Size;
            if (!EditorLayoutActive)
            {
                PreviewRoot.Position = new ScalableVector2(0, 0);
                PreviewRoot.Scale = Vector2.One;
                return;
            }
            const float margin = 16;
            var width = WindowManager.Width;
            var height = WindowManager.Height;
            var availableWidth = Math.Max(1, width - EditorLeftWidth - EditorRightWidth - margin * 2);
            var availableHeight = Math.Max(1, height - EditorBottomHeight - margin * 2);
            var scale = Math.Min(availableWidth / width, availableHeight / height);

            PreviewRoot.Scale = new Vector2(scale);
            PreviewRoot.Position = new ScalableVector2(
                EditorLeftWidth + margin + (availableWidth - width * scale) / 2f,
                margin + (availableHeight - height * scale) / 2f);
        }

        public override void Destroy()
        {
            Destroyed = true;
            SelectionScreen.LibraryChanged -= OnLibraryChanged;
            MapManager.Selected.ValueChanged -= OnSelectedMapChanged;

            Container.Destroy();
            Skin.Dispose();
        }
    }
}
