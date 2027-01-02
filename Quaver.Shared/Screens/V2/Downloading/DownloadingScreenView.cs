using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.V2.Downloading.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Navigation;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal sealed partial class DownloadingScreenView : ScreenView, ISkinV2EditorHost,
        ISkinV2EditorTargetSelectionHost, ISkinV2CustomElementsHost
    {
        private SkinStoreV2Lease Skin { get; }

        private SkinV2Config RootConfig { get; set; }

        private SkinV2DownloadingConfig Config => RootConfig.Screens.Downloading;

        private SkinV2NavigationConfig NavigationConfig => RootConfig.Shared.Navigation;

        private Color BackgroundClearColor { get; set; }

        private NavigationBar Background { get; set; } = null!;

        private Container SafeArea { get; set; } = null!;

        private ScreenNavigation Navigation { get; set; } = null!;

        private DownloadingSearchPanel SearchPanel { get; set; } = null!;

        private DownloadingMapsetList MapsetList { get; set; } = null!;

        private DownloadingLeaderboardPanel LeaderboardPanel { get; set; } = null!;

        private const string LeaderboardTabAnchorId = "download-tab-leaderboard";
        private const string DifficultyListTabAnchorId = "download-tab-difficulties";
        private const string MapViewTabAnchorId = "download-tab-map-view";

        private List<(SkinV2CustomImageConfig Config, Sprite Sprite)> CustomElements { get; set; } = new();

        private Dictionary<Sprite, (string AnchorId, RectangleF TargetRect, RectangleF SafeRect, Vector2 SpriteSize)> CustomPlacementState { get; } = new();

        private float? LiveLeaderboardPanelWidth { get; set; }

        private int LastMapsetRevision { get; set; } = -1;

        private DownloadSearchTab? LastSearchTab { get; set; }

        private Container ContentRoot { get; set; } = null!;

        private Container DropdownOverlay { get; set; } = null!;

        private float LastWindowWidth { get; set; } = -1;

        private float LastWindowHeight { get; set; } = -1;

        private List<SkinEditorTarget> editorTargets = new List<SkinEditorTarget>();

        private float NavigationBarHeight =>
            NavigationConfig.Button.Size + NavigationConfig.EdgePadding * 2;

        public Container PreviewRoot { get; }

        public Container EditorRoot { get; }

        public string EditorGroupLabel =>
            LocalizationManager.Get("SkinEditor_Group_Download");

        public IReadOnlyList<SkinEditorTarget> EditorTargets => editorTargets;

        public Container CustomElementsContainer => SafeArea;

        public IList<SkinV2CustomImageConfig> GetCustomElements(SkinV2Config config) =>
            config.Screens.Downloading.CustomElements;

        public IReadOnlyList<(string Id, string Label, Drawable Drawable)> GetCustomAnchorTargets()
        {
            var targets = new List<(string, string, Drawable)>();
            if (SearchPanel != null)
                targets.Add(("download-search", LocalizationManager.Get("SkinEditor_Component_SearchArea"), SearchPanel));
            if (LeaderboardPanel != null)
            {
                targets.Add(("download-panel", "Left Panel", LeaderboardPanel));
                if (LeaderboardPanel.HeaderAnchor != null)
                    targets.Add(("download-header", "Left Panel Header", LeaderboardPanel.HeaderAnchor));
                if (LeaderboardPanel.ContentAnchor != null)
                    targets.Add(("download-content", "Left Panel Content", LeaderboardPanel.ContentAnchor));
                if (LeaderboardPanel.LeaderboardAnchor != null)
                    targets.Add((LeaderboardTabAnchorId, "Leaderboard", LeaderboardPanel.LeaderboardAnchor));
                if (LeaderboardPanel.DifficultyListAnchor != null)
                    targets.Add((DifficultyListTabAnchorId, "Difficulty List", LeaderboardPanel.DifficultyListAnchor));
                if (LeaderboardPanel.MapViewAnchor != null)
                    targets.Add((MapViewTabAnchorId, "Map View", LeaderboardPanel.MapViewAnchor));
            }
            if (MapsetList != null)
                targets.Add(("download-mapsets", LocalizationManager.Get("Screen_Download_Mapsets"), MapsetList));
            if (Navigation?.TopBarAnchor != null)
                targets.Add(("nav-top-bar", "Top Bar", Navigation.TopBarAnchor));
            if (Navigation?.BottomBarAnchor != null)
                targets.Add(("nav-bottom-bar", "Bottom Bar", Navigation.BottomBarAnchor));
            return targets;
        }

        public void RevealCustomAnchorTarget(string anchorId)
        {
            switch (anchorId)
            {
                case LeaderboardTabAnchorId:
                    LeaderboardPanel?.ShowTab(true);
                    break;
                case DifficultyListTabAnchorId:
                    LeaderboardPanel?.ShowTab(false);
                    break;
                case MapViewTabAnchorId:
                    LeaderboardPanel?.ShowMapPreview();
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

        public DownloadingScreenView(DownloadingScreen screen) : base(screen)
        {
            Skin = SkinManager.AcquireV2();
            RootConfig = Skin.Config;

            Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            PreviewRoot = new SkinEditorPreviewRoot
            {
                Parent = Container,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Pivot = Vector2.Zero
            };
            EditorRoot = new Container
            {
                Parent = Container,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Visible = false
            };

            BuildContent();
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            SyncMapsetResults();
            HandleRowNavigation();
            Container.Update(gameTime);
            UpdateMapsetListLayout();
            RefreshCustomElementPlacementsIfNeeded();
        }

        private void HandleRowNavigation()
        {
            if (EditorRoot.Visible || !GameBase.Game.IsActive || DialogManager.Dialogs.Count > 0 ||
                V2DropdownRegistry.HasActiveDropdown || SearchPanel.HasFocusedFilter ||
                LeaderboardPanel.IsMapPreviewSeekBarHovered ||
                KeyboardManager.IsAltDown() ||
                ((DownloadingScreen) Screen).SearchState.ActiveTab.Value != DownloadSearchTab.Mapsets)
                return;

            if (KeyboardManager.IsUniqueKeyPress(Keys.Down) || KeyboardManager.IsUniqueKeyPress(Keys.Right))
                MapsetList.MoveSelection(1);
            else if (KeyboardManager.IsUniqueKeyPress(Keys.Up) || KeyboardManager.IsUniqueKeyPress(Keys.Left))
                MapsetList.MoveSelection(-1);
            else if (KeyboardManager.IsUniqueKeyPress(Keys.Enter))
                MapsetList.Download(MapsetList.SelectedMapset);
        }

        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(BackgroundClearColor);
            Container.Draw(gameTime);
        }

        public override void Destroy()
        {
            Container.Destroy();
            Skin.Dispose();
        }

        public void EnsureNavigation()
        {
            var navigation = ScreenNavigation.EnsureAttached(PreviewRoot);
            Navigation = navigation;
            ConfigureNavigation(navigation);
            AddNavigationTargets(navigation);
            RefreshCustomElementPlacements();
        }

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            var dropdown = SearchPanel.OpenDropdownIndex;
            var leaderboard = LeaderboardPanel.ShowingLeaderboard;
            var mapPreview = LeaderboardPanel.ShowingMapPreview;
            var leaderboardDropdown = LeaderboardPanel.TypeDropdown.Opened;
            RootConfig = config;
            Navigation = null!;
            BuildContent();
            if (mapPreview)
                LeaderboardPanel.ShowMapPreview();
            else
                LeaderboardPanel.ShowTab(leaderboard);
            if (!mapPreview && leaderboardDropdown)
                LeaderboardPanel.TypeDropdown.Open();
            else if (dropdown >= 0)
                SearchPanel.OpenDropdown(dropdown);

            var navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
            Navigation = navigation;
            ConfigureNavigation(navigation);
            AddNavigationTargets(navigation);
            RefreshCustomElementPlacements();
            UpdateEditorLayout();
        }

        public void SetSkinEditorLayout(bool active)
        {
            EditorRoot.Visible = active;
            if (!active)
            {
                LiveLeaderboardPanelWidth = null;
                V2DropdownRegistry.CloseActive();
                OnSkinEditorTargetSelected(null);
                SearchPanel.FocusSearch();
            }

            if (((DownloadingScreen) Screen).MapsetSearch.Mapsets.Count == 0)
                LastMapsetRevision = -1;
            SyncMapsetResults();
            LeaderboardPanel.SetEditorPreview(active);
            UpdateEditorLayout();
        }

        private void BuildContent()
        {
            LiveLeaderboardPanelWidth = null;
            ContentRoot?.Destroy();
            Skin.ClearGradients();
            ContentRoot = new Container
            {
                Parent = PreviewRoot,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height)
            };

            BackgroundClearColor = SkinV2Color.Parse(Config.Background.SolidColor);
            Background = new NavigationBar(WindowManager.Width, WindowManager.Height)
            {
                Parent = ContentRoot
            };
            SkinV2Background.Apply(Background, Skin, Config.Background);
            SafeArea = new Container
            {
                Parent = ContentRoot
            };
            DropdownOverlay = new Container
            {
                Parent = ContentRoot,
                Size = ContentRoot.Size,
                DrawOrder = 1000
            };
            SearchPanel = new DownloadingSearchPanel(
                Math.Max(1, WindowManager.Width - Config.Layout.HorizontalPadding * 2),
                ((DownloadingScreen) Screen).SearchState, Config, DropdownOverlay)
            {
                Parent = SafeArea,
                Position = new ScalableVector2(0, 0)
            };
            var screen = (DownloadingScreen) Screen;
            LeaderboardPanel = new DownloadingLeaderboardPanel(Skin, Config, DropdownOverlay, screen.GetPreviewTrackState, screen.ActiveLeftPanel)
            {
                Parent = SafeArea
            };
            MapsetList = new DownloadingMapsetList(Skin, Config.MapsetList, Config.MapsetRow,
                screen.MapsetSearch.RequestNextPage,
                screen.MapsetSearch.Start,
                screen.MapsetSearch.MarkDownloaded,
                mapset =>
                {
                    if (!EditorRoot.Visible)
                        screen.PreviewMapset(mapset);
                    LeaderboardPanel.SetMapset(mapset);
                },
                () => DialogManager.Dialogs.Count == 0 && !V2DropdownRegistry.HasActiveDropdown)
            {
                Parent = SafeArea
            };
            CustomElements = SkinV2CustomElements.Build(Skin, SafeArea, Config.CustomElements);
            LastMapsetRevision = -1;
            LastSearchTab = null;
            LeaderboardPanel.SetEditorPreview(EditorRoot.Visible);
            SyncMapsetResults();

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);

            var maxPanelWidth = Math.Max(SkinV2DownloadingLayoutConfig.MinLeaderboardPanelWidth,
                Math.Min(1400f, SafeArea.Width - Config.Layout.LeaderboardPanelGap - 500f));
            editorTargets = new List<SkinEditorTarget>
            {
                new SkinEditorTarget("downloading-background",
                    LocalizationManager.Get("SkinEditor_Component_Background"),
                    "Screens.Downloading.Background", Background),
            };
            editorTargets.AddRange(SearchPanel.GetSkinEditorTargets());
            editorTargets.AddRange(GetListTargets());
            editorTargets.Add(new SkinEditorTarget("download-panel", "Left Panel",
                "Screens.Downloading.Layout.LeaderboardPanelWidth", LeaderboardPanel)
            {
                SelectedSurface = () => LeaderboardPanel,
                Resize = new SkinEditorResizeBinding
                {
                    PropertyPath = "Screens.Downloading.Layout.LeaderboardPanelWidth",
                    Axis = SkinEditorResizeAxis.Width,
                    MinValue = SkinV2DownloadingLayoutConfig.MinLeaderboardPanelWidth,
                    MaxValue = maxPanelWidth,
                    ApplyLive = (_, width) =>
                    {
                        LiveLeaderboardPanelWidth = width;
                        UpdateMapsetListLayout();
                        RefreshCustomElementPlacements();
                    }
                }
            });
            editorTargets.AddRange(LeaderboardPanel.GetSkinEditorTargets()
                .Where(target => target.Id != "download-panel"));
            RebuildCustomEditorTargets();
        }

        private void RebuildCustomEditorTargets()
        {
            editorTargets.RemoveAll(target =>
                target.Id == SkinV2CustomElements.GroupId ||
                !string.IsNullOrWhiteSpace(target.CustomElementId));
            editorTargets.AddRange(SkinV2CustomElements.CreateEditorTargets(CustomElements, SafeArea,
                GetCustomAnchorTargetMap(), RevealCustomAnchorTarget));
        }

        private void ConfigureNavigation(ScreenNavigation navigation)
        {
            var screen = (DownloadingScreen) Screen;
            navigation.ShowApplicationTopBar(QuaverScreenType.Download);
            navigation.ShowDownloadFooter(
                screen.ExitToPreviousScreen,
                () => MapsetList?.MoveSelection(-1),
                () => MapsetList?.MoveSelection(1),
                screen.GetCurrentPreviewTrack,
                screen.TogglePreviewPause,
                screen.SeekPreview);
        }

        private void AddNavigationTargets(ScreenNavigation navigation)
        {
            editorTargets.AddRange(navigation.GetSkinEditorTargets()
                .Where(target => editorTargets.All(existing => existing.Id != target.Id)));
            RebuildCustomEditorTargets();
        }

        private void UpdateResponsiveLayout(bool force = false)
        {
            var width = WindowManager.Width;
            var height = WindowManager.Height;
            if (!force && Math.Abs(width - LastWindowWidth) < 0.001f &&
                Math.Abs(height - LastWindowHeight) < 0.001f)
                return;

            LastWindowWidth = width;
            LastWindowHeight = height;
            Container.Size = new ScalableVector2(width, height);
            PreviewRoot.Size = new ScalableVector2(width, height);
            ContentRoot.Size = new ScalableVector2(width, height);
            Background.Size = new ScalableVector2(width, height);
            DropdownOverlay.Size = new ScalableVector2(width, height);

            var horizontalPadding = Math.Min(Config.Layout.HorizontalPadding, width / 4f);
            SafeArea.Position = new ScalableVector2(horizontalPadding,
                NavigationBarHeight + Config.Layout.TopPadding);
            SafeArea.Size = new ScalableVector2(
                Math.Max(1, width - horizontalPadding * 2),
                Math.Max(1, height - NavigationBarHeight * 2 - Config.Layout.TopPadding - Config.Layout.MapsetListBottomPadding));

            SearchPanel.Position = new ScalableVector2(0, 0);
            SearchPanel.Width = SafeArea.Width;

            var layerItems = new List<(Drawable Drawable, SkinV2PlacementConfig Placement)>
            {
                (LeaderboardPanel, new SkinV2PlacementConfig(Alignment.TopLeft)),
                (MapsetList, new SkinV2PlacementConfig(Alignment.TopRight)),
                (SearchPanel, new SkinV2PlacementConfig(Alignment.TopCenter))
            };
            foreach (var (customConfig, customSprite) in CustomElements)
                layerItems.Add((customSprite, customConfig.Placement));
            SkinV2PlacementConfig.ApplyLayerOrder(SafeArea, layerItems.ToArray());

            UpdateMapsetListLayout();
            RefreshCustomElementPlacements();
            UpdateEditorLayout();
        }

        private void SyncMapsetResults()
        {
            if (MapsetList == null)
                return;

            var screen = (DownloadingScreen) Screen;
            var search = screen.MapsetSearch;
            var tab = screen.SearchState.ActiveTab.Value;
            var resultsChanged = search.Revision != LastMapsetRevision;
            if (resultsChanged)
            {
                LastMapsetRevision = search.Revision;
                MapsetList.SetMapsets(EditorRoot.Visible && search.Mapsets.Count == 0
                    ? PreviewMapsets : search.Mapsets, search.PreserveScroll);
                LeaderboardPanel.SetMapset(MapsetList.SelectedMapset);
            }

            if (resultsChanged || LastSearchTab != tab)
            {
                LastSearchTab = tab;
                SearchPanel.SetResultCount(tab == DownloadSearchTab.Mapsets ? search.TotalResults : 0);
            }

            MapsetList.SetStatus(search.Status);
            MapsetList.SetActive(tab == DownloadSearchTab.Mapsets);
        }

        private void UpdateMapsetListLayout()
        {
            if (MapsetList == null || SafeArea == null)
                return;

            const float minimumListWidth = 500;
            var minPanelWidth = SkinV2DownloadingLayoutConfig.MinLeaderboardPanelWidth;
            var requestedPanelWidth = LiveLeaderboardPanelWidth ?? Config.Layout.LeaderboardPanelWidth;
            var panelGap = Config.Layout.LeaderboardPanelGap;
            var availableWidth = Math.Max(1, SafeArea.Width);
            var showPanel = availableWidth >= Math.Max(Config.Layout.ReflowBreakpoint, minPanelWidth + panelGap + minimumListWidth);
            float panelWidth;
            if (showPanel)
            {
                var maxPanelWidth = Math.Max(minPanelWidth, availableWidth - panelGap - minimumListWidth);
                panelWidth = Math.Clamp(requestedPanelWidth, minPanelWidth, maxPanelWidth);
            }
            else if (EditorRoot.Visible)
            {
                panelWidth = Math.Min(requestedPanelWidth, availableWidth * 0.45f);
                showPanel = true;
            }
            else
            {
                panelWidth = requestedPanelWidth;
            }

            var width = showPanel ? Math.Max(1, availableWidth - panelWidth - panelGap) : availableWidth;
            var y = SearchPanel.Y + SearchPanel.Height + Config.Layout.MapsetListTopGap;
            var height = Math.Max(1, SafeArea.Height - y);

            var listX = showPanel ? panelWidth + panelGap : 0;
            if (Math.Abs(MapsetList.X - listX) >= 0.5f || Math.Abs(MapsetList.Y - y) >= 0.5f)
                MapsetList.Position = new ScalableVector2(listX, y);

            MapsetList.Resize(new ScalableVector2(width, height));

            if (Math.Abs(LeaderboardPanel.X) >= 0.5f || Math.Abs(LeaderboardPanel.Y - y) >= 0.5f)
                LeaderboardPanel.Position = new ScalableVector2(0, y);

            if (Math.Abs(LeaderboardPanel.Width - panelWidth) >= 0.5f || Math.Abs(LeaderboardPanel.Height - height) >= 0.5f)
                LeaderboardPanel.Size = new ScalableVector2(panelWidth, height);

            LeaderboardPanel.SetActive(showPanel && ((DownloadingScreen) Screen).SearchState.ActiveTab.Value == DownloadSearchTab.Mapsets);
        }

        private void UpdateEditorLayout()
        {
            Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            EditorRoot.Size = Container.Size;

            PreviewRoot.Position = new ScalableVector2(0, 0);
            PreviewRoot.Scale = Vector2.One;
        }
    }
}
