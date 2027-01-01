/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
*/

using System;
using System.Linq;
using Quaver.Server.Client.Objects;
using Quaver.Server.Client.Objects.Listening;
using Quaver.Shared.Audio;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Settings;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Multiplayer;
using Quaver.Shared.Screens.Options.Items.Custom;
using Wobble.Logging;
using Wobble.Screens;

namespace Quaver.Shared.Screens.Importing
{
    public class ImportingScreen : QuaverScreen
    {
        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override QuaverScreenType Type { get; } = QuaverScreenType.Importing;

        /// <summary>
        /// </summary>
        private MultiplayerScreen MultiplayerScreen { get; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public sealed override ScreenView View { get; protected set; }

        /// <summary>
        ///     The selected map when the screen was initialied
        /// </summary>
        private Map PreviouslySelectedMap { get; set; }

        /// <summary>
        ///     IF the screen was called when coming from select in a multiplayer game.
        ///     This will bring the user back to song select after importing
        /// </summary>
        private bool ComingFromSelect { get; set; }

        /// <summary>
        ///		Used to determine if the importing is a full sync of mapset.
        ///		Usually performed from F5 in select screen.
        ///	</summary>
        private bool FullSync { get; set; }

        /// <summary>
        ///     Selects a specific difficulty after importing, useful for song requests or IPC messages
        /// </summary>
        private int? SelectMapIdAfterImport { get; set; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <returns></returns>
        public override UserClientStatus GetClientStatus() => null!;

        /// <summary>
        /// </summary>
        public ImportingScreen(MultiplayerScreen multiplayerScreen = null!, bool fromSelect = false,
            bool fullSync = false, int? selectMapIdAfterImport = null)
        {
            ComingFromSelect = fromSelect;
            FullSync = fullSync;
            MultiplayerScreen = multiplayerScreen;
            SelectMapIdAfterImport = selectMapIdAfterImport;

            PreviouslySelectedMap = MapManager.Selected.Value;
            View = new ImportingScreenView(this);
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void OnFirstUpdate()
        {
            AudioEngine.Track?.Fade(100, 300);

            var view = View as ImportingScreenView;
            Action<ImportProgressEventArgs> reportProgress = progress => view?.SetProgress(progress);

            ThreadScheduler.Run(() =>
            {
                try
                {
                    ImportProgressEventArgs.Report(reportProgress, "Preparing Map Library", "Checking for modified maps, queued imports, and outdated difficulties", 0, 0, false);

                    var modifiedMapsOnly = !FullSync && SelectMapIdAfterImport == null && MapDatabaseCache.MapsToUpdate.Count != 0 && QuaverSettingsDatabaseCache.OutdatedMaps.Count == 0;

                    if (MapDatabaseCache.MapsToUpdate.Count != 0)
                        MapDatabaseCache.ForceUpdateMaps(true, reportProgress);

                    if (FullSync)
                        MapDatabaseCache.Load(true, reportProgress);

                    var recalculatedOutdatedMaps = QuaverSettingsDatabaseCache.OutdatedMaps.Count != 0;
                    if (recalculatedOutdatedMaps)
                        QuaverSettingsDatabaseCache.RecalculateDifficultiesForOutdatedMaps(reportProgress);

                    if (!modifiedMapsOnly || recalculatedOutdatedMaps || MapDatabaseCache.NeedsExternalMapReload ||
                        MapsetImporter.Queue.Count != 0)
                        MapsetImporter.ImportMapsetsInQueue(SelectMapIdAfterImport, reportProgress);
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                    NotificationManager.Show(NotificationLevel.Error, "An error occurred while importing maps.");

                    if (MapDatabaseCache.NeedsExternalMapReload)
                    {
                        Exit(() => QuaverScreenFactory.CreateMainMenu());
                        return;
                    }
                }

                OnImportCompletion(true, reportProgress);
            });

            base.OnFirstUpdate();
        }

        /// <summary>
        ///     Called after all maps have been imported to the database.
        /// </summary>
        private void OnImportCompletion(bool refreshMapsetStatuses = false, Action<ImportProgressEventArgs>? progress = null)
        {
            Logger.Important($"Map import has completed", LogType.Runtime);

            if (FullSync || refreshMapsetStatuses)
                OptionsItemUpdateRankedStatuses.Run(false);

            ImportProgressEventArgs.Report(progress, "Import Complete", "Returning to song select", 1, 1, false);

            if (OnlineManager.CurrentGame != null)
            {
                MapManager.Selected.Value = PreviouslySelectedMap;

                if (!ComingFromSelect)
                    PlaylistManager.ConsumePendingPlaylistToOpen();

                Exit(() =>
                {
                    if (ComingFromSelect)
                        return QuaverScreenFactory.CreateSelection();

                    return QuaverScreenFactory.CreateMultiplayerGame();
                });
            }
            else if (OnlineManager.ListeningParty != null)
            {
                PlaylistManager.ConsumePendingPlaylistToOpen();

                Exit(() =>
                {
                    AudioEngine.LoadCurrentTrack();
                    AudioEngine.Track.Play();

                    OnlineManager.UpdateListeningPartyState(ListeningPartyAction.ChangeSong);

                    return QuaverScreenFactory.CreateMusicPlayer();
                });
            }
            else if (OnlineManager.IsSpectatingSomeone)
            {
                // TODO: Whenever handling multiple spectatee's, this should be reworked, but it's fine for now
                var spectatee = OnlineManager.SpectatorClients.First();
                spectatee.Value.WatchUserImmediately();

                if (!Exiting)
                    Exit(() => QuaverScreenFactory.CreateSelection());
            }
            else
            {
                if (MapManager.Mapsets.Count == 0)
                {
                    PlaylistManager.ConsumePendingPlaylistToOpen();
                    Exit(() => QuaverScreenFactory.CreateMainMenu());
                }
                else
                    Exit(() => QuaverScreenFactory.CreateSelection());
            }
        }

    }
}
