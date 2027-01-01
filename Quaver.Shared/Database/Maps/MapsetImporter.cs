/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
*/

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Quaver.API.Enums;
using Newtonsoft.Json;
using Quaver.API.Helpers;
using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Difficulty.Rulesets.Keys;
using Quaver.API.Replays;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Converters.Malody;
using Quaver.Shared.Converters.Osu;
using Quaver.Shared.Converters.StepMania;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.Offsets;
using Quaver.Shared.Online.API.Ranked;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens;
using Quaver.Shared.Screens.Edit;
using Quaver.Shared.Screens.Importing;
using Quaver.Shared.Screens.Multi;
using Quaver.Shared.Screens.Results;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning;
using SharpCompress.Archives;
using SharpCompress.Common;
using Wobble;
using Wobble.Logging;
using YamlDotNet.Serialization;

namespace Quaver.Shared.Database.Maps
{
    public static class MapsetImporter
    {
        /// <summary>
        ///     List of file paths that are ready to be imported to the game.
        /// </summary>
        public static List<string> Queue { get; } = new List<string>();

        /// <summary>
        ///     Invoked when a map gets initialized for importing
        /// </summary>
        public static event EventHandler<ImportingMapsetEventArgs>? ImportingMapset;

        /// <summary>
        /// Watches the songs directory for any changes.
        /// </summary>
        internal static void WatchForChanges()
        {
            // Watch the song's directory for changes.
            var watcher = new FileSystemWatcher(ConfigManager.SongDirectory.Value)
            {
                NotifyFilter = NotifyFilters.LastAccess | NotifyFilters.LastWrite |
                               NotifyFilters.FileName | NotifyFilters.DirectoryName,
                EnableRaisingEvents = true
            };

            watcher.Changed += OnDirectoryChange;
            watcher.Created += OnDirectoryChange;
            watcher.Deleted += OnDirectoryChange;
            watcher.Renamed += OnDirectoryChange;
        }

        /// <summary>
        /// If there were any changes in the directory, we'll make sure to set a flag that the maps
        /// need to be reprocessed later on.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="e"></param>
        private static void OnDirectoryChange(object source, FileSystemEventArgs e)
        {
        }

        /// <summary>
        ///     Allows files to be dropped into the window.
        /// </summary>
        internal static void OnFileDropped(object? sender, string e)
        {
            if (SkinEditorController.PreviewActive)
                return;

            ImportFile(e);
        }

        /// <summary>
        ///     Starts importing of queued Maps.
        /// </summary>
        private static void PostMapQueue()
        {
            var game = GameBase.Game as QuaverGame;
            var screen = game!.CurrentScreen;

            if (screen.Exiting)
                return;

            if (screen.Type == QuaverScreenType.Select)
            {
                if (OnlineManager.CurrentGame != null)
                {
                    screen.Exit(() => QuaverScreenFactory.CreateImporting(null, true),
                        transitionMode: ScreenTransitionMode.CapturedBackdrop);
                    return;
                }

                screen.Exit(() => QuaverScreenFactory.CreateImporting(),
                    transitionMode: ScreenTransitionMode.CapturedBackdrop);
                return;
            }

            if (screen.Type == QuaverScreenType.Music)
            {
                screen.Exit(() => QuaverScreenFactory.CreateImporting(),
                    transitionMode: ScreenTransitionMode.CapturedBackdrop);
                return;
            }

            if (screen.Type == QuaverScreenType.Multiplayer)
            {
                if (screen is IMultiplayerGameScreenState multi)
                    multi.DontLeaveGameUponScreenSwitch = true;

                screen.Exit(() => QuaverScreenFactory.CreateImporting(),
                    transitionMode: ScreenTransitionMode.CapturedBackdrop);
            }
        }

        /// <summary>
        ///     Simply returns true if the file given matches a map type which can be imported. False otherwise.
        /// </summary>
        /// <param name="path">Path to file</param>
        private static bool AcceptedMapType(string path)
        {
            return path.EndsWith(".qp") || path.EndsWith(".osz") || path.EndsWith(".sm") || path.EndsWith(".mcz") || path.EndsWith(".mc");
        }

        /// <summary>
        ///     Adds a path to <see cref="Queue"/> in a thread-safe manner.
        /// </summary>
        /// <param name="path"></param>
        internal static void Enqueue(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            lock (Queue)
                Queue.Add(path);
        }

        /// <summary>
        ///     Returns whether <see cref="Queue"/> currently has pending items.
        /// </summary>
        internal static bool HasQueuedItems
        {
            get
            {
                lock (Queue)
                    return Queue.Count > 0;
            }
        }

        /// <summary>
        ///     Atomically drains and returns all currently queued paths.
        /// </summary>
        private static List<string> DrainQueue()
        {
            lock (Queue)
            {
                var snapshot = Queue.ToList();
                Queue.Clear();
                return snapshot;
            }
        }

        /// <summary>
        ///     Adds the map dragged into the window to be scheduled to import
        /// </summary>
        /// <param name="path"></param>
        /// <param name="silent"></param>
        /// <param name="triggerImport"></param>
        private static void AddMapImportToQueue(string path, bool silent = false, bool triggerImport = true)
        {
            lock (Queue)
            {
                // Only one .mc file under the same directory should be imported
                // since .mc import
                if (Path.GetExtension(path) == ".mc")
                {
                    foreach (var scheduledPath in Queue)
                    {
                        if (Path.GetDirectoryName(scheduledPath) == Path.GetDirectoryName(path))
                            return;
                    }
                }

                Queue.Add(path);
            }

            if (!silent)
                NotificationManager.Show(NotificationLevel.Info, $"Scheduled {Path.GetFileName(path)} to be imported!");

            if (triggerImport)
                PostMapQueue();
        }

        /// <summary>
        ///     Tries to import the given file, be it a map, a replay, a skin, etc.
        ///     <param name="path">path to the file to import</param>
        /// </summary>
        public static void ImportFile(string path, bool silent = false)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            // A dropped folder can have a file extension, including .zip or .qp.
            if (Directory.Exists(path))
            {
                QueueDirectoryMaps(path, silent);
                PostMapQueue();
                return;
            }

            var game = GameBase.Game as QuaverGame;
            var screen = game!.CurrentScreen;

            // Mapset files
            if (AcceptedMapType(path))
            {
                AddMapImportToQueue(path, silent);
            }
            // Quaver Replay
            else if (path.EndsWith(".qr"))
            {
                try
                {
                    switch (screen.Type)
                    {
                        case QuaverScreenType.Menu:
                        case QuaverScreenType.Results:
                        case QuaverScreenType.Select:
                            break;
                        // Replay imports are handled by the screen itself
                        case QuaverScreenType.Theatre:
                            return;
                        default:
                            NotificationManager.Show(NotificationLevel.Error, "Please exit this screen before loading a replay");
                            return;
                    }

                    var replay = new Replay(path);

                    // Find the map associated with the replay.
                    var mapset = MapManager.Mapsets.Find(x => x.Maps.Any(y => y.Md5Checksum == replay.MapMd5));

                    if (mapset == null)
                    {
                        NotificationManager.Show(NotificationLevel.Error, "You do not have the map associated with this replay.");
                        return;
                    }

                    var map = mapset.Maps.Find(x => x.Md5Checksum == replay.MapMd5);

                    if (map == null)
                    {
                        NotificationManager.Show(NotificationLevel.Error, "You do not have the map associated with this replay.");
                        return;
                    }

                    MapManager.Selected.Value = map;

                    BackgroundHelper.Load(map);
                    AudioEngine.LoadCurrentTrack();
                    AudioEngine.Track?.Play();

                    screen.Exit(() => QuaverScreenFactory.CreateResults(MapManager.Selected.Value, replay));
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, LogType.Runtime);
                    NotificationManager.Show(NotificationLevel.Error, "Error reading replay file.");
                }
                // Skins
            }
            else if (path.EndsWith(".qs"))
            {
                switch (screen.Type)
                {
                    case QuaverScreenType.Menu:
                    case QuaverScreenType.Results:
                    case QuaverScreenType.Select:
                        SkinManager.Import(path);
                        break;
                    default:
                        NotificationManager.Show(NotificationLevel.Error, "Please exit this screen before importing a skin");
                        return;
                }
            }
            else if (path.EndsWith(".mp3") || path.EndsWith(".ogg"))
            {
                switch (screen.Type)
                {
                    case QuaverScreenType.Menu:
                    case QuaverScreenType.Select:
                        EditScreen.CreateNewMapset(path);
                        break;
                    case QuaverScreenType.Editor:
                        break;
                    default:
                        NotificationManager.Show(NotificationLevel.Error, "Please finish what you are doing before creating a new mapset!");
                        return;
                }
            }
            // Other-game database files
            else if (path.EndsWith(".db"))
            {
                var loadedDb = false;

                if (path.Contains("osu!.db"))
                {
                    ConfigManager.OsuDbPath.Value = path;
                    loadedDb = true;
                }

                if (path.Contains("cache.db"))
                {
                    ConfigManager.EtternaDbPath.Value = path;
                    loadedDb = true;
                }

                if (!loadedDb)
                {
                    NotificationManager.Show(NotificationLevel.Warning, $"Unable to detect supported .db file.");
                    return;
                }

                ConfigManager.AutoLoadOsuBeatmaps.Value = true;
                NotificationManager.Show(NotificationLevel.Success, $"Successfully set the path for your .db file");
            }
            // Archive with maps (batch import)
            else if (path.EndsWith(".zip") || path.EndsWith(".qpl"))
            {
                Enqueue(path);

                if (!silent)
                    NotificationManager.Show(NotificationLevel.Info, $"Scheduled {Path.GetFileName(path)} to be imported!");

                PostMapQueue();
            }
        }

        private static void QueueDirectoryMaps(string directoryPath, bool silent)
        {
            var files = Directory.GetFiles(directoryPath);
            var dirs = Directory.GetDirectories(directoryPath);

            foreach (var subPath in files)
            {
                if (AcceptedMapType(subPath))
                    AddMapImportToQueue(subPath, silent, false);
            }

            foreach (var subDir in dirs)
                QueueDirectoryMaps(subDir, silent);
        }

        private static void CollectExtractedMaps(string directoryPath, List<string> mapFiles)
        {
            foreach (var subPath in Directory.GetFiles(directoryPath))
            {
                if (!AcceptedMapType(subPath))
                    continue;

                if (Path.GetExtension(subPath) == ".mc" &&
                    mapFiles.Any(existing => Path.GetDirectoryName(existing) == Path.GetDirectoryName(subPath)))
                    continue;

                mapFiles.Add(subPath);
            }

            foreach (var subDir in Directory.GetDirectories(directoryPath))
                CollectExtractedMaps(subDir, mapFiles);
        }

        /// <summary>
        ///     Goes through all the mapsets in the queue and imports them.
        /// </summary>
        public static void ImportMapsetsInQueue(int? selectMapIdAfterImport = null, Action<ImportProgressEventArgs>? progress = null)
        {
            Map? selectedMap = null;

            if (MapManager.Selected.Value != null)
                selectedMap = MapManager.Selected.Value;

            var importedMaps = new ConcurrentBag<Map>();
            var tempFolders = new List<string>();
            var playlistsMetadata = new List<string>();
            int? lastImportedPlaylistId = null;
            var extractCounter = 0;

            MapsetInfoRetriever.InfoUpdateEnabled = false;

            try
            {
                while (true)
                {
                    var batch = DrainQueue();
                    if (batch.Count == 0)
                        break;

                    var batchMapFiles = new List<string>();
                    var batchArchives = new List<string>();

                    foreach (var item in batch)
                    {
                        // Only directories created during extraction belong in tempFolders.
                        if (Directory.Exists(item))
                            continue;

                        if (item.EndsWith("metadata.json", StringComparison.OrdinalIgnoreCase))
                        {
                            playlistsMetadata.Add(item);
                            continue;
                        }

                        if (item.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                            item.EndsWith(".qpl", StringComparison.OrdinalIgnoreCase))
                        {
                            batchArchives.Add(item);
                            continue;
                        }

                        batchMapFiles.Add(item);
                    }

                    if (batchArchives.Count > 0)
                    {
                        ImportProgressEventArgs.Report(progress, "Extracting Archives",
                            $"Extracting {batchArchives.Count} archive{(batchArchives.Count == 1 ? "" : "s")}",
                            0, batchArchives.Count, false);

                        for (var i = 0; i < batchArchives.Count; i++)
                        {
                            var archivePath = batchArchives[i];
                            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            var uniqueId = Interlocked.Increment(ref extractCounter);
                            var tempFolder = $@"{ConfigManager.TempDirectory}/{Path.GetFileNameWithoutExtension(archivePath)} - {timestamp}-{uniqueId}";

                            try
                            {
                                using (var archive = ZipFile.OpenRead(archivePath))
                                    archive.ExtractToDirectory(tempFolder);

                                CollectExtractedMaps(tempFolder, batchMapFiles);

                                var metadataFiles = Directory.GetFiles(tempFolder, "metadata.json", SearchOption.AllDirectories);
                                if (metadataFiles.Length > 0)
                                    playlistsMetadata.AddRange(metadataFiles);
                                else if (archivePath.EndsWith(".qpl", StringComparison.OrdinalIgnoreCase))
                                    Logger.Log($"metadata not found for playlist {Path.GetFileName(archivePath)}", LogLevel.Important, LogType.Runtime);

                                tempFolders.Add(tempFolder);

                                if (ConfigManager.DeleteOriginalFileAfterImport.Value)
                                    File.Delete(archivePath);
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, LogType.Runtime);
                                NotificationManager.Show(NotificationLevel.Error, $"Failed to import archive: {Path.GetFileName(archivePath)}");

                                try
                                {
                                    if (Directory.Exists(tempFolder))
                                        Directory.Delete(tempFolder, true);
                                }
                                catch (Exception cleanupEx)
                                {
                                    Logger.Error(cleanupEx, LogType.Runtime);
                                }
                            }
                            finally
                            {
                                ImportProgressEventArgs.Report(progress, "Extracting Archives",
                                    $"Extracted: {Path.GetFileName(archivePath)}", i + 1, batchArchives.Count, false);
                            }
                        }
                    }

                    if (batchMapFiles.Count > 0)
                    {
                        var completedMapsets = 0;
                        ImportProgressEventArgs.Report(progress, "Importing Queued Mapsets",
                            $"Importing {batchMapFiles.Count} queued mapset{(batchMapFiles.Count == 1 ? "" : "s")}",
                            0, batchMapFiles.Count, false);

                        Parallel.For(0, batchMapFiles.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
                        {
                            var file = batchMapFiles[i];
                            var extension = Path.GetExtension(file);
                            var success = false;
                            string? importedBackgroundPath = null;
                            // Use directory of .sm files, because during scheduled bulk import, there can be multiple files named file.sm, for example
                            var isPartOfMapset = extension == ".sm";
                            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            var uniqueId = Interlocked.Increment(ref extractCounter);

                            var folderName = isPartOfMapset
                                ? Path.GetFileName(Path.GetDirectoryName(file))
                                : Path.GetFileNameWithoutExtension(file);
                            folderName = folderName!.Substring(0, Math.Min(folderName.Length, 100));

                            var extractDirectory = $@"{ConfigManager.SongDirectory}/{folderName} - {timestamp}-{uniqueId}/";

                            try
                            {
                                // If we are importing map files, not zipped mapsets, we should never delete them
                                var deleteOriginalFile = false;
                                if (file.EndsWith(".qp"))
                                {
                                    ExtractQuaverMapset(file, extractDirectory);
                                    deleteOriginalFile = true;
                                }
                                else if (file.EndsWith(".osz"))
                                {
                                    Osu.ConvertOsz(file, extractDirectory);
                                    deleteOriginalFile = true;
                                }
                                else if (file.EndsWith(".sm"))
                                    Stepmania.ConvertFile(file, extractDirectory);
                                else if (file.EndsWith(".mc"))
                                    Malody.ExtractFile(file, extractDirectory);
                                else if (file.EndsWith(".mcz"))
                                {
                                    Malody.ExtractZip(file, extractDirectory);
                                    deleteOriginalFile = true;
                                }

                                // Delete if the player has the option Delete Original File After Import on
                                // and the file to delete is a mapset, not a map file
                                // If we are importing a mapset downloaded from in-game downloader,
                                // We should delete it no matter what
                                if ((deleteOriginalFile && ConfigManager.DeleteOriginalFileAfterImport.Value)
                                    || file.IsSubDirectoryOf(ConfigManager.DataDirectory.Value))
                                    File.Delete(file);

                                var imported = InsertAndUpdateSelectedMap(extractDirectory, importedMaps);
                                if (imported != null)
                                {
                                    selectedMap = imported;
                                    importedBackgroundPath = GetPreviewBackgroundPath(imported);
                                }

                                Logger.Important($"Successfully imported {file}", LogType.Runtime);

                                success = true;
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, LogType.Runtime);
                                NotificationManager.Show(NotificationLevel.Error, $"Failed to import file: {Path.GetFileName(file)}");
                            }
                            finally
                            {
                                var completed = Interlocked.Increment(ref completedMapsets);
                                if (success)
                                    ImportingMapset?.Invoke(typeof(MapsetImporter), new ImportingMapsetEventArgs(batchMapFiles, Path.GetFileName(file), completed - 1));

                                var result = success ? "Imported" : "Failed to import";
                                ImportProgressEventArgs.Report(progress, "Importing Queued Mapsets", $"{result}: {Path.GetFileName(file)}", completed, batchMapFiles.Count, false, importedBackgroundPath);
                            }
                        });
                    }
                }

                // Import playlists sequentially to avoid concurrent mutation of PlaylistManager.Playlists
                if (playlistsMetadata.Count > 0)
                {
                    var importedPlaylist = new List<Playlist>();
                    ImportProgressEventArgs.Report(progress, "Importing Playlists",
                        $"Importing {playlistsMetadata.Count} playlist{(playlistsMetadata.Count == 1 ? "" : "s")}",
                        0, playlistsMetadata.Count, false);

                    for (var i = 0; i < playlistsMetadata.Count; i++)
                    {
                        var metadata = playlistsMetadata[i];

                        try
                        {
                            var json = JsonConvert.DeserializeObject<Playlist.PlaylistExportMetadata>(File.ReadAllText(metadata));
                            if (json == null || (json.OnlineMapPoolId <= -1 && (string.IsNullOrWhiteSpace(json.Name) || json.Maps == null)))
                                continue;

                            json.Description ??= string.Empty;
                            json.Creator ??= string.Empty;
                            json.Maps ??= new List<string>();

                            var onlineMapPoolId = json.OnlineMapPoolId;
                            if (onlineMapPoolId > -1)
                            {
                                var onlinePlaylist = PlaylistManager.ImportPlaylist(onlineMapPoolId);
                                if (onlinePlaylist != null)
                                    lastImportedPlaylistId = onlinePlaylist.Id;
                                continue;
                            }

                            var isNewPlaylist = false;
                            var playlist = PlaylistManager.Playlists.Find(p =>
                                p.Name == json.Name &&
                                (p.Description ?? string.Empty) == json.Description &&
                                (p.Creator ?? string.Empty) == json.Creator);
                            if (playlist == null)
                            {
                                isNewPlaylist = true;
                                playlist = new Playlist()
                                {
                                    Name = json.Name,
                                    Description = json.Description,
                                    Creator = json.Creator,
                                    OnlineMapPoolId = onlineMapPoolId,
                                    OnlineMapPoolCreatorId = json.OnlineMapPoolCreatorId
                                };
                            }
                            else
                            {
                                // Update playlist content to match metadata's content
                                playlist.Maps.Where(m => !json.Maps.Contains(m.Md5Checksum)).ToList().ForEach(m =>
                                {
                                    PlaylistManager.RemoveMapFromPlaylist(playlist, m);
                                });
                            }

                            foreach (var map in json.Maps)
                            {
                                if (playlist.Maps.Find(m => m.Md5Checksum == map) != null)
                                    continue;

                                playlist.Maps.Add(new Map { Md5Checksum = map });
                            }

                            // Check if current playlist hasn't already been imported during this import
                            if (importedPlaylist.Contains(playlist))
                            {
                                Logger.Important($"Playlist {playlist.Name} has already been imported, skipping...", LogType.Runtime);
                                continue;
                            }

                            if (isNewPlaylist)
                                PlaylistManager.AddPlaylist(playlist);

                            playlist.Maps.ForEach(x => PlaylistManager.AddMapToPlaylist(playlist, x));
                            importedPlaylist.Add(playlist);
                            lastImportedPlaylistId = playlist.Id;
                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, LogType.Runtime);
                            NotificationManager.Show(NotificationLevel.Error, $"Failed to import playlist");
                        }
                        finally
                        {
                            ImportProgressEventArgs.Report(progress, "Importing Playlists", $"Importing playlist metadata", i + 1, playlistsMetadata.Count, false);
                        }
                    }
                }

                var importedMapsList = importedMaps.ToList();
                var importOnlineInfo = OnlineManager.Connected && importedMapsList.Any(x => x.MapId != -1)
                    ? FetchImportOnlineInfo(progress)
                    : new ImportOnlineInfo();

                ApplyImportOnlineInfo(importedMapsList, importOnlineInfo, progress);

                // Delete temp folders
                if (tempFolders.Count > 0)
                {
                    ImportProgressEventArgs.Report(progress, "Cleaning Up Imported Files",
                        $"Removing {tempFolders.Count} temporary import folder{(tempFolders.Count == 1 ? "" : "s")}",
                        0, tempFolders.Count, false);

                    for (var i = 0; i < tempFolders.Count; i++)
                    {
                        try
                        {
                            if (Directory.Exists(tempFolders[i]))
                                Directory.Delete(tempFolders[i], true);
                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, LogType.Runtime);
                        }

                        ImportProgressEventArgs.Report(progress, "Cleaning Up Imported Files", $"Removed {Path.GetFileName(tempFolders[i])}", i + 1, tempFolders.Count, false);
                    }
                }

                ImportProgressEventArgs.Report(progress, "Finalizing Imported Maps", "Ordering mapsets and loading playlists", 0, 0, false);
                MapDatabaseCache.OrderAndSetMapsets(playlistsMetadata.Count == 0);
            }
            finally
            {
                MapsetInfoRetriever.InfoUpdateEnabled = true;
            }

            if (MapManager.Mapsets.Count == 0)
                return;

            var importedTargetPlaylist = lastImportedPlaylistId.HasValue
                ? PlaylistManager.Playlists.Find(p => p.Id == lastImportedPlaylistId.Value)
                : null;

            // If specific map id was given, select that one.
            if (selectMapIdAfterImport != null)
            {
                var map = MapManager.FindMapFromOnlineId(selectMapIdAfterImport.Value);

                if (map != null)
                {
                    MapManager.Selected.Value = map;
                    return;
                }
            }

            if (importedTargetPlaylist != null)
            {
                PlaylistManager.Selected.Value = importedTargetPlaylist;
                PlaylistManager.SetPendingPlaylistToOpen(importedTargetPlaylist);

                if (importedTargetPlaylist.Maps.Count > 0)
                {
                    MapManager.Selected.Value =
                        importedTargetPlaylist.Maps.Find(y => y.Md5Checksum == selectedMap?.Md5Checksum)
                        ?? importedTargetPlaylist.Maps[0];
                    return;
                }
            }

            var mapset = MapManager.Mapsets.Find(x => x.Maps.Any(y => y.Md5Checksum == selectedMap?.Md5Checksum));

            if (mapset == null)
            {
                mapset = MapManager.Mapsets.First();
                MapManager.SelectMapFromMapset(mapset);
            }
            else
                MapManager.Selected.Value = mapset.Maps.Find(x => x.Md5Checksum == selectedMap?.Md5Checksum)!;
        }

        /// <summary>
        ///     Fetches online map info that can be applied in bulk to imported maps.
        /// </summary>
        /// <param name="progress"></param>
        private static ImportOnlineInfo FetchImportOnlineInfo(Action<ImportProgressEventArgs>? progress = null)
        {
            var info = new ImportOnlineInfo();

            if (!OnlineManager.Connected)
                return info;

            ImportProgressEventArgs.Report(progress, "Checking Online Map Info", "Retrieving ranked statuses and online offsets", 0, 2, false);

            try
            {
                var rankedResponse = new APIRequestRankedMapsets().ExecuteRequest();

                if (rankedResponse?.Mapsets != null)
                {
                    info.RankedMapsets = rankedResponse.Mapsets.ToHashSet();
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }

            ImportProgressEventArgs.Report(progress, "Checking Online Map Info", "Retrieved ranked statuses", 1, 2, false);

            try
            {
                var offsetResponse = new APIRequestOnlineOffsets().ExecuteRequest();

                if (offsetResponse?.Maps != null)
                {
                    foreach (var map in offsetResponse.Maps)
                        info.OnlineOffsets[map.Id] = map.Offset;
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }

            ImportProgressEventArgs.Report(progress, "Checking Online Map Info", "Retrieved online offsets", 2, 2, false);

            info.IsRetrieved = true;
            return info;
        }

        /// <summary>
        ///     Applies online info retrieved during import to handled maps
        /// </summary>
        /// <param name="importedMaps"></param>
        /// <param name="onlineInfo"></param>
        /// <param name="progress"></param>
        private static void ApplyImportOnlineInfo(List<Map> importedMaps, ImportOnlineInfo onlineInfo, Action<ImportProgressEventArgs>? progress = null)
        {
            importedMaps = importedMaps.FindAll(x => x.MapId != -1);

            if (importedMaps.Count == 0 || (!onlineInfo.IsRetrieved && onlineInfo.OnlineOffsets.Count == 0))
                return;

            ImportProgressEventArgs.Report(progress, "Updating Imported Map Info", $"Updating {importedMaps.Count} imported maps", 0, importedMaps.Count, false);

            for (var i = 0; i < importedMaps.Count; i++)
            {
                var map = importedMaps[i];
                var updated = false;

                if (onlineInfo.IsRetrieved)
                {
                    var rankedStatus = onlineInfo.RankedMapsets.Contains(map.MapSetId) ? RankedStatus.Ranked : RankedStatus.Unranked;

                    if (map.RankedStatus != rankedStatus)
                    {
                        map.RankedStatus = rankedStatus;
                        updated = true;
                    }
                }

                if (onlineInfo.OnlineOffsets.TryGetValue(map.MapId, out var onlineOffset) && map.OnlineOffset != onlineOffset)
                {
                    map.OnlineOffset = onlineOffset;
                    updated = true;
                }

                if (updated)
                    MapDatabaseCache.UpdateMap(map);

                ImportProgressEventArgs.Report(progress, "Updating Imported Map Info", $"Updated {map.Artist} - {map.Title} [{map.DifficultyName}]", i + 1, importedMaps.Count, true, GetPreviewBackgroundPath(map));
            }
        }

        /// <summary>
        ///     Returns the map's background file path if it exists on disk without triggering expensive external parsing.
        /// </summary>
        internal static string? GetPreviewBackgroundPath(Map? map)
        {
            if (map == null || string.IsNullOrWhiteSpace(map.BackgroundPath))
                return null;

            if (map.Game == MapGame.Osu)
                return null;

            var path = MapManager.GetBackgroundPath(map);
            return !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? path : null;
        }

        /// <summary>
        ///     Responsible for extracting the files from the .qp
        /// </summary>
        /// <param name="fileName"></param>
        /// <param name="extractPath"></param>
        private static void ExtractQuaverMapset(string fileName, string extractPath)
        {
            var options = new ExtractionOptions { ExtractFullPath = true, Overwrite = true };

            using (var archive = ArchiveFactory.Open(fileName))
            {
                foreach (var entry in archive.Entries)
                {
                    if (entry.IsDirectory)
                        continue;

                    try
                    {
                        entry.WriteToDirectory(extractPath, options);
                    }
                    catch (Exception e)
                    {
                        var path = entry.Key;
                        Logger.Warning($"Entry `{path}` failed to extract: {e}", LogType.Runtime);

                        if (Path.GetExtension(path) != ".qua" || Path.GetDirectoryName(path) != "")
                        {
                            // Can't try a different name for other files as they are referenced by name.
                            throw;
                        }

                        path = Path.Join(extractPath, CryptoHelper.StringToMd5(path) + ".qua");
                        Logger.Warning($"Trying with a different file name: {path}...", LogType.Runtime);

                        try
                        {
                            entry.WriteToFile(path, options);
                        }
                        catch (Exception e2)
                        {
                            Logger.Warning($"Entry `{path}` failed to extract: {e2}", LogType.Runtime);

                            // Oh well.
                            throw;
                        }
                    }
                }
            }
        }

        /// <summary>
        ///     Inserts an entire extracted directory of maps to the DB
        /// </summary>
        /// <param name="extractDirectory"></param>
        private static Map InsertAndUpdateSelectedMap(string extractDirectory, ConcurrentBag<Map> importedMaps)
        {
            // Go through each file in the directory and import it into the database.
            var quaFiles = Directory.GetFiles(extractDirectory, "*.qua", SearchOption.AllDirectories).ToList();
            Map lastImported = null!;

            try
            {
                foreach (var quaFile in quaFiles)
                {
                    var map = Map.FromQua(Qua.Parse(quaFile), quaFile);
                    map.DifficultyProcessorVersion = DifficultyProcessorKeys.Version;

                    map.CalculateDifficulties();
                    map.Id = MapDatabaseCache.InsertMap(map);

                    if (map.Id != -1)
                        importedMaps.Add(map);

                    lastImported = map;
                }
            }
            catch (QuaVersionException e)
            {
                Logger.Error(e, LogType.Runtime);
                NotificationManager.Show(NotificationLevel.Error, e.Message);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                NotificationManager.Show(NotificationLevel.Error, "Error loading map, check runtime.log for details.");
            }

            return lastImported;
        }

        private class ImportOnlineInfo
        {
            public bool IsRetrieved { get; set; }

            public HashSet<int> RankedMapsets { get; set; } = new HashSet<int>();

            public Dictionary<int, int> OnlineOffsets { get; } = new Dictionary<int, int>();
        }
    }
}
