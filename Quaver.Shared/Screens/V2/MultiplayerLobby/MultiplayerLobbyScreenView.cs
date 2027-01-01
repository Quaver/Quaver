using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.V2.MultiplayerLobby.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Navigation;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby
{
    internal sealed partial class MultiplayerLobbyScreenView : ScreenView, ISkinV2EditorHost,
        ISkinV2EditorTargetSelectionHost, ISkinV2CustomElementsHost
    {
        private SkinStoreV2Lease Skin { get; }
        private SkinV2Config RootConfig { get; set; }
        private SkinV2MultiplayerLobbyConfig Config => RootConfig.Screens.MultiplayerLobby;
        private SkinV2NavigationConfig NavigationConfig => RootConfig.Shared.Navigation;

        private MultiplayerLobbyScreen LobbyScreen => (MultiplayerLobbyScreen) Screen;

        private Color BackgroundClearColor { get; set; }
        private NavigationBar Background { get; set; } = null!;
        private Container SafeArea { get; set; } = null!;
        private ScreenNavigation Navigation { get; set; } = null!;
        private MultiplayerLobbySearchPanel SearchPanel { get; set; } = null!;
        private MultiplayerLobbyMatchInfoPanel MatchInfoPanel { get; set; } = null!;
        private MultiplayerGameList GameList { get; set; } = null!;
        private MultiplayerLobbyRightClickOptions RightClickOptions { get; set; } = null!;
        private List<(SkinV2CustomImageConfig Config, Sprite Sprite)> CustomElements { get; set; } = new();
        private Dictionary<Sprite, (string AnchorId, RectangleF TargetRect, RectangleF SafeRect, Vector2 SpriteSize)> CustomPlacementState { get; } = new();
        private float? LiveMatchInfoPanelWidth { get; set; }

        private Container ContentRoot { get; set; } = null!;
        private Container DropdownOverlay { get; set; } = null!;

        private int LastGamesRevision { get; set; } = -1;
        private float LastWindowWidth { get; set; } = -1;
        private float LastWindowHeight { get; set; } = -1;
        private MultiplayerGame EditorSelectedGame { get; set; } = null!;
        private string SelectedEditorTargetId { get; set; } = null!;

        private List<SkinEditorTarget> editorTargets = new List<SkinEditorTarget>();

        private float NavigationBarHeight => NavigationConfig.GetBarHeight();

        public Container PreviewRoot { get; }
        public Container EditorRoot { get; }

        public string EditorGroupLabel =>
            LocalizationManager.Get("SkinEditor_Group_MultiplayerLobby");

        public IReadOnlyList<SkinEditorTarget> EditorTargets => editorTargets;

        public Container CustomElementsContainer => SafeArea;

        public IList<SkinV2CustomImageConfig> GetCustomElements(SkinV2Config config) =>
            config.Screens.MultiplayerLobby.CustomElements;

        public IReadOnlyList<(string Id, string Label, Drawable Drawable)> GetCustomAnchorTargets()
        {
            var targets = new List<(string, string, Drawable)>();
            if (SearchPanel != null)
                targets.Add(("lobby-search", LocalizationManager.Get("SkinEditor_Component_SearchArea"), SearchPanel));
            if (MatchInfoPanel != null)
            {
                targets.Add(("lobby-match-info", LocalizationManager.Get("SkinEditor_Component_MatchInfo"), MatchInfoPanel));
                if (MatchInfoPanel.HeaderAnchor != null)
                    targets.Add(("lobby-match-header", "Match Info Header", MatchInfoPanel.HeaderAnchor));
                if (MatchInfoPanel.ContentAnchor != null)
                    targets.Add(("lobby-match-content", "Match Info Content", MatchInfoPanel.ContentAnchor));
                if (MatchInfoPanel.FooterAnchor != null)
                    targets.Add(("lobby-match-actions", "Match Info Action Bar", MatchInfoPanel.FooterAnchor));
            }
            if (GameList != null)
                targets.Add(("lobby-games", LocalizationManager.Get("SkinEditor_Component_GameList"), GameList));
            if (Navigation?.TopBarAnchor != null)
                targets.Add(("nav-top-bar", "Top Bar", Navigation.TopBarAnchor));
            if (Navigation?.BottomBarAnchor != null)
                targets.Add(("nav-bottom-bar", "Bottom Bar", Navigation.BottomBarAnchor));
            if (Navigation?.MusicPlayerAnchor != null)
                targets.Add(("nav-jukebox", "Jukebox", Navigation.MusicPlayerAnchor));
            return targets;
        }

        public void RevealCustomAnchorTarget(string anchorId)
        {
            if (anchorId == "lobby-match-actions")
            {
                MatchInfoPanel?.PreviewEmptyState(false);
                RefreshCustomElementPlacements();
            }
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

        public MultiplayerLobbyScreenView(MultiplayerLobbyScreen screen) : base(screen)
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

            screen.State.SelectedGame.ValueChanged += OnSelectedGameChanged;
            BuildContent();
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            SyncGames();
            HandleRowNavigation();
            Container.Update(gameTime);
            UpdateBodyLayout();
            RefreshCustomElementPlacementsIfNeeded();
        }

        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(BackgroundClearColor);
            Container.Draw(gameTime);
        }

        public override void Destroy()
        {
            LobbyScreen.State.SelectedGame.ValueChanged -= OnSelectedGameChanged;
            RightClickOptions?.Dispose();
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
            RootConfig = config;
            Navigation = null!;
            BuildContent();
            if (EditorRoot.Visible)
                ApplyEditorTargetPreviewState();
            if (dropdown >= 0)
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
            RightClickOptions?.Dismiss();

            if (active)
            {
                var visibleGames = LobbyScreen.State.VisibleGames;
                EditorSelectedGame = LobbyScreen.State.SelectedGame.Value ??
                                     (visibleGames.Count > 0 ? visibleGames[0] : PreviewGames[0]);
            }
            else
            {
                LiveMatchInfoPanelWidth = null;
                V2DropdownRegistry.CloseActive();
                EditorSelectedGame = null!;
                OnSkinEditorTargetSelected(null);
            }

            LastGamesRevision = -1;
            SyncGames();
            MatchInfoPanel.SetGame(GetDisplayedSelectedGame());
            UpdateBodyLayout();
            UpdateEditorLayout();
        }

        private bool CanHandleInput() =>
            GameBase.Game.IsActive && DialogManager.Dialogs.Count == 0;

        private MultiplayerGame GetDisplayedSelectedGame() =>
            EditorRoot.Visible ? EditorSelectedGame : LobbyScreen.State.SelectedGame.Value;

        private void HandleSelectGame(MultiplayerGame game)
        {
            if (EditorRoot.Visible)
            {
                EditorSelectedGame = game;
                MatchInfoPanel?.SetGame(game);
                return;
            }

            LobbyScreen.State.SelectGame(game);
        }

        private void HandleRowNavigation()
        {
            if (EditorRoot.Visible || !CanHandleInput() || V2DropdownRegistry.HasActiveDropdown || SearchPanel.HasFocusedFilter)
                return;

            if (KeyboardManager.IsUniqueKeyPress(Keys.Down))
                GameList.MoveSelection(1);
            else if (KeyboardManager.IsUniqueKeyPress(Keys.Up))
                GameList.MoveSelection(-1);
            else if (KeyboardManager.IsUniqueKeyPress(Keys.Enter) && LobbyScreen.State.SelectedGame.Value != null)
                MultiplayerLobbyState.JoinGame(LobbyScreen.State.SelectedGame.Value);
        }

        private void BuildContent()
        {
            LiveMatchInfoPanelWidth = null;
            RightClickOptions?.Dispose();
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
            RightClickOptions = new MultiplayerLobbyRightClickOptions(DropdownOverlay, RootConfig.Shared.Dropdown);

            SearchPanel = new MultiplayerLobbySearchPanel(
                Math.Max(1, WindowManager.Width - Config.Layout.HorizontalPadding * 2),
                LobbyScreen.State, Config, DropdownOverlay)
            {
                Parent = SafeArea,
                Position = new ScalableVector2(0, 0)
            };

            MatchInfoPanel = new MultiplayerLobbyMatchInfoPanel(
                Skin,
                Config.MatchInfo,
                Config.GameRow,
                game => MultiplayerLobbyState.JoinGame(game),
                game => MultiplayerLobbyState.JoinGame(game, spectating: true),
                MultiplayerLobbyState.ViewMatchHistory,
                CanHandleInput)
            {
                Parent = SafeArea
            };

            GameList = new MultiplayerGameList(
                Skin,
                Config.GameList,
                Config.GameRow,
                GetDisplayedSelectedGame,
                HandleSelectGame,
                game => MultiplayerLobbyState.JoinGame(game),
                game => RightClickOptions.ShowGame(game),
                () => CanHandleInput() && !MatchInfoPanel.IsScrollAreaHovered)
            {
                Parent = SafeArea
            };

            CustomElements = SkinV2CustomElements.Build(Skin, SafeArea, Config.CustomElements);

            LastGamesRevision = -1;
            SyncGames();
            MatchInfoPanel.SetGame(GetDisplayedSelectedGame());

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);

            var maxPanelWidth = Math.Max(SkinV2MultiplayerLobbyLayoutConfig.MinMatchInfoPanelWidth,
                Math.Min(1400f, SafeArea.Width - Config.Layout.MatchInfoPanelGap - 500f));
            editorTargets = new List<SkinEditorTarget>
            {
                new SkinEditorTarget("lobby-background",
                    LocalizationManager.Get("SkinEditor_Component_Background"),
                    "Screens.MultiplayerLobby.Background", Background)
            };
            editorTargets.AddRange(SearchPanel.GetSkinEditorTargets());
            editorTargets.AddRange(GetListTargets());
            editorTargets.Add(new SkinEditorTarget("lobby-match-info",
                LocalizationManager.Get("SkinEditor_Component_MatchInfo"),
                "Screens.MultiplayerLobby.Layout.MatchInfoPanelWidth", MatchInfoPanel)
            {
                SelectedSurface = () => MatchInfoPanel,
                Resize = new SkinEditorResizeBinding
                {
                    PropertyPath = "Screens.MultiplayerLobby.Layout.MatchInfoPanelWidth",
                    Axis = SkinEditorResizeAxis.Width,
                    MinValue = SkinV2MultiplayerLobbyLayoutConfig.MinMatchInfoPanelWidth,
                    MaxValue = maxPanelWidth,
                    ApplyLive = (_, width) =>
                    {
                        LiveMatchInfoPanelWidth = width;
                        UpdateBodyLayout();
                        RefreshCustomElementPlacements();
                    }
                }
            });
            editorTargets.AddRange(MatchInfoPanel.GetSkinEditorTargets()
                .Where(target => target.Id != "lobby-match-info"));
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
            navigation.ShowApplicationTopBar(QuaverScreenType.Lobby);
            navigation.ShowMultiplayerLobbyFooter(
                LobbyScreen.ExitToMainMenu,
                LobbyScreen.State.QuickMatch,
                MultiplayerLobbyState.OpenCreateGameDialog);
        }

        private void AddNavigationTargets(ScreenNavigation navigation)
        {
            editorTargets.AddRange(navigation.GetSkinEditorTargets()
                .Where(target => editorTargets.All(existing => existing.Id != target.Id)));
            RebuildCustomEditorTargets();
        }

        private void SyncGames()
        {
            if (GameList == null)
                return;

            var state = LobbyScreen.State;
            if (state.Revision == LastGamesRevision)
                return;

            LastGamesRevision = state.Revision;
            var games = EditorRoot.Visible && state.VisibleGames.Count == 0
                ? PreviewGames
                : state.VisibleGames;

            if (EditorRoot.Visible && (EditorSelectedGame == null || games.All(game => game.Id != EditorSelectedGame.Id)))
                EditorSelectedGame = games.Count > 0 ? games[0] : null!;

            GameList.SetGames(games, state.PreserveScroll);
            SearchPanel.SetResultCount(state.VisibleGames.Count);
            if (EditorRoot.Visible)
                MatchInfoPanel?.SetGame(EditorSelectedGame!);
        }

        private void OnSelectedGameChanged(object? sender, BindableValueChangedEventArgs<MultiplayerGame> args)
        {
            if (!EditorRoot.Visible)
                MatchInfoPanel?.SetGame(args.Value);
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
                Math.Max(1, height - NavigationBarHeight * 2 - Config.Layout.TopPadding - Config.Layout.ListBottomPadding));

            SearchPanel.Position = new ScalableVector2(0, 0);
            SearchPanel.Width = SafeArea.Width;

            var layerItems = new List<(Drawable Drawable, SkinV2PlacementConfig Placement)>
            {
                (MatchInfoPanel, new SkinV2PlacementConfig(Alignment.TopLeft)),
                (GameList, new SkinV2PlacementConfig(Alignment.TopRight)),
                (SearchPanel, new SkinV2PlacementConfig(Alignment.TopCenter))
            };
            foreach (var (customConfig, customSprite) in CustomElements)
                layerItems.Add((customSprite, customConfig.Placement));
            SkinV2PlacementConfig.ApplyLayerOrder(SafeArea, layerItems.ToArray());

            UpdateBodyLayout();
            RefreshCustomElementPlacements();
            UpdateEditorLayout();
        }

        private void UpdateBodyLayout()
        {
            if (GameList == null || MatchInfoPanel == null || SafeArea == null)
                return;

            const float minimumListWidth = 500;
            var minPanelWidth = SkinV2MultiplayerLobbyLayoutConfig.MinMatchInfoPanelWidth;
            var requestedPanelWidth = LiveMatchInfoPanelWidth ?? Config.Layout.MatchInfoPanelWidth;
            var panelGap = Config.Layout.MatchInfoPanelGap;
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

            var listWidth = showPanel ? Math.Max(1, availableWidth - panelWidth - panelGap) : availableWidth;
            var y = SearchPanel.Y + SearchPanel.Height + Config.Layout.ListTopGap;
            var height = Math.Max(1, SafeArea.Height - y);

            var listX = showPanel ? panelWidth + panelGap : 0;
            if (Math.Abs(GameList.X - listX) >= 0.5f || Math.Abs(GameList.Y - y) >= 0.5f)
                GameList.Position = new ScalableVector2(listX, y);

            GameList.Resize(new ScalableVector2(listWidth, height));

            if (Math.Abs(MatchInfoPanel.X) >= 0.5f || Math.Abs(MatchInfoPanel.Y - y) >= 0.5f)
                MatchInfoPanel.Position = new ScalableVector2(0, y);

            if (Math.Abs(MatchInfoPanel.Width - panelWidth) >= 0.5f || Math.Abs(MatchInfoPanel.Height - height) >= 0.5f)
                MatchInfoPanel.Size = new ScalableVector2(panelWidth, height);

            MatchInfoPanel.SetActive(showPanel);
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
