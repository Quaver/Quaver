using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Navigation;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby
{
    internal sealed partial class MultiplayerLobbyScreenView : ScreenView, ISkinV2EditorHost, ISkinV2EditorTargetSelectionHost
    {
        private SkinStoreV2Lease Skin { get; }
        private SkinV2Config RootConfig { get; set; }
        private SkinV2MultiplayerLobbyConfig Config => RootConfig.Screens.MultiplayerLobby;
        private SkinV2NavigationConfig NavigationConfig => RootConfig.Shared.Navigation;

        private MultiplayerLobbyScreen LobbyScreen => (MultiplayerLobbyScreen) Screen;

        private Color BackgroundClearColor { get; set; }
        private NavigationBar Background { get; set; }
        private MultiplayerLobbySearchPanel SearchPanel { get; set; }
        private MultiplayerLobbyMatchInfoPanel MatchInfoPanel { get; set; }
        private MultiplayerGameList GameList { get; set; }
        private MultiplayerLobbyRightClickOptions RightClickOptions { get; set; }

        private Container ContentRoot { get; set; }
        private Container DropdownOverlay { get; set; }

        private int LastGamesRevision { get; set; } = -1;
        private float LastWindowWidth { get; set; } = -1;
        private float LastWindowHeight { get; set; } = -1;
        private MultiplayerGame EditorSelectedGame { get; set; }
        private string SelectedEditorTargetId { get; set; }

        private List<SkinEditorTarget> editorTargets = new List<SkinEditorTarget>();

        private float NavigationBarHeight => NavigationConfig.GetBarHeight();

        public Container PreviewRoot { get; }
        public Container EditorRoot { get; }

        public string EditorGroupLabel =>
            LocalizationManager.Get("SkinEditor_Group_MultiplayerLobby");

        public IReadOnlyList<SkinEditorTarget> EditorTargets => editorTargets;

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
            ConfigureNavigation(navigation);
            AddNavigationTargets(navigation);
        }

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            var dropdown = SearchPanel.OpenDropdownIndex;
            RootConfig = config;
            BuildContent();
            if (EditorRoot.Visible)
                ApplyEditorTargetPreviewState();
            if (dropdown >= 0)
                SearchPanel.OpenDropdown(dropdown);

            var navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
            ConfigureNavigation(navigation);
            AddNavigationTargets(navigation);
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
                V2DropdownRegistry.CloseActive();
                EditorSelectedGame = null;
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
                Parent = ContentRoot,
                Background = SkinV2Background.Create(Skin, Config.Background)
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
                Parent = ContentRoot,
                Position = new ScalableVector2(Config.Layout.HorizontalPadding,
                    NavigationBarHeight + Config.Layout.TopPadding)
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
                Parent = ContentRoot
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
                Parent = ContentRoot
            };

            LastGamesRevision = -1;
            SyncGames();
            MatchInfoPanel.SetGame(GetDisplayedSelectedGame());

            editorTargets = new List<SkinEditorTarget>
            {
                new SkinEditorTarget("lobby-background",
                    LocalizationManager.Get("SkinEditor_Component_Background"),
                    "Screens.MultiplayerLobby.Background", Background)
            };
            editorTargets.AddRange(SearchPanel.GetSkinEditorTargets());
            editorTargets.AddRange(GetListTargets());
            editorTargets.AddRange(MatchInfoPanel.GetSkinEditorTargets());

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);
        }

        private void ConfigureNavigation(ScreenNavigation navigation)
        {
            navigation.ShowApplicationTopBar(QuaverScreenType.Lobby);
            navigation.ShowMultiplayerLobbyFooter(
                LobbyScreen.ExitToMainMenu,
                LobbyScreen.State.QuickMatch,
                MultiplayerLobbyState.OpenCreateGameDialog);
        }

        private void AddNavigationTargets(ScreenNavigation navigation) =>
            editorTargets.AddRange(navigation.GetSkinEditorTargets()
                .Where(target => editorTargets.All(existing => existing.Id != target.Id)));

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
                EditorSelectedGame = games.Count > 0 ? games[0] : null;

            GameList.SetGames(games, state.PreserveScroll);
            SearchPanel.SetResultCount(state.VisibleGames.Count);
            if (EditorRoot.Visible)
                MatchInfoPanel?.SetGame(EditorSelectedGame);
        }

        private void OnSelectedGameChanged(object sender, BindableValueChangedEventArgs<MultiplayerGame> args)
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
            SearchPanel.Position = new ScalableVector2(Config.Layout.HorizontalPadding,
                NavigationBarHeight + Config.Layout.TopPadding);
            SearchPanel.Width = Math.Max(1, width - Config.Layout.HorizontalPadding * 2);
            UpdateBodyLayout();
            UpdateEditorLayout();
        }

        private void UpdateBodyLayout()
        {
            if (GameList == null || MatchInfoPanel == null)
                return;

            const float minimumListWidth = 500;
            var panelWidth = Config.Layout.MatchInfoPanelWidth;
            var panelGap = Config.Layout.MatchInfoPanelGap;
            var availableWidth = Math.Max(1, WindowManager.Width - Config.Layout.HorizontalPadding * 2);
            var showPanel = availableWidth >= Math.Max(Config.Layout.ReflowBreakpoint, panelWidth + panelGap + minimumListWidth);
            if (EditorRoot.Visible && !showPanel)
            {
                panelWidth = Math.Min(panelWidth, availableWidth * 0.45f);
                showPanel = true;
            }
            var listWidth = showPanel ? availableWidth - panelWidth - panelGap : availableWidth;
            var y = SearchPanel.Y + SearchPanel.Height + Config.Layout.ListTopGap;
            var height = Math.Max(1, WindowManager.Height - NavigationBarHeight - Config.Layout.ListBottomPadding - y);

            var listX = Config.Layout.HorizontalPadding + (showPanel ? panelWidth + panelGap : 0);
            if (Math.Abs(GameList.X - listX) >= 0.5f || Math.Abs(GameList.Y - y) >= 0.5f)
                GameList.Position = new ScalableVector2(listX, y);

            GameList.Resize(new ScalableVector2(listWidth, height));

            var panelX = Config.Layout.HorizontalPadding;
            if (Math.Abs(MatchInfoPanel.X - panelX) >= 0.5f || Math.Abs(MatchInfoPanel.Y - y) >= 0.5f)
                MatchInfoPanel.Position = new ScalableVector2(panelX, y);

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
