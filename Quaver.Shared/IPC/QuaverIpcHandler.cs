using System;
using System.IO;
using System.Linq;
using System.Net;
using Quaver.Server.Client.Helpers;
using Quaver.Server.Client.Objects.Twitch;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Graphics.Overlays.Hub;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.Maps;
using Quaver.Shared.Online.API.Mapsets;
using Quaver.Shared.Screens;
using Quaver.Shared.Screens.Download;
using Quaver.Shared.Screens.Edit;
using Quaver.Shared.Screens.Importing;
using Wobble;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Logging;

namespace Quaver.Shared.IPC
{
    public static class QuaverIpcHandler
    {
        private const string protocolUriStarter = "quaver://";
        private static readonly string[] importableFileExtensions =
        {
            ".qp",
            ".osz",
            ".sm",
            ".mcz",
            ".mc",
            ".qr",
            ".qs",
            ".mp3",
            ".ogg",
            ".db",
            ".zip",
            ".qpl"
        };

        /// <summary>
        ///     Handles messages from IPC
        /// </summary>
        /// <param name="message"></param>
        public static void HandleMessage(string message)
        {
            Logger.Important($"Received IPC Message: {message}", LogType.Runtime);

            if (message.StartsWith(protocolUriStarter, StringComparison.OrdinalIgnoreCase))
                HandleProtocolMessage(message.Substring(protocolUriStarter.Length));
            else if (IsImportableFileMessage(message))
            {
                // Quaver was launched with a file path, try to import it.
                MapsetImporter.ImportFile(message);
            }
            else
                Logger.Important($"Ignoring unsupported IPC Message: {message}", LogType.Runtime);
        }

        /// <summary>
        ///     Checks if a raw IPC message is an actual file Quaver knows how to import.
        /// </summary>
        /// <param name="message"></param>
        private static bool IsImportableFileMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return false;

            if (!File.Exists(message))
                return false;

            return importableFileExtensions.Contains(Path.GetExtension(message), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        ///     Handles a quaver:// message.
        ///     <param name="message">the IPC message with quaver:// stripped</param>
        /// </summary>
        public static void HandleProtocolMessage(string message)
        {
            if (message.StartsWith("editor/"))
                HandleEditorNoteHighlighting(message);
            else if (message.StartsWith("map/"))
                HandleMapSelection(message);
            else if (message.StartsWith("mapset/"))
                HandleMapsetSelection(message);
            else if (message.StartsWith("playlist/"))
                HandlePlaylistImport(message);
        }

        /// <summary>
        ///     Highlights notes within the editor
        /// </summary>
        /// <param name="message"></param>
        private static void HandleEditorNoteHighlighting(string message)
        {
            message = message.Replace("editor/", "");
            message = message.Replace("%7C", "|");

            var game = GameBase.Game as QuaverGame;
            var screen = game?.CurrentScreen as EditScreen;

            // Check for map id
            var mapIdEndIndex = message.IndexOf('/');
            if (mapIdEndIndex == -1)
            {
                // Format : quaver://editor/<selection>
                if (screen != null)
                    screen.GoToObjects(message);
                else
                    NotificationManager.Show(NotificationLevel.Warning, "You must be in the editor to use this function!");
                return;
            }

            // Format: quaver://editor/<map-id>/<selection>
            if (!int.TryParse(message.Substring(0, mapIdEndIndex), out var mapId))
            {
                NotificationManager.Show(NotificationLevel.Error, "The provided map id was not valid.");
                return;
            }

            var map = MapManager.FindMapFromOnlineId(mapId);
            if (map == null)
            {
                NotificationManager.Show(NotificationLevel.Warning, "This map must be downloaded before it can be opened in the editor.");
                return;
            }

            var selection = message.Length > mapIdEndIndex ? message.Substring(mapIdEndIndex + 1) : null;
            if (screen != null && mapId == screen.Map.MapId && selection != null)
            {
                screen.GoToObjects(selection);
                return;
            }

            MapManager.Selected.Value = map;
            game?.CurrentScreen?.Exit(() => new EditScreen(map, AudioEngine.LoadMapAudioTrack(map), initialSelection: selection!));
        }

        /// <summary>
        ///     Selects a map if already imported or downloads it from the server.
        /// </summary>
        /// <param name="message"></param>
        private static void HandleMapSelection(string message)
        {
            message = message.Replace("map/", "");

            if (!int.TryParse(message, out var id))
            {
                NotificationManager.Show(NotificationLevel.Error, $"The provided map id was not a valid number.");
                return;
            }

            var map = MapManager.FindMapFromOnlineId(id);

            if (SelectMapIfImported(map))
                return;

            if (!IsConnected())
                return;

            try
            {
                // Find mapset id & song name.
                var response = new APIRequestMapInformation(id).ExecuteRequest();

                if (response.Status == (int)HttpStatusCode.NotFound)
                {
                    NotificationManager.Show(NotificationLevel.Error, $"That map does not exist on the server.");
                    return;
                }

                if (response.Status != (int)HttpStatusCode.OK)
                    throw new Exception($"Failed map information `{id}` fetch with response: {response.Status}");

                DownloadMapAndImport(response.Map.MapsetId, response.Map.Artist, response.Map.Title, id);
            }
            catch (Exception e)
            {
                NotificationManager.Show(NotificationLevel.Error, $"An error occurred while fetching map information.");
                Logger.Error(e, LogType.Network);
            }
        }

        /// <summary>
        ///     Selects a mapset if already imported or downloads it from the server.
        /// </summary>
        /// <param name="message"></param>
        private static void HandleMapsetSelection(string message)
        {
            message = message.Replace("mapset/", "");

            if (!int.TryParse(message, out var id))
            {
                NotificationManager.Show(NotificationLevel.Error, $"The provided mapset id was not a valid number.");
                return;
            }

            var mapset = MapManager.Mapsets.Find(x => x.Maps.First().MapSetId == id);

            if (SelectMapIfImported(mapset?.Maps.First()!))
                return;

            if (!IsConnected())
                return;

            try
            {
                // Find mapset id & song name.
                var response = new APIRequestMapsetInformation(id).ExecuteRequest();

                if (response.Status == (int)HttpStatusCode.NotFound)
                {
                    NotificationManager.Show(NotificationLevel.Error, $"That mapset does not exist on the server.");
                    return;
                }

                if (response.Status != (int)HttpStatusCode.OK)
                    throw new Exception($"Failed mapset information `{id}` fetch with response: {response.Status}");

                DownloadMapAndImport(id, response.Mapset.Artist, response.Mapset.Title);
            }
            catch (Exception e)
            {
                NotificationManager.Show(NotificationLevel.Error, $"An error occurred while fetching mapset information.");
                Logger.Error(e, LogType.Network);
            }
        }

        /// <summary>
        ///     Imports an online playlist
        /// </summary>
        /// <param name="message"></param>
        private static void HandlePlaylistImport(string message)
        {
            message = message.Replace("playlist/", "");

            if (!int.TryParse(message, out var id))
            {
                NotificationManager.Show(NotificationLevel.Error, $"The provided playlist id was not a valid number.");
                return;
            }

            var playlist = PlaylistManager.ImportPlaylist(id);
            if (playlist == null)
                return;

            var game = GameBase.Game as QuaverGame;
            if (game?.CurrentScreen is Screens.V2.Selection.SelectionScreen v2Selection)
                v2Selection.FocusImportedPlaylist(playlist);
            else if (game?.CurrentScreen is Screens.Selection.SelectionScreen legacySelection)
                legacySelection.FocusImportedPlaylist(playlist);
            else
                PlaylistManager.SetPendingPlaylistToOpen(playlist);
        }

        /// <summary>
        ///     Checks if the user is connected to the server & alerts them if they're not.
        /// </summary>
        /// <returns></returns>
        private static bool IsConnected()
        {
            if (!OnlineManager.Connected)
            {
                NotificationManager.Show(NotificationLevel.Warning, $"You must be logged in to download maps!");
                return false;
            }

            return true;
        }

        /// <summary>
        ///     Returns if the user is allowed to select a map/import on specific screens
        /// </summary>
        /// <returns></returns>
        private static bool IsSelectionAllowedOnScreen()
        {
            var game = (QuaverGame)GameBase.Game;

            switch (game.CurrentScreen.Type)
            {
                case QuaverScreenType.Select:
                case QuaverScreenType.Menu:
                case QuaverScreenType.Lobby:
                case QuaverScreenType.Download:
                case QuaverScreenType.Music:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        ///     Selects a map if it is imported. Returns true if it was successfully selected.
        /// </summary>
        /// <param name="map"></param>
        /// <returns></returns>
        private static bool SelectMapIfImported(Map map)
        {
            if (map == null)
                return false;

            var game = (QuaverGame)GameBase.Game;

            if (!IsSelectionAllowedOnScreen())
            {
                NotificationManager.Show(NotificationLevel.Warning, $"Please finish what you're doing before selecting this map!");
                return false;
            }

            if (game.CurrentScreen.Type == QuaverScreenType.Select)
                MapManager.PlaySongRequest(new SongRequest(), map);
            else if (game.CurrentScreen.Type == QuaverScreenType.Menu && ConfigManager.UseNewScreens.Value)
            {
                MapManager.Selected.Value = map;
                game.CurrentScreen.Exit(() =>
                {
                    var screen = QuaverScreenFactory.CreateSelection();

                    if (screen.Type == QuaverScreenType.Select)
                        MapManager.PlaySongRequest(new SongRequest(), map);

                    return screen;
                });
            }
            else
            {
                MapManager.Selected.Value = map;
                AudioEngine.LoadCurrentTrack();
            }

            return true;
        }

        /// <summary>
        ///     Downloads a map from the server.
        /// </summary>
        /// <param name="mapsetId"></param>
        /// <param name="artist"></param>
        /// <param name="title"></param>
        /// <param name="selectMapId"></param>
        private static void DownloadMapAndImport(int mapsetId, string artist, string title, int? selectMapId = null)
        {
            var game = (QuaverGame)GameBase.Game;

            var dl = MapsetDownloadManager.Download(mapsetId, artist, title);
            MapsetDownloadManager.OpenOnlineHub();

            if (dl == null)
                return;

            // Automatically import if the user is still in song select after completion.
            dl.Status.ValueChanged += (o, e) =>
            {
                if (!IsSelectionAllowedOnScreen() || e.Value.Status != FileDownloaderStatus.Complete)
                    return;

                var dialog = DialogManager.Dialogs.Find(x => x is OnlineHubDialog) as OnlineHubDialog;
                dialog?.Close();

                game.CurrentScreen.Exit(() => QuaverScreenFactory.CreateImporting(null, true, false, selectMapId),
                    transitionMode: ScreenTransitionMode.CapturedBackdrop);
            };
        }
    }
}
