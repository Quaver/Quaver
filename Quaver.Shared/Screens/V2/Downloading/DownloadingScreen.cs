using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Audio;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal sealed class DownloadingScreen : SkinV2Screen, IHasLeftPanel
    {
        public override QuaverScreenType Type { get; } = QuaverScreenType.Download;

        public Bindable<SelectContainerPanel> ActiveLeftPanel { get; set; } = new(SelectContainerPanel.Leaderboard);

        internal DownloadingSearchState SearchState { get; } = new DownloadingSearchState();

        internal DownloadingMapsetSearch MapsetSearch { get; }

        private DownloadingMapsetPreview Preview { get; } = new();

        private QuaverScreenType PreviousScreen { get; }

        protected override ISkinV2EditorHost SkinEditorHost => (DownloadingScreenView) View;

        public DownloadingScreen(QuaverScreenType previousScreen = QuaverScreenType.Menu)
        {
            PreviousScreen = previousScreen;
            MapsetSearch = new DownloadingMapsetSearch(SearchState);
            View = new DownloadingScreenView(this);
        }

        public override void OnFirstUpdate()
        {
            AudioEngine.Track?.Stop();
            GameBase.Game.GlobalUserInterface.Cursor.Show(1);
            GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;
            SkinManager.StartWatching();
            ScreenExiting += OnScreenExiting;
            MapsetSearch.Start();
            base.OnFirstUpdate();
        }

        public override void Update(GameTime gameTime)
        {
            if (!Exiting && !IsSkinEditorActive && DialogManager.Dialogs.Count == 0 &&
                KeyboardManager.IsUniqueKeyPress(Keys.Escape))
                ExitToPreviousScreen();

            MapsetSearch.Update(gameTime);
            Preview.Update();
            base.Update(gameTime);
        }

        public override void Destroy()
        {
            ScreenExiting -= OnScreenExiting;
            Preview.Dispose();
            MapsetSearch.Dispose();
            base.Destroy();
            SearchState.Dispose();
        }

        public override UserClientStatus GetClientStatus() =>
            new UserClientStatus(ClientStatus.InMenus, -1, "", 1, "", 0);

        internal void PreviewMapset(DownloadableMapset mapset) => Preview.Select(mapset?.Id ?? 0);

        internal (Wobble.Audio.Tracks.IAudioTrack? Track, bool Failed) GetPreviewTrackState(int mapsetId) =>
            Preview.GetTrackState(mapsetId);

        internal Wobble.Audio.Tracks.IAudioTrack? GetCurrentPreviewTrack() => Preview.GetCurrentTrack();

        internal void TogglePreviewPause() => Preview.TogglePause();

        internal bool SeekPreview(double normalizedPosition) => Preview.Seek(normalizedPosition);

        internal void ExitToPreviousScreen()
        {
            switch (PreviousScreen)
            {
                case QuaverScreenType.Select:
                    Exit(() => QuaverScreenFactory.CreateSelection());
                    break;
                case QuaverScreenType.Lobby:
                    Exit(() => OnlineManager.Connected
                        ? QuaverScreenFactory.CreateMultiplayerLobby()
                        : QuaverScreenFactory.CreateMainMenu());
                    break;
                case QuaverScreenType.Multiplayer:
                    Exit(() => OnlineManager.CurrentGame != null
                        ? QuaverScreenFactory.CreateMultiplayerGame()
                        : QuaverScreenFactory.CreateMainMenu());
                    break;
                case QuaverScreenType.Music:
                    Exit(() => QuaverScreenFactory.CreateMusicPlayer());
                    break;
                case QuaverScreenType.Theatre:
                    Exit(() => QuaverScreenFactory.CreateTheater());
                    break;
                default:
                    Exit(() => QuaverScreenFactory.CreateMainMenu());
                    break;
            }
        }

        private void OnScreenExiting(object? sender, ScreenExitingEventArgs args)
        {
            Preview.Stop();
            SkinManager.StopWatching();
        }
    }
}
