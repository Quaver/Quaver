/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.API.Replays;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Modifiers.Mods;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Gameplay;
using Quaver.Shared.Screens.Multi;
using Wobble;
using Wobble.Audio;
using Wobble.Audio.Tracks;
using Wobble.Logging;
using Wobble.Scheduling;
using Wobble.Screens;

namespace Quaver.Shared.Screens.Loading
{
    public class MapLoadingScreen : QuaverScreen
    {
        private static TaskHandler<StreamerFilesWriteRequest, bool> StreamerFilesWriteTask { get; } =
            new TaskHandler<StreamerFilesWriteRequest, bool>(WriteStreamerFiles);

        private static object StreamerFilesWriteLock { get; } = new object();

        private static Dictionary<string, string> LastStreamerValues { get; } = new Dictionary<string, string>();

        private sealed class StreamerFilesWriteRequest
        {
            public Map Map { get; }

            public ModIdentifier Mods { get; }

            public StreamerFilesWriteRequest(Map map, ModIdentifier mods)
            {
                Map = map;
                Mods = mods;
            }
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override QuaverScreenType Type { get; } = QuaverScreenType.Loading;

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public sealed override ScreenView View { get; protected set; }

        /// <summary>
        ///     The local scores from the leaderboard that'll be used during gameplay.
        /// </summary>
        private List<Score> Scores { get; }

        /// <summary>
        ///     The replay to play back.
        /// </summary>
        private Replay Replay { get; }

        /// <summary>
        ///     The spectator client (if any)
        /// </summary>
        private SpectatorClient SpectatorClient { get; }

        /// <summary>
        /// </summary>
        public MapLoadingScreen(List<Score> scores, Replay replay = null!, SpectatorClient spectatorClient = null!)
        {
            Scores = scores;
            Replay = replay;
            SpectatorClient = spectatorClient;

            var game = GameBase.Game as QuaverGame;
            var cursor = game?.GlobalUserInterface.Cursor;
            cursor!.Alpha = 0;

            View = new MapLoadingScreenView(this);
            AudioTrack.AllowPlayback = false;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void OnFirstUpdate()
        {
            ThreadScheduler.Run(() =>
            {
                try
                {
                    ParseAndLoadMap();
                    BackgroundHelper.Load(MapManager.Selected.Value).GetResult();
                    QueueStreamerFilesWrite();
                    LoadGameplayScreen();
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                    NotificationManager.Show(NotificationLevel.Error, "Failed to load the map. Is your .qua file valid?");
                    GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;
                    Exit(() => QuaverScreenFactory.CreateSelection());
                }
            });

            base.OnFirstUpdate();
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <returns></returns>
        public override UserClientStatus GetClientStatus() => null!;

        /// <summary>
        ///     Loads the currently selected map asynchronously.
        /// </summary>
        private void ParseAndLoadMap()
        {
            // Throw an exception if there is no selected map.
            if (MapManager.Selected.Value == null)
                throw new Exception("No selected map, we should not be on this screen!");

            // Make sure the absolutely correct map is selected in multiplayer
            if (OnlineManager.CurrentGame != null)
            {
                MultiplayerGameScreen.SelectMultiplayerMap();
                AddModsFromIdentifiers(OnlineManager.GetSelfActivatedMods());

                if (MapManager.Selected.Value == null)
                {
                    Exit(() => QuaverScreenFactory.CreateMultiplayerGame());
                    return;
                }
            }

            MapManager.Selected.Value.Qua = MapManager.Selected.Value.LoadQua();

            if (Replay != null)
                AddModsFromIdentifiers(Replay.Mods);

            MapManager.Selected.Value.Qua.ApplyMods(ModManager.Mods);

            // Generate seed and randomize lanes if Randomize modifier is active.
            if (ModManager.IsActivated(ModIdentifier.Randomize))
            {
                int seed;

                // If loading from a replay.
                if (Replay != null)
                    seed = Replay.RandomizeModifierSeed;
                // If loading gameplay.
                else
                {
                    var randomizeModifier = (ModRandomize)ModManager.CurrentModifiersList.Find(x => x.ModIdentifier.Equals(ModIdentifier.Randomize))!;
                    randomizeModifier.GenerateSeed();
                    seed = randomizeModifier.Seed;
                }

                MapManager.Selected.Value.Qua.RandomizeLanes(seed);
            }
        }

        /// <summary>
        ///    Asynchronously writes files for livestreamers
        /// </summary>
        /// <param name="map"></param>
        /// <param name="delay"></param>
        public static void QueueStreamerFilesWrite(int delay = 0)
            => StreamerFilesWriteTask.Run(new StreamerFilesWriteRequest(MapManager.Selected.Value, ModManager.Mods), delay);

        /// <summary>
        ///    Queues files for livestreamers to be written.
        /// </summary>
        /// <param name="map"></param>
        public static void WriteStreamerFiles(Map map) => QueueStreamerFilesWrite();

        /// <summary>
        ///    Writes files for livestreamers.
        /// </summary>
        /// <param name="request"></param>
        /// <param name="token"></param>
        private static bool WriteStreamerFiles(StreamerFilesWriteRequest request, CancellationToken token)
        {
            var map = request.Map;
            var mods = request.Mods;

            if (map == null)
                return false;

            var streamerValues = new[]
            {
                ("difficulty", $"{map.DifficultyFromMods(mods):0.00}"),
                ("map", $"{(map.Qua != null ? map.Qua.ToString() : map.ToString())} "),
                ("mods", ModHelper.GetModsString(mods)),
                ("mapid", map.MapId.ToString())
            };

            lock (StreamerFilesWriteLock)
            {
                token.ThrowIfCancellationRequested();

                var nowPlayingDirectory = $"{ConfigManager.TempDirectory}/Now Playing";

                try
                {
                    Directory.CreateDirectory(nowPlayingDirectory);
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                    return false;
                }

                if (!NeedsStreamerFilesWrite(nowPlayingDirectory, streamerValues))
                    return true;

                foreach (var (fileName, value) in streamerValues)
                {
                    token.ThrowIfCancellationRequested();

                    if (LastStreamerValues.TryGetValue(fileName, out var lastValue) && lastValue == value &&
                        File.Exists($"{nowPlayingDirectory}/{fileName}.txt"))
                        continue;

                    if (!WriteStreamerFile($"{nowPlayingDirectory}/{fileName}.txt", value))
                        continue;

                    LastStreamerValues[fileName] = value;
                }
            }

            return true;
        }

        /// <summary>
        ///     Checks if any streamer file value changed or target file is missing.
        /// </summary>
        /// <param name="directory"></param>
        /// <param name="streamerValues"></param>
        /// <returns></returns>
        private static bool NeedsStreamerFilesWrite(string directory, (string FileName, string Value)[] streamerValues)
        {
            foreach (var (fileName, value) in streamerValues)
            {
                if (!LastStreamerValues.TryGetValue(fileName, out var lastValue))
                    return true;

                if (lastValue != value)
                    return true;

                if (!File.Exists($"{directory}/{fileName}.txt"))
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Writes a streamer file through a temp file before replacing the target.
        /// </summary>
        /// <param name="path"></param>
        /// <param name="value"></param>
        /// <returns></returns>
        private static bool WriteStreamerFile(string path, string value)
        {
            var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";

            try
            {
                File.WriteAllText(tempPath, value);

                if (File.Exists(path))
                    File.Replace(tempPath, path, null);
                else
                    File.Move(tempPath, path);

                return true;
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);

                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch (Exception deleteException)
                {
                    Logger.Error(deleteException, LogType.Runtime);
                }

                return false;
            }
        }

        /// <summary>
        ///     Loads the gameplay screen (audio, md5 hashes, etc.)
        /// </summary>
        private void LoadGameplayScreen()
        {
            // Stop the current audio and load it again before moving onto the next state.
            try
            {
                AudioEngine.LoadCurrentTrack();
            }
            catch (AudioEngineException e)
            {
                Logger.Error(e, LogType.Runtime);
                Logger.Warning("Audio file could not be loaded, but proceeding anyway!", LogType.Runtime);
            }

            // Get the MD5 Hash of the played map and change the state.
            var quaPath = $"{ConfigManager.SongDirectory}/{MapManager.Selected.Value.Directory}/{MapManager.Selected.Value.Path}";

            // Get the Md5 of the played map
            string md5;
            switch (MapManager.Selected.Value.Game)
            {
                case MapGame.Quaver:
                    md5 = MapsetHelper.GetMd5Checksum(quaPath);
                    break;
                case MapGame.Osu:
                    md5 = MapsetHelper.GetMd5Checksum($"{MapManager.OsuSongsFolder}/{MapManager.Selected.Value.Directory}/{MapManager.Selected.Value.Path}");
                    break;
                // Etterna uses a "Chart Key" rather than an md5 hash, so allow it
                case MapGame.Etterna:
                    md5 = MapManager.Selected.Value.Md5Checksum;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            Exit(() => new GameplayScreen(MapManager.Selected.Value.Qua, md5, Scores ?? new List<Score>(), Replay, false, 0, false, SpectatorClient));
        }

        /// <summary>
        ///     Adds all modifiers from a mod enum combo
        /// </summary>
        public static void AddModsFromIdentifiers(ModIdentifier mods)
        {
            mods &= ~ModIdentifier.HeatlthAdjust;

            if (ModManager.Mods == mods)
                return;

            // Only remove the modifiers that need to be removed and aren't already activated
            for (var i = ModManager.CurrentModifiersList.Count - 1; i >= 0; i--)
            {
                var mod = ModManager.CurrentModifiersList[i];

                if (mods.HasFlag(mod.ModIdentifier))
                    continue;

                ModManager.RemoveMod(mod.ModIdentifier);
            }

            for (var i = 0; i <= Math.Log((long)mods, 2); i++)
            {
                var mod = (ModIdentifier)((long)Math.Pow(2, i));

                if (!mods.HasFlag(mod))
                    continue;

                try
                {
                    // Mod is already activated
                    if (ModManager.Mods.HasFlag(mod))
                        continue;

                    ModManager.AddMod(mod);
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                }
            }

            ModManager.FireModsChangedEvent();
            ModManager.CheckModInconsistencies();
        }
    }
}
