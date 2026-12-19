using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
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
    internal sealed class SelectionScreenView : ScreenView, ISkinV2EditorHost, ISkinV2EditorTargetSelectionHost
    {
        private SelectionScreen SelectionScreen => (SelectionScreen)Screen;
        private SkinStoreV2Lease Skin { get; }
        private SkinV2Config RootConfig { get; set; }
        private SkinV2SelectionConfig Config => RootConfig.Screens.Selection;
        private Color BackgroundClearColor { get; set; }
        private Container ContentRoot { get; set; }
        private ScreenNavigation Navigation { get; set; }
        private NavigationBar Background { get; set; }
        private FlexContainer Columns { get; set; }
        private Container DropdownOverlay { get; set; }
        private SelectionRightClickOptions RightClickOptions { get; set; }
        private Panel LeftPanel { get; set; }
        private Container RightPanel { get; set; }
        private SelectionFilterPanel FilterPanel { get; set; }
        private Container ListRegion { get; set; }
        private RoundedTextureCache PlaylistCoverCache { get; set; }
        private Container MapsetHost { get; set; }
        private PlaylistList PlaylistList { get; set; }
        private PlaylistCard PlaylistHeader { get; set; }
        private MapsetList List { get; set; }
        private bool MapsetRefreshTransitionActive { get; set; }
        private bool MapsetRefreshReady { get; set; }
        private SpriteTextPlus EmptyState { get; set; }
        private float LastWidth { get; set; } = -1;
        private float LastHeight { get; set; } = -1;
        private bool Destroyed { get; set; }
        private bool EditorLayoutActive { get; set; }
        private bool TheaterModeBeforeEditor { get; set; }
        private string SelectedEditorTargetId { get; set; }
        private float EditorLeftWidth { get; set; }
        private float EditorRightWidth { get; set; }
        private float EditorBottomHeight { get; set; }
        private Mapset CollapsedSelectionTarget { get; set; }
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
            ConfigManager.SelectGroupMapsetsBy.ValueChanged += OnGroupChanged;
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            Container.Update(gameTime);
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
        }

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            RootConfig = config;
            Navigation = null;
            BuildContent(preserveListState: true);
            if (EditorLayoutActive)
                ApplyLeftPanelSkinEditorState();
            Navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
            ConfigureNavigation(Navigation);
            SetEditorTargets(Navigation);
        }

        public void SetSkinEditorLayout(bool active, float leftPanelWidth = 0, float rightPanelWidth = 0, float assetPanelHeight = 0)
        {
            if (active && !EditorLayoutActive)
            {
                TheaterModeBeforeEditor = LeftPanel.IsTheaterModeEnabled;
                LeftPanel.SetSkinEditorState(true, TheaterModeBeforeEditor);
            }
            else if (!active && EditorLayoutActive)
            {
                SelectedEditorTargetId = null;
                LeftPanel.SetSkinEditorState(false, TheaterModeBeforeEditor && SelectionScreen.ActiveLeftPanel.Value == SelectContainerPanel.Leaderboard);
                TheaterModeBeforeEditor = false;
            }

            EditorLayoutActive = active;
            EditorLeftWidth = leftPanelWidth;
            EditorRightWidth = rightPanelWidth;
            EditorBottomHeight = assetPanelHeight;
            EditorRoot.Visible = active;
            UpdateEditorLayout();
        }

        public void OnSkinEditorTargetSelected(string? targetId)
        {
            SelectedEditorTargetId = targetId;
            if (!EditorLayoutActive)
                return;

            ApplyLeftPanelSkinEditorState();
        }

        private void ApplyLeftPanelSkinEditorState()
        {
            var theaterEnabled = SelectedEditorTargetId == "selection-leaderboard" ||
                                 TheaterModeBeforeEditor && SelectionScreen.ActiveLeftPanel.Value == SelectContainerPanel.Leaderboard;
            LeftPanel.SetSkinEditorState(true, theaterEnabled, SelectedEditorTargetId == "selection-personal-best");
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
            PlaylistCoverCache?.Dispose();
            ContentRoot = new Container { Parent = PreviewRoot };
            BackgroundClearColor = SkinV2Color.Parse(Config.Background.SolidColor);
            
            Background = SelectionScreen.CreateSelectionBackground(Skin, Config);
            Background.Parent = ContentRoot;
            
            Columns = new FlexContainer
            {
                Parent = ContentRoot,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Stretch,
                JustifyContent = FlexJustifyContent.SpaceBetween
            };
            DropdownOverlay = new Container { Parent = ContentRoot };
            RightClickOptions = new SelectionRightClickOptions(SelectionScreen, DropdownOverlay);
            LeftPanel = new Panel(SelectionScreen.ActiveLeftPanel, SelectionScreen.IsPlayTestingInPreview, Config.LeftPanel, Config.Leaderboard, Config.PersonalBest, Config.Modifiers, DropdownOverlay, RightClickOptions.ShowScore, SelectionScreen.ToggleMapPreview)
            {
                Parent = Columns
            };
            Columns.SetItemOptions(LeftPanel, new FlexItemOptions { Basis = Config.Layout.LeftPanelWidth, Shrink = 1 });

            RightPanel = new Container { Parent = Columns };
            Columns.SetItemOptions(RightPanel, new FlexItemOptions { Basis = Config.Layout.RightPanelWidth, Shrink = 1 });

            ListRegion = new Container { Parent = RightPanel };
            PlaylistCoverCache = new RoundedTextureCache(80, 80, 6, true);

            PlaylistList = new PlaylistList(Config.List, Config.Playlist, PlaylistCoverCache, CanHandleListInput, CanHandleListPointerInput,
                SelectionScreen.OpenPlaylist, RightClickOptions.ShowPlaylist)
            {
                Parent = ListRegion
            };
            MapsetHost = new Container { Parent = ListRegion };
            List = new MapsetList(Config.List, Config.Mapset, Config.Difficulty, Config.SingleDifficulty, CanHandleMapsetListInput, CanHandleListPointerInput,
                SelectionScreen.SelectMapset, SelectionScreen.SelectMap, SelectionScreen.ExitToGameplay, RightClickOptions.ShowMap)
            {
                Parent = MapsetHost
            };
            List.TopContentInset = SelectionScreen.OpenedPlaylist != null ? PlaylistList.RowHeight + Config.List.Gap : 0;
            PlaylistHeader = new PlaylistCard(Config.Playlist, PlaylistCoverCache, playlist => SelectionScreen.ClosePlaylist(), RightClickOptions.ShowPlaylist)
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

            FilterPanel = new SelectionFilterPanel(Config.Filter, RootConfig.Shared.Dropdown, DropdownOverlay, SelectionScreen.SearchQuery, SelectionScreen.PlaylistSearchQuery,
                SelectionScreen.MinimumDifficulty, SelectionScreen.MaximumDifficulty, SelectionScreen.MapOrigin, SelectionScreen.SelectRandomMap,
                () => SelectionScreen.CanHandleInput && !SelectionScreen.IsPlayTestingInPreview.Value && !LeftPanel.IsRateInputFocused,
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
            ShowPlaylist(SelectionScreen.OpenedPlaylist, false);
            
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
                () => Wobble.Graphics.UI.Dialogs.DialogManager.Show(new PlaylistV2Dialog()), 
                SelectionScreen.ToggleMapPreview,
                ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && SelectionScreen.OpenedPlaylist == null,
                () => SelectionScreen.MoveDifficultyOrMapsetSelection(-1),
                () => SelectionScreen.MoveDifficultyOrMapsetSelection(1));
        }

        private void SetEditorTargets(ScreenNavigation navigation)
        {
            Targets = new List<SkinEditorTarget>
            {
                new("selection-background", LocalizationManager.Get("SkinEditor_Component_Background"), "Screens.Selection.Background", Background),
                new("selection-left-panel", LocalizationManager.Get("Screen_V2_SelectionScreen"), "Screens.Selection.LeftPanel", LeftPanel),
                new("selection-leaderboard", "Leaderboard", "Screens.Selection.Leaderboard", () => SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard, LeftPanel.LeaderboardEditorSurface),
                new("selection-personal-best", "Personal Best", "Screens.Selection.PersonalBest", () => SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard, LeftPanel.PersonalBestEditorSurface),
                new("selection-modifiers", SelectionLocalization.Get("Modifiers"), "Screens.Selection.Modifiers",
                    () => SelectionScreen.ActiveLeftPanel.Value = SelectContainerPanel.Modifiers, LeftPanel.ModifiersEditorSurface),
                new("selection-filters", LocalizationManager.Get("Screen_Editor_Filter"), "Screens.Selection.Filter", () => FilterPanel.Expand(), FilterPanel),
                new("selection-mapsets", LocalizationManager.Get("Screen_Download_Mapsets"), new[] { "Screens.Selection.List", "Screens.Selection.Mapset" },
                    new[]
                    {
                        "Screens.Selection.List.ExpandedMapsetBackgroundColor",
                        "Screens.Selection.Mapset.HoveredBackgroundColor",
                        "Screens.Selection.Mapset.SelectedBackgroundColor",
                        "Screens.Selection.Mapset.DifficultyPillColor"
                    }, () => FilterPanel.SelectGroup(false), List),
                new("selection-difficulty", LocalizationManager.Get("Screen_Selection_Difficulty"), new[] { "Screens.Selection.Difficulty", "Screens.Selection.List.ExpandedMapsetBackgroundColor" },
                    new[]
                    {
                        "Screens.Selection.Difficulty.TextColor",
                        "Screens.Selection.Difficulty.SecondaryTextColor",
                        "Screens.Selection.Difficulty.CreatorTextColor",
                        "Screens.Selection.Difficulty.PillTextColor",
                        "Screens.Selection.Difficulty.BannerStatPillColor"
                    }, () => FilterPanel.SelectGroup(false), List),
                new("selection-single-difficulty", "Maps", "Screens.Selection.SingleDifficulty",
                    () => FilterPanel.SelectGroup(false), List),
                new("selection-playlists", "Playlists", "Screens.Selection.Playlist",
                    () =>
                    {
                        if (SelectionScreen.OpenedPlaylist != null)
                            SelectionScreen.ClosePlaylist();
                        else
                            FilterPanel.SelectGroup(true);
                    }, PlaylistList, PlaylistHeader)
            };
            Targets.Add(new SkinEditorTarget("footer-music-player-selection-stats", "Stat Panel", new[]
            {
                "Shared.MusicPlayer.SelectionStatsDisplay",
                "Shared.MusicPlayer.SelectionStatsBackgroundColor",
                "Shared.MusicPlayer.SelectionStatsColor",
                "Shared.MusicPlayer.SelectionStats"
            }, navigation.SelectionStatsEditorSurface)
            {
                IsSharedComponent = false
            });
            Targets.AddRange(navigation.GetSkinEditorTargets());
        }

        internal bool IsSelectedMapsetExpanded => List.IsSelectedMapsetExpanded;

        internal void SetNextSelectionExpanded(bool expand, Mapset mapset) =>
            CollapsedSelectionTarget = expand ? null : mapset;

        internal bool TryExpandSelectedMapset()
        {
            if (!List.TryExpandSelectedMapset())
                return false;

            FilterPanel?.Collapse();
            return true;
        }

        internal void OpenMapset(Map map)
        {
            CollapsedSelectionTarget = null;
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

            Columns.Position = new ScalableVector2(horizontalPadding, barHeight + verticalPadding);
            Columns.Size = new ScalableVector2(
                Math.Max(1, width - horizontalPadding * 2),
                Math.Max(1, height - barHeight * 2 - verticalPadding - Config.Layout.FooterGap));
            Columns.ColumnGap = Math.Min(Config.Layout.ContentGap, Columns.Width / 4f);
            Columns.RefreshLayout();

            FilterPanel.Resize(RightPanel.Width + horizontalPadding);
            ListRegion.Position = new ScalableVector2(0, Config.Filter.Height + Config.Layout.FilterListGap);
            ListRegion.Size = new ScalableVector2(RightPanel.Width, Math.Max(1, RightPanel.Height - ListRegion.Y));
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
            CollapsedSelectionTarget = null;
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
            EmptyState.Visible = SelectionScreen.AvailableMapsets.Count == 0;
            UpdateFilterMapCount();
            if (SelectionScreen.OpenedPlaylist != null && PlaylistHeader.Visible)
                PlaylistHeader.SetPlaylist(SelectionScreen.OpenedPlaylist);
        }

        private void OnGroupChanged(object sender, BindableValueChangedEventArgs<GroupMapsetsBy> args)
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

            ShowPlaylist(null, true);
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

        private void OnSelectedMapChanged(object sender, BindableValueChangedEventArgs<Map> args)
        {
            var changedByDifficultyFilter = SelectionScreen.IsRefreshingDifficultyFilter;
            Container.AddScheduledUpdate(() =>
            {
                if (Destroyed)
                    return;

                var selected = MapManager.Selected.Value;
                var expand = CollapsedSelectionTarget == null || selected == null ||
                             !CollapsedSelectionTarget.Maps.Contains(selected);
                CollapsedSelectionTarget = null;

                if (!changedByDifficultyFilter)
                    FilterPanel.Collapse();

                List.SetSelectedMap(selected, true, expand);
            });
        }

        private void OnListScrolled() => FilterPanel.Collapse();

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
