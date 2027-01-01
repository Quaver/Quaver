using System;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Server.Client.Objects;
using Quaver.Server.Client.Objects.Listening;
using Quaver.Shared.Audio;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Settings;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Options.Items.Custom;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble;
using Wobble.Logging;
using LegacyMultiplayerScreen = Quaver.Shared.Screens.Multiplayer.MultiplayerScreen;

namespace Quaver.Shared.Screens.V2.Importing
{
    /// <summary>
    ///     V2 mapset/library importing screen rendered over a captured backdrop of the previous screen.
    /// </summary>
    internal sealed class ImportingScreen : SkinV2Screen, ICapturedBackdropScreen
    {
        public override QuaverScreenType Type { get; } = QuaverScreenType.Importing;

        protected override ISkinV2EditorHost SkinEditorHost => (ImportingScreenView) View;

        protected override bool UsesNavigation => false;

        public bool SkipFadeInTransition => true;

        private LegacyMultiplayerScreen MultiplayerScreen { get; }

        private Map PreviouslySelectedMap { get; }

        private bool ComingFromSelect { get; }

        private bool FullSync { get; }

        private int? SelectMapIdAfterImport { get; }

        public ImportingScreen(LegacyMultiplayerScreen multiplayerScreen = null!, bool fromSelect = false,
            bool fullSync = false, int? selectMapIdAfterImport = null)
        {
            MultiplayerScreen = multiplayerScreen;
            ComingFromSelect = fromSelect;
            FullSync = fullSync;
            SelectMapIdAfterImport = selectMapIdAfterImport;
            PreviouslySelectedMap = MapManager.Selected.Value;

            View = new ImportingScreenView(this, GetInitialHeading());
        }

        public void SetCapturedBackdrop(RenderTarget2D backdrop) =>
            ((ImportingScreenView) View).SetCapturedBackdrop(backdrop);

        public override void OnFirstUpdate()
        {
            GameBase.Game.GlobalUserInterface.Cursor.Show(1);
            GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;
            AudioEngine.Track?.Fade(100, 300);

            var view = (ImportingScreenView) View;
            Action<ImportProgressEventArgs> reportProgress = progress => view.SetProgress(progress);

            ThreadScheduler.Run(() =>
            {
                var shouldSweepRankedStatuses = FullSync;

                try
                {
                    ImportProgressEventArgs.Report(reportProgress, "Preparing Map Library",
                        "Checking for modified maps, queued imports, and outdated difficulties", 0, 0, false);

                    var hasQueuedItems = MapsetImporter.HasQueuedItems;
                    var modifiedMapsOnly = !FullSync && SelectMapIdAfterImport == null &&
                                           MapDatabaseCache.MapsToUpdate.Count != 0 &&
                                           QuaverSettingsDatabaseCache.OutdatedMaps.Count == 0 &&
                                           !hasQueuedItems;

                    if (MapDatabaseCache.MapsToUpdate.Count != 0)
                        MapDatabaseCache.ForceUpdateMaps(true, reportProgress);

                    if (FullSync)
                        MapDatabaseCache.Load(true, reportProgress);

                    var recalculatedOutdatedMaps = QuaverSettingsDatabaseCache.OutdatedMaps.Count != 0;
                    if (recalculatedOutdatedMaps)
                    {
                        shouldSweepRankedStatuses = true;
                        QuaverSettingsDatabaseCache.RecalculateDifficultiesForOutdatedMaps(reportProgress);
                    }

                    if (!modifiedMapsOnly || recalculatedOutdatedMaps || MapDatabaseCache.NeedsExternalMapReload ||
                        MapsetImporter.HasQueuedItems)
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

                OnImportCompletion(shouldSweepRankedStatuses, reportProgress);
            });

            base.OnFirstUpdate();
        }

        public override UserClientStatus GetClientStatus() => null!;

        private string GetInitialHeading()
        {
            if (FullSync)
                return "REFRESHING MAP LIBRARY";

            if (MapDatabaseCache.MapsToUpdate.Count != 0 && !MapsetImporter.HasQueuedItems &&
                QuaverSettingsDatabaseCache.OutdatedMaps.Count == 0)
                return "UPDATING MODIFIED MAPS";

            if (QuaverSettingsDatabaseCache.OutdatedMaps.Count != 0 && !MapsetImporter.HasQueuedItems)
                return "RECALCULATING DIFFICULTIES";

            return "IMPORTING MAPSETS";
        }

        private void OnImportCompletion(bool refreshMapsetStatuses, Action<ImportProgressEventArgs> progress)
        {
            Logger.Important("Map import has completed", LogType.Runtime);

            if (refreshMapsetStatuses)
                OptionsItemUpdateRankedStatuses.Run(false);

            ImportProgressEventArgs.Report(progress, "Import Complete", GetCompletionDestinationText(), 1, 1, false);

            if (OnlineManager.CurrentGame != null)
            {
                MapManager.Selected.Value = PreviouslySelectedMap;

                if (!ComingFromSelect)
                    PlaylistManager.ConsumePendingPlaylistToOpen();

                Exit(() => ComingFromSelect
                    ? QuaverScreenFactory.CreateSelection()
                    : QuaverScreenFactory.CreateMultiplayerGame());
            }
            else if (OnlineManager.ListeningParty != null)
            {
                PlaylistManager.ConsumePendingPlaylistToOpen();

                Exit(() =>
                {
                    AudioEngine.LoadCurrentTrack();
                    AudioEngine.Track?.Play();

                    OnlineManager.UpdateListeningPartyState(ListeningPartyAction.ChangeSong);

                    return QuaverScreenFactory.CreateMusicPlayer();
                });
            }
            else if (OnlineManager.IsSpectatingSomeone)
            {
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

        private string GetCompletionDestinationText()
        {
            if (OnlineManager.CurrentGame != null)
                return ComingFromSelect ? "Returning to song select" : "Returning to multiplayer";

            if (OnlineManager.ListeningParty != null)
                return "Returning to music player";

            if (OnlineManager.IsSpectatingSomeone)
                return "Returning to spectating";

            return MapManager.Mapsets.Count == 0 ? "Returning to main menu" : "Returning to song select";
        }
    }
}
