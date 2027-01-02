using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.V2.Selection.UI.Filter;
using Quaver.Shared.Screens.V2.Selection.UI;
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
    internal sealed partial class SelectionScreenView : ScreenView, ISkinV2EditorHost,
        ISkinV2EditorTargetSelectionHost, ISkinV2CustomElementsHost
    {
        private SelectionScreen SelectionScreen => (SelectionScreen)Screen;
        private SkinStoreV2Lease Skin { get; }
        private SkinV2Config RootConfig { get; set; }
        private SkinV2SelectionConfig Config => RootConfig.Screens.Selection;
        private Color BackgroundClearColor { get; set; }
        private Container ContentRoot { get; set; } = null!;
        private ScreenNavigation Navigation { get; set; } = null!;
        private NavigationBar Background { get; set; } = null!;
        private Container SafeArea { get; set; } = null!;
        private Container DropdownOverlay { get; set; } = null!;
        private SelectionRightClickOptions RightClickOptions { get; set; } = null!;
        private Panel LeftPanel { get; set; } = null!;
        private Container RightPanel { get; set; } = null!;
        private const string LeaderboardTabAnchorId = "selection-tab-leaderboard";
        private const string PersonalBestTabAnchorId = "selection-tab-personal-best";
        private const string ModifiersTabAnchorId = "selection-tab-modifiers";
        private const string ModifiersFooterTabAnchorId = "selection-tab-modifiers-footer";
        private const string MapViewTabAnchorId = "selection-tab-map-view";
        private const string MapsetListTabAnchorId = "selection-tab-mapset-list";
        private const string PlaylistListTabAnchorId = "selection-tab-playlist-list";

        private List<(SkinV2CustomImageConfig Config, Sprite Sprite)> CustomElements { get; set; } = new();
        private Dictionary<Sprite, (string AnchorId, RectangleF TargetRect, RectangleF SafeRect, Vector2 SpriteSize)> CustomPlacementState { get; } = new();

        public Container CustomElementsContainer => SafeArea;

        public IList<SkinV2CustomImageConfig> GetCustomElements(SkinV2Config config) => config.Screens.Selection.CustomElements;

        public IReadOnlyList<(string Id, string Label, Drawable Drawable)> GetCustomAnchorTargets()
        {
            var targets = new List<(string, string, Drawable)>();
            if (LeftPanel != null)
            {
                targets.Add(("Left Panel", "Left Panel", LeftPanel));
                if (LeftPanel.HeaderAnchor != null)
                    targets.Add(("selection-left-panel-header", "Left Panel Header", LeftPanel.HeaderAnchor));
                if (LeftPanel.ContentAnchor != null)
                    targets.Add(("selection-left-panel-content", "Left Panel Content", LeftPanel.ContentAnchor));
                if (LeftPanel.FooterAnchor != null)
                    targets.Add(("selection-left-panel-footer", "Left Panel Footer", LeftPanel.FooterAnchor));
                if (LeftPanel.LeaderboardAnchor != null)
                    targets.Add((LeaderboardTabAnchorId, "Leaderboard", LeftPanel.LeaderboardAnchor));
                if (LeftPanel.PersonalBestAnchor != null)
                    targets.Add((PersonalBestTabAnchorId, "Personal Best", LeftPanel.PersonalBestAnchor));
                if (LeftPanel.ModifiersAnchor != null)
                    targets.Add((ModifiersTabAnchorId, "Modifiers", LeftPanel.ModifiersAnchor));
                if (LeftPanel.ModifiersFooterAnchor != null)
                    targets.Add((ModifiersFooterTabAnchorId, "Modifiers Footer", LeftPanel.ModifiersFooterAnchor));
                if (LeftPanel.MapViewAnchor != null)
                    targets.Add((MapViewTabAnchorId, "Map View", LeftPanel.MapViewAnchor));
            }
            if (RightPanel != null)
                targets.Add(("Right Panel", "Right Panel", RightPanel));
            if (FilterPanel != null)
                targets.Add(("selection-filters", "Filters", FilterPanel));
            if (ListRegion != null)
                targets.Add(("selection-list-region", "Mapset / Playlist List", ListRegion));
            if (MapsetHost != null)
                targets.Add((MapsetListTabAnchorId, "Mapset List", MapsetHost));
            if (PlaylistList != null)
                targets.Add((PlaylistListTabAnchorId, "Playlist List", PlaylistList));
            if (Navigation?.TopBarAnchor != null)
                targets.Add(("nav-top-bar", "Top Bar", Navigation.TopBarAnchor));
            if (Navigation?.BottomBarAnchor != null)
                targets.Add(("nav-bottom-bar", "Bottom Bar", Navigation.BottomBarAnchor));
            if (Navigation?.MusicPlayerAnchor != null)
                targets.Add(("nav-jukebox", "Jukebox", Navigation.MusicPlayerAnchor));
            if (Navigation?.SelectionStatsEditorSurface != null)
                targets.Add(("footer-music-player-selection-stats", "Stat Panel", Navigation.SelectionStatsEditorSurface));
            return targets;
        }

        public void RevealCustomAnchorTarget(string anchorId)
        {
            switch (anchorId)
            {
                case "selection-left-panel-footer":
                    if (LeftPanel?.FooterAnchor != null &&
                        !SkinV2CustomElements.IsAnchorTargetVisible(LeftPanel.FooterAnchor))
                    {
                        SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Modifiers;
                    }
                    break;
                case LeaderboardTabAnchorId:
                    SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
                    break;
                case PersonalBestTabAnchorId:
                    SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
                    if (EditorLayoutActive)
                        LeftPanel?.SetSkinEditorState(true, BeforeEditor.Theater, "selection-personal-best");
                    break;
                case ModifiersTabAnchorId:
                case ModifiersFooterTabAnchorId:
                    SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Modifiers;
                    break;
                case MapViewTabAnchorId:
                    SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.MapPreview;
                    break;
                case MapsetListTabAnchorId:
                    if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists &&
                        SelectionScreen.OpenedPlaylist == null)
                    {
                        FilterPanel?.SelectGroup(false);
                        ShowPlaylist(null!, animate: false);
                    }
                    break;
                case PlaylistListTabAnchorId:
                    SelectionScreen.ClosePlaylist();
                    if (ConfigManager.SelectGroupMapsetsBy.Value != GroupMapsetsBy.Playlists)
                        FilterPanel?.SelectGroup(true);
                    ShowPlaylist(null!, animate: false);
                    break;
                default:
                    return;
            }

            RefreshCustomElementPlacements();
        }

        private Dictionary<string, Drawable> GetCustomAnchorTargetMap() =>
            GetCustomAnchorTargets().ToDictionary(item => item.Id, item => item.Drawable, StringComparer.Ordinal);

        public void RefreshCustomElementPlacements()
        {
            var anchorTargets = GetCustomAnchorTargetMap();
            SkinV2CustomElements.ApplyPlacements(SafeArea, CustomElements, anchorTargets);
            SkinV2CustomElements.RecordPlacementState(SafeArea, CustomElements, anchorTargets, CustomPlacementState);
        }

        private void RefreshCustomElementPlacementsIfNeeded()
        {
            if (CustomElements.Count == 0)
                return;

            var anchorTargets = GetCustomAnchorTargetMap();
            if (!SkinV2CustomElements.ShouldRefreshPlacements(SafeArea, CustomElements, anchorTargets, CustomPlacementState))
                return;

            SkinV2CustomElements.ApplyPlacements(SafeArea, CustomElements, anchorTargets);
            SkinV2CustomElements.RecordPlacementState(SafeArea, CustomElements, anchorTargets, CustomPlacementState);
        }
        private SelectionFilterPanel FilterPanel { get; set; } = null!;
        private Container ListRegion { get; set; } = null!;
        private RoundedTextureCache PlaylistCoverCache { get; set; } = null!;
        private Container MapsetHost { get; set; } = null!;
        private PlaylistList PlaylistList { get; set; } = null!;
        private PlaylistCard PlaylistHeader { get; set; } = null!;
        private MapsetList List { get; set; } = null!;
        private bool MapsetRefreshTransitionActive { get; set; }
        private bool MapsetRefreshReady { get; set; }
        private SpriteTextPlus EmptyState { get; set; } = null!;
        private float LastWidth { get; set; } = -1;
        private float LastHeight { get; set; } = -1;
        private bool Destroyed { get; set; }
        private bool EditorLayoutActive { get; set; }
        private Mapset CollapsedSelectionTarget { get; set; } = null!;
        private List<SkinEditorTarget> Targets { get; set; } = new();

        public Container PreviewRoot { get; }
        public Container EditorRoot { get; }
        public string EditorGroupLabel => LocalizationManager.Get("Screen_V2_SelectionScreen");
        public IReadOnlyList<SkinEditorTarget> EditorTargets => Targets;

        internal bool IsTextInputFocused => FilterPanel?.IsTextInputFocused == true || LeftPanel?.IsRateInputFocused == true;

        internal SelectionScreenView(SelectionScreen screen) : base(screen)
        {
            Skin = SkinManager.AcquireV2();
            RootConfig = Skin.Config;
            PreviewRoot = new SkinEditorPreviewRoot { Parent = Container, Pivot = Vector2.Zero };
            EditorRoot = new Container
            {
                Parent = Container,
                Visible = false,
                UpdateWhenInvisible = false
            };

            BuildContent();
            screen.LibraryChanged += OnLibraryChanged;
            MapManager.Selected.ValueChanged += OnSelectedMapChanged;
            ConfigManager.SelectGroupMapsetsBy.ValueChanged += OnGroupChanged;
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            Container.Update(gameTime);
            RefreshCustomElementPlacementsIfNeeded();
            PlaylistHeader.SetInputEnabled(!MapsetRefreshTransitionActive && SelectionScreen.OpenedPlaylist != null && MapsetHost.Visible &&
                List.CanInteractWithPointer && List.IsHovered() && PlaylistHeader.ScreenRectangle.Bottom > List.ScreenRectangle.Top && PlaylistHeader.ScreenRectangle.Top < List.ScreenRectangle.Bottom);

            if (MapsetRefreshTransitionActive && MapsetRefreshReady && MapsetHost.X >= MapsetHost.Width - 1)
            {
                MapsetRefreshTransitionActive = false;
                MapsetRefreshReady = false;
                PlaylistHeader.Visible = SelectionScreen.OpenedPlaylist != null;
                PlaylistHeader.UpdateWhenInvisible = PlaylistHeader.Visible;
                ApplyLibraryChanges();
                MapsetHost.X = MapsetHost.Width;
                MapsetHost.MoveToX(0, Easing.OutCubic, 300);
                List.InputEnabled = true;
            }

            if ((SelectionScreen.OpenedPlaylist != null || ConfigManager.SelectGroupMapsetsBy.Value != GroupMapsetsBy.Playlists) &&
                PlaylistList.Visible && PlaylistList.X >= MapsetHost.Width - 1)
                PlaylistList.Visible = false;
            else if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists &&
                     SelectionScreen.OpenedPlaylist == null && MapsetHost.Visible && MapsetHost.X >= MapsetHost.Width - 1)
            {
                MapsetHost.Visible = false;
                PlaylistHeader.Visible = false;
                PlaylistHeader.UpdateWhenInvisible = false;
                List.TopContentInset = 0;
                List.RecalculateContainerHeight();
                List.ScrollToTop();
            }
        }

        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(BackgroundClearColor);
            Container.Draw(gameTime);
        }

        public void EnsureNavigation()
        {
            Navigation = ScreenNavigation.EnsureAttached(PreviewRoot);
            ConfigureNavigation(Navigation);
            SetEditorTargets(Navigation);
            RefreshCustomElementPlacements();
        }

        private void BuildContent(bool preserveListState = false)
        {
            MapsetRefreshTransitionActive = false;
            MapsetRefreshReady = false;
            var listState = preserveListState ? List?.DetachViewState() : null;
            if (List != null)
                List.Scrolled -= OnListScrolled;
            if (PlaylistList != null)
                PlaylistList.Scrolled -= OnListScrolled;

            RightClickOptions?.Dispose();

            SelectionScreen.ReleaseSelectionBackground();
            ContentRoot?.Destroy();
            Skin.ClearGradients();
            PlaylistCoverCache?.Dispose();
            ContentRoot = new Container { Parent = PreviewRoot };
            BackgroundClearColor = SkinV2Color.Parse(Config.Background.SolidColor);
            
            Background = SelectionScreen.CreateSelectionBackground(Skin, Config);
            Background.Parent = ContentRoot;
            
            SafeArea = new Container { Parent = ContentRoot };
            DropdownOverlay = new Container { Parent = ContentRoot };
            RightClickOptions = new SelectionRightClickOptions(SelectionScreen, DropdownOverlay);
            LeftPanel = new Panel(Skin, SelectionScreen.ActiveLeftPanel, SelectionScreen.IsPlayTestingInPreview, Config.LeftPanel, Config.Leaderboard, Config.PersonalBest, Config.Modifiers, RootConfig.Shared.Dropdown, DropdownOverlay, RightClickOptions.ShowScore, SelectionScreen.ToggleMapPreview)
            {
                Parent = SafeArea
            };

            RightPanel = new Container { Parent = SafeArea };
            CustomElements = SkinV2CustomElements.Build(Skin, SafeArea, Config.CustomElements);

            ListRegion = new Container { Parent = RightPanel };
            PlaylistCoverCache = new RoundedTextureCache(80, 80, 6, true);

            PlaylistList = new PlaylistList(Skin, Config.List, Config.Playlist, PlaylistCoverCache, CanHandleListInput, CanHandleListPointerInput,
                SelectionScreen.OpenPlaylist, RightClickOptions.ShowPlaylist)
            {
                Parent = ListRegion
            };
            MapsetHost = new Container { Parent = ListRegion };
            List = new MapsetList(Skin, Config.List, Config.Mapset, Config.Difficulty, Config.SingleDifficulty, CanHandleMapsetListInput, CanHandleListPointerInput,
                SelectionScreen.SelectMapset, SelectionScreen.SelectMap, SelectionScreen.ExitToGameplay, RightClickOptions.ShowMap)
            {
                Parent = MapsetHost
            };
            List.TopContentInset = SelectionScreen.OpenedPlaylist != null ? PlaylistList.RowHeight + Config.List.Gap : 0;
            PlaylistHeader = new PlaylistCard(Skin, Config.Playlist, PlaylistCoverCache,
                playlist => SelectionScreen.ClosePlaylist(), RightClickOptions.ShowPlaylist)
            {
                Parent = List.ContentContainer,
                Size = new ScalableVector2(1, PlaylistList.RowHeight),
                Visible = false,
                UpdateWhenInvisible = false
            };

            EmptyState = new SpriteTextPlus(FontManager.GetWobbleFont(Config.Details.Font), SelectionLocalization.Get("No maps found!"), Config.Details.FontSize)
            {
                Parent = MapsetHost,
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(Config.Details.SecondaryTextColor)
            };

            FilterPanel = new SelectionFilterPanel(Skin, Config.Filter, RootConfig.Shared.Dropdown, DropdownOverlay, SelectionScreen.SearchQuery, SelectionScreen.PlaylistSearchQuery,
                SelectionScreen.MinimumDifficulty, SelectionScreen.MaximumDifficulty, SelectionScreen.MapOrigin, SelectionScreen.SelectRandomMap,
                () => !EditorLayoutActive && SelectionScreen.CanHandleInput && !SelectionScreen.IsPlayTestingInPreview.Value && !LeftPanel.IsRateInputFocused,
                () => SelectionScreen.OpenedPlaylist != null)
            {
                Parent = RightPanel
            };

            UpdateFilterMapCount();
            LastWidth = LastHeight = -1;
            UpdateResponsiveLayout();
            List.Initialize(List.Size, SelectionScreen.AvailableMapsets, MapManager.Selected.Value, SelectionScreen.UsesSingleDifficultyRows, listState);
            List.Scrolled += OnListScrolled;
            PlaylistList.SetPlaylists(SelectionScreen.AvailablePlaylists, !string.IsNullOrWhiteSpace(SelectionScreen.PlaylistSearchQuery.Value));
            PlaylistList.Scrolled += OnListScrolled;
            ShowPlaylist(SelectionScreen.OpenedPlaylist!, false);
            
            EmptyState.Visible = SelectionScreen.AvailableMapsets.Count == 0;
        }

        private bool CanHandleListInput() => 
            SelectionScreen.CanHandleInput && !LeftPanel.IsLeaderboardScrollHovered && !LeftPanel.IsMapPreviewSeekBarHovered;

        private bool CanHandleMapsetListInput() => CanHandleListInput() && 
            !MapsetRefreshTransitionActive && (ConfigManager.SelectGroupMapsetsBy.Value != GroupMapsetsBy.Playlists || SelectionScreen.OpenedPlaylist != null);

        private bool CanHandleListPointerInput() => 
            SelectionScreen.CanHandleInput && (FilterPanel == null || !FilterPanel.IsHovered());

        private void ConfigureNavigation(ScreenNavigation navigation)
        {
            navigation.ShowApplicationTopBar(QuaverScreenType.Select);
            navigation.ShowSelectionFooter(SelectionScreen.HandleBackAction,
                SelectionScreen.ExitToEditor,
                SelectionScreen.HandleFooterPlayAction,
                () =>
                {
                    if (!EditorLayoutActive)
                        Wobble.Graphics.UI.Dialogs.DialogManager.Show(new PlaylistV2Dialog());
                },
                SelectionScreen.ToggleMapPreview,
                ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && SelectionScreen.OpenedPlaylist == null,
                () => SelectionScreen.MoveDifficultyOrMapsetSelection(-1),
                () => SelectionScreen.MoveDifficultyOrMapsetSelection(1));
        }

        internal bool IsSelectedMapsetExpanded => List.IsSelectedMapsetExpanded;

        internal void SetNextSelectionExpanded(bool expand, Mapset mapset) =>
            CollapsedSelectionTarget = (expand ? null : mapset)!;

        internal bool TryExpandSelectedMapset()
        {
            if (!List.TryExpandSelectedMapset())
                return false;

            FilterPanel?.Collapse();
            return true;
        }

        internal void OpenMapset(Map map)
        {
            CollapsedSelectionTarget = null!;
            List.SetSelectedMap(map, false);
        }

        internal void MovePlaylistSelection(int direction)
        {
            PlaylistList.MoveSelection(direction);
            UpdateFilterMapCount();
        }

        internal void ShowPlaylist(Playlist playlist, bool animate = true)
        {
            MapsetRefreshTransitionActive = false;
            MapsetRefreshReady = false;
            FilterPanel.RefreshSortDropdown();
            if (Navigation != null)
                ConfigureNavigation(Navigation);
            var playlistTab = ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists;
            PlaylistHeader.Visible = playlistTab && (playlist != null || animate && PlaylistHeader.Visible);
            PlaylistHeader.UpdateWhenInvisible = PlaylistHeader.Visible;
            if (playlist != null)
            {
                if (animate)
                    List.ScrollToTop();
                PlaylistHeader.SetPlaylist(playlist);
                PlaylistHeader.SetSelected(true);
            }
            PlaylistHeader.SetInputEnabled(playlist != null);

            PlaylistList.SetActive(playlistTab && playlist == null);
            MapsetHost.Visible = !playlistTab || playlist != null;
            MapsetHost.UpdateWhenInvisible = MapsetHost.Visible;
            List.InputEnabled = MapsetHost.Visible;
            PlaylistList.ClearAnimations(AnimationProperty.X);
            MapsetHost.ClearAnimations(AnimationProperty.X);
            if (!animate)
            {
                PlaylistList.X = 0;
                MapsetHost.X = 0;
                return;
            }

            if (playlist != null || !playlistTab)
            {
                PlaylistList.Visible = true;
                PlaylistList.X = 0;
                MapsetHost.X = MapsetHost.Width;
                PlaylistList.MoveToX(MapsetHost.Width, Easing.OutCubic, 300);
                MapsetHost.MoveToX(0, Easing.OutCubic, 300);
            }
            else
            {
                MapsetHost.Visible = true;
                MapsetHost.X = 0;
                PlaylistList.X = MapsetHost.Width;
                MapsetHost.MoveToX(MapsetHost.Width, Easing.OutCubic, 300);
                PlaylistList.MoveToX(0, Easing.OutCubic, 300);
            }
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

            SafeArea.Position = new ScalableVector2(horizontalPadding, barHeight + verticalPadding);
            SafeArea.Size = new ScalableVector2(
                Math.Max(1, width - horizontalPadding * 2),
                Math.Max(1, height - barHeight * 2 - verticalPadding - Config.Layout.FooterGap));

            var gap = Math.Min(Config.Layout.ContentGap, SafeArea.Width / 4f);
            var availableWidth = Math.Max(1, SafeArea.Width - gap);
            var minLeft = SkinV2SelectionLayoutConfig.MinLeftPanelWidth;
            var minRight = Math.Max(SkinV2SelectionLayoutConfig.MinRightPanelWidth,
                FilterPanel.GetMinimumWidth() - horizontalPadding);
            var leftBasis = Math.Max(minLeft, Config.Layout.LeftPanelWidth);
            var rightBasis = Math.Max(minRight, Config.Layout.RightPanelWidth);
            var totalBasis = leftBasis + rightBasis;
            float leftWidth;
            float rightWidth;
            if (totalBasis > availableWidth && totalBasis > 0)
            {
                var overflow = totalBasis - availableWidth;
                leftWidth = Math.Max(1, leftBasis - overflow * (leftBasis / totalBasis));
                rightWidth = Math.Max(1, rightBasis - overflow * (rightBasis / totalBasis));
                if (availableWidth >= minLeft + minRight)
                {
                    if (leftWidth < minLeft)
                    {
                        leftWidth = minLeft;
                        rightWidth = availableWidth - leftWidth;
                    }
                    else if (rightWidth < minRight)
                    {
                        rightWidth = minRight;
                        leftWidth = availableWidth - rightWidth;
                    }
                }
            }
            else
            {
                leftWidth = leftBasis;
                rightWidth = rightBasis;
            }

            LeftPanel.Size = new ScalableVector2(leftWidth, SafeArea.Height);
            RightPanel.Size = new ScalableVector2(rightWidth, SafeArea.Height);
            LeftPanel.Alignment = Alignment.MidLeft;
            LeftPanel.Position = new ScalableVector2(0, 0);
            RightPanel.Alignment = Alignment.MidRight;
            RightPanel.Position = new ScalableVector2(0, 0);
            var layerItems = new List<(Drawable Drawable, SkinV2PlacementConfig Placement)>
            {
                (LeftPanel, new SkinV2PlacementConfig(Alignment.MidLeft)),
                (RightPanel, new SkinV2PlacementConfig(Alignment.MidRight))
            };
            foreach (var (customConfig, customSprite) in CustomElements)
                layerItems.Add((customSprite, customConfig.Placement));
            SkinV2PlacementConfig.ApplyLayerOrder(SafeArea, layerItems.ToArray());

            FilterPanel.Resize(RightPanel.Width + horizontalPadding);
            ListRegion.Position = new ScalableVector2(0, Config.Filter.Height + Config.Layout.FilterListGap);
            ListRegion.Size = new ScalableVector2(RightPanel.Width, Math.Max(1, RightPanel.Height - ListRegion.Y));
            RefreshCustomElementPlacements();
            MapsetHost.Size = new ScalableVector2(ListRegion.Width + horizontalPadding, ListRegion.Height);
            PlaylistList.Resize(MapsetHost.Size);
            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && SelectionScreen.OpenedPlaylist == null && !MapsetHost.Visible)
                PlaylistList.X = 0;
            
            List.Size = new ScalableVector2(MapsetHost.Width, ListRegion.Height);
            PlaylistHeader.Width = V2Scrollbar.GetContentWidth(List);
            PlaylistHeader.X = 0;
            PlaylistHeader.RefreshLayout();

            EmptyState.Text = SelectionLocalization.Get("No maps found!");
            EmptyState.TruncateWithEllipsis((int)Math.Max(1, RightPanel.Width));

            UpdateEditorLayout();
        }

        private void OnLibraryChanged(bool animate)
        {
            if (MapsetRefreshTransitionActive)
            {
                MapsetRefreshReady = true;
                return;
            }

            if (animate && (SelectionScreen.OpenedPlaylist != null || ConfigManager.SelectGroupMapsetsBy.Value != GroupMapsetsBy.Playlists))
            {
                BeginMapsetRefreshTransition();
                MapsetRefreshReady = true;
                return;
            }

            ApplyLibraryChanges();
        }

        private void ApplyLibraryChanges()
        {
            CollapsedSelectionTarget = null!;
            RightClickOptions.Dismiss();
            List.TopContentInset = SelectionScreen.OpenedPlaylist != null || PlaylistHeader.Visible
                ? PlaylistHeader.Height + Config.List.Gap : 0;
            List.SetMapsets(SelectionScreen.AvailableMapsets, MapManager.Selected.Value, SelectionScreen.UsesSingleDifficultyRows);
            var hasPlaylistSearch = !string.IsNullOrWhiteSpace(SelectionScreen.PlaylistSearchQuery.Value);
            if (!PlaylistList.AvailableItems.SequenceEqual(SelectionScreen.AvailablePlaylists))
                PlaylistList.SetPlaylists(SelectionScreen.AvailablePlaylists, hasPlaylistSearch);
            else
            {
                PlaylistList.UpdateEmptyState(hasPlaylistSearch);
                PlaylistList.RefreshContent();
            }
            PreviewEmptyStates();
            UpdateFilterMapCount();
            if (SelectionScreen.OpenedPlaylist != null && PlaylistHeader.Visible)
                PlaylistHeader.SetPlaylist(SelectionScreen.OpenedPlaylist);
        }

        private void OnGroupChanged(object? sender, BindableValueChangedEventArgs<GroupMapsetsBy> args)
        {
            RightClickOptions.Dismiss();
            if (args.Value != GroupMapsetsBy.Playlists && PlaylistHeader.Visible)
            {
                if (Navigation != null)
                    ConfigureNavigation(Navigation);
                if (!MapsetRefreshTransitionActive)
                    BeginMapsetRefreshTransition();
                return;
            }

            ShowPlaylist(null!, true);
        }

        private void BeginMapsetRefreshTransition()
        {
            MapsetRefreshTransitionActive = true;
            MapsetRefreshReady = false;
            List.InputEnabled = false;
            MapsetHost.Visible = true;
            MapsetHost.UpdateWhenInvisible = true;
            MapsetHost.ClearAnimations(AnimationProperty.X);
            MapsetHost.MoveToX(MapsetHost.Width, Easing.OutCubic, 300);
        }

        private void UpdateFilterMapCount() => FilterPanel.SetMapCount(
            ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && PlaylistManager.Selected.Value == null
                ? 0
                : SelectionScreen.AvailableMapsets.Sum(set => set.Maps?.Count ?? 0));

        private void OnSelectedMapChanged(object? sender, BindableValueChangedEventArgs<Map> args)
        {
            var changedByDifficultyFilter = SelectionScreen.IsRefreshingDifficultyFilter;
            Container.AddScheduledUpdate(() =>
            {
                if (Destroyed)
                    return;

                var selected = MapManager.Selected.Value;
                var expand = CollapsedSelectionTarget == null || selected == null ||
                             !CollapsedSelectionTarget.Maps.Contains(selected);
                CollapsedSelectionTarget = null!;

                if (!changedByDifficultyFilter)
                    FilterPanel.Collapse();

                List.SetSelectedMap(selected!, true, expand);
            });
        }

        private void OnListScrolled() => FilterPanel.Collapse();

        private void UpdateEditorLayout()
        {
            EditorRoot.Size = Container.Size;
            PreviewRoot.Position = new ScalableVector2(0, 0);
            PreviewRoot.Scale = Vector2.One;
        }

        public override void Destroy()
        {
            Destroyed = true;
            SelectionScreen.ReleaseSelectionBackground();
            RightClickOptions?.Dispose();
            
            SelectionScreen.LibraryChanged -= OnLibraryChanged;
            MapManager.Selected.ValueChanged -= OnSelectedMapChanged;
            ConfigManager.SelectGroupMapsetsBy.ValueChanged -= OnGroupChanged;
            
            if (List != null)
                List.Scrolled -= OnListScrolled;
            if (PlaylistList != null)
                PlaylistList.Scrolled -= OnListScrolled;

            Container.Destroy();
            PlaylistCoverCache?.Dispose();
            Skin.Dispose();
        }
    }
}
