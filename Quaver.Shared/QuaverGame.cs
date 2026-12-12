/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
*/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using ManagedBass;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Helpers;
using Quaver.Server.Client.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database;
using Quaver.Shared.Database.BlockedUsers;
using Quaver.Shared.Database.Judgements;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Profiles;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Database.Settings;
using Quaver.Shared.Discord;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Dialogs.Menu;
using Quaver.Shared.Graphics.Menu.Border;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Graphics.Overlays.Chatting;
using Quaver.Shared.Graphics.Overlays.Hub;
using Quaver.Shared.Graphics.Overlays.V2Chatting;
using Quaver.Shared.Graphics.Overlays.V2Hub;
using Quaver.Shared.Graphics.Overlays.Volume;
using Quaver.Shared.Graphics.Transitions;
using Quaver.Shared.Helpers;
using Quaver.Shared.Input.Global;
using Quaver.Shared.Localization;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.Imgur;
using Quaver.Shared.Online.Chat;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens;
using Quaver.Shared.Screens.Downloading;
using Quaver.Shared.Screens.Edit;
using Quaver.Shared.Screens.Importing;
using Quaver.Shared.Screens.Initialization;
using Quaver.Shared.Screens.Main;
using Quaver.Shared.Screens.Multi;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.Music;
using Quaver.Shared.Screens.Options;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI.FilterPanel;
using Quaver.Shared.Screens.Tests.AutoMods;
using Quaver.Shared.Screens.Tests.ButtonPerformance;
using Quaver.Shared.Screens.Tests.Border;
using Quaver.Shared.Screens.Tests.Chat;
using Quaver.Shared.Screens.Tests.CheckboxContainers;
using Quaver.Shared.Screens.Tests.CreatePlaylists;
using Quaver.Shared.Screens.Tests.DifficultyBars;
using Quaver.Shared.Screens.Tests.DifficultyGraph;
using Quaver.Shared.Screens.Tests.DrawableLeaderboardScores;
using Quaver.Shared.Screens.Tests.DrawableMaps;
using Quaver.Shared.Screens.Tests.DrawableMapsets;
using Quaver.Shared.Screens.Tests.DrawableMapsetsMultiple;
using Quaver.Shared.Screens.Tests.DrawablePlaylists;
using Quaver.Shared.Screens.Tests.Dropdowns;
using Quaver.Shared.Screens.Tests.Editor;
using Quaver.Shared.Screens.Tests.FilterPanel;
using Quaver.Shared.Screens.Tests.Flags;
using Quaver.Shared.Screens.Tests.Jukebox;
using Quaver.Shared.Screens.Tests.Leaderboards;
using Quaver.Shared.Screens.Tests.LeaderboardWithMaps;
using Quaver.Shared.Screens.Tests.MapsetScrollContainers;
using Quaver.Shared.Screens.Tests.MapScrollContainers;
using Quaver.Shared.Screens.Tests.ModifierSelectors;
using Quaver.Shared.Screens.Tests.YesNoDialog;
using Quaver.Shared.Screens.Tests.Footer;
using Quaver.Shared.Screens.Tests.GlobalIcons;
using Quaver.Shared.Screens.Tests.GlobalGameplayAssets;
using Quaver.Shared.Screens.Tests.UserGroupBadges;
using Quaver.Shared.Screens.Tests.ListenerLists;
using Quaver.Shared.Screens.Tests.Luas;
using Quaver.Shared.Screens.Tests.MenuJukebox;
using Quaver.Shared.Screens.Tests.Notifications;
using Quaver.Shared.Screens.Tests.OnlineHubDownloads;
using Quaver.Shared.Screens.Tests.OnlineHubs;
using Quaver.Shared.Screens.Tests.Options;
using Quaver.Shared.Screens.Tests.Profiles;
using Quaver.Shared.Screens.Tests.ReplayControllers;
using Quaver.Shared.Screens.Tests.Results;
using Quaver.Shared.Screens.Tests.ResultsMulti;
using Quaver.Shared.Screens.Tests.Tournaments;
using Quaver.Shared.Screens.Tests.Volume;
using Quaver.Shared.Screens.Theater;
using Quaver.Shared.Skinning;
using Quaver.Shared.Window;
using Steamworks;
using Wobble;
using Wobble.Audio;
using Wobble.Audio.Samples;
using Wobble.Audio.Tracks;
using Wobble.Bindables;
using Wobble.Extended.HotReload;
using Wobble.Extended.HotReload.Screens;
using Wobble.Graphics;
using Wobble.Graphics.UI.Debugging;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;
using Wobble.IO;
using Wobble.Logging;
using Wobble.Managers;
using Wobble.Platform;
using Wobble.Timing;
using Wobble.Window;
using NewMainMenuScreen = Quaver.Shared.Screens.V2.Main.MainMenuScreen;
using Version = YamlDotNet.Core.Version;
using Quaver.Shared.Screens.V2.Options;

namespace Quaver.Shared
{
#if VISUAL_TESTS
    public class QuaverGame : HotLoaderGame
#else
    public class QuaverGame : WobbleGame
#endif
    {
        /// <summary>
        ///     Scaling factor for skin values and scroll speed to convert them to the UI redesign coordinate system.
        /// </summary>
        public const float SkinScalingFactor = 1920f / 1366;

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        protected override bool IsReadyToUpdate { get; set; }

        /// <summary>
        ///     The volume controller for the game.
        /// </summary>
        public VolumeControl VolumeController { get; private set; }

        /// <summary>
        /// </summary>
        /// <returns></returns>
        public OnlineHub OnlineHub { get; private set; }

        /// <summary>
        /// </summary>
        public OnlineChat OnlineChat { get; private set; }

        /// <summary>
        /// </summary>
        public FpsCounter Fps { get; private set; }

        /// <summary>
        ///     The current activated screen.
        /// </summary>
        public QuaverScreen CurrentScreen { get; set; }

        private readonly GlobalInputScopeToken _token;

        private class Token(QuaverGame game) : GlobalInputScopeToken
        {
            /// <inheritdoc />
            public override GlobalInputScope Scope => GlobalInputScope.Global;

            /// <inheritdoc />
            public override GlobalInputHandleResult Handle(GlobalKeybindActions action, bool isKeyPress = true,
                bool isRelease = false)
            {
                switch (action)
                {
                    case GlobalKeybindActions.Screenshot:
                        game.Screenshot();
                        break;
                    case GlobalKeybindActions.OpenOptions:
                        game.OpenOptions();
                        break;
                    case GlobalKeybindActions.ToggleFullscreen:
                        game.ToggleFullscreen();
                        break;
                    case GlobalKeybindActions.TogglePause:
                        game.TogglePause();
                        break;
                    case GlobalKeybindActions.CycleFpsLimiter:
                        game.CycleFpsLimiter();
                        break;
                    case GlobalKeybindActions.ToggleOnlineHub:
                        game.ToggleOnlineHub();
                        break;
                    case GlobalKeybindActions.GameplayToggleOverlay:
                        game.ToggleChat();
                        break;
                    case GlobalKeybindActions.ReloadSkin:
                        game.ReloadSkin();
                        break;
                    case GlobalKeybindActions.Back:
                        return GlobalInputHandleResult.Pass;
                    default:
                        return GlobalInputHandleResult.Pass;
                }

                return GlobalInputHandleResult.Consumed;
            }
        }

        public GlobalInputManager InputManager { get; } = new();

        /// <summary>
        ///     Unique identifier of the client's assembly version.
        /// </summary>
        protected AssemblyName AssemblyName => Assembly.GetEntryAssembly()?.GetName() ?? new AssemblyName { Version = new System.Version() };

        /// <summary>
        ///     Determines if the build is deployed/an official release.
        ///     By default, it's 0.0.0.0 - Anything else is considered deployed.
        /// </summary>
        public bool IsDeployedBuild => AssemblyName.Version.Major != 0 || AssemblyName.Version.Minor != 0 || AssemblyName.Version.Revision != 0 ||
                                        AssemblyName.Version.Build != 0;

        /// <summary>
        ///     Stringified version name of the client.
        /// </summary>
        public string Version
        {
            get
            {
                if (!IsDeployedBuild)
                    return "Local Development Build";

                var assembly = AssemblyName;
                return $@"{assembly.Version.Major}.{assembly.Version.Minor}.{assembly.Version.Build}.{assembly.Version.Revision}";
            }
        }

        /// <summary>
        ///     Used to detect when to limit FPS if the user's window isn't active.
        /// </summary>
        private bool WindowActiveInPreviousFrame { get; set; }

        /// <summary>
        ///     Used to detect when to mute/restore audio if the user's window isn't active.
        /// </summary>
        private bool WindowActiveInPreviousFrameForAudio { get; set; } = true;

        /// <summary>
        ///     Used to detect when to switch between gameplay/menu music volume.
        /// </summary>
        private bool WasUsingGameplayMusicVolumeInPreviousFrame { get; set; }

        /// <summary>
        ///     The music volume that <see cref="HandleMusicVolumeFade"/> is currently fading
        ///     <see cref="AudioTrack.GlobalVolume"/> towards.
        /// </summary>
        private float TargetMusicVolume { get; set; }

        /// <summary>
        ///     The music volume the current fade started from.
        /// </summary>
        private float MusicVolumeFadeStart { get; set; }

        /// <summary>
        ///     How long in milliseconds the current fade has been running for.
        /// </summary>
        private double MusicVolumeFadeElapsed { get; set; }

        /// <summary>
        ///     How long in milliseconds it takes to fade between music volumes
        ///     (e.g. when switching between gameplay/menu music volume or when muting).
        /// </summary>
        private const int MusicVolumeFadeTime = 400;

        /// <summary>
        ///     FPS to use when reducing rendering for an inactive visible window.
        /// </summary>
        private const int InactiveWindowFpsLimit = 30;

        /// <summary>
        ///     Keeps SDL's Cocoa event pump from being throttled by frame pacing sleeps on macOS.
        /// </summary>
        private bool MacOsCocoaEventLoopDrawLimiter { get; set; }

        /// <summary>
        ///     Target draw FPS for the macOS Cocoa draw-only limiter.
        /// </summary>
        private int MacOsCocoaEventLoopDrawLimiterFps { get; set; }

        /// <summary>
        ///     Last active draw FPS used by the monotonic draw-only limiter (tracks active/inactive transitions).
        /// </summary>
        private int MacOsCocoaEventLoopActiveFps { get; set; }

        /// <summary>
        ///     Monotonic epoch timestamp for macOS draw-only pacing.
        /// </summary>
        private long MacOsCocoaEventLoopDrawEpoch { get; set; }

        /// <summary>
        ///     Next scheduled monotonic frame slot for macOS draw-only pacing.
        /// </summary>
        private long MacOsCocoaEventLoopNextDrawSlot { get; set; }

        /// <inheritdoc />
        protected override bool AutoPaceInEndDraw => !MacOsCocoaEventLoopDrawLimiter;

        /// <summary>
        ///     Sometimes we'd like to perform actions on the first update, such as
        ///     creating <see cref="OnlineHub"/>
        /// </summary>
        public bool FirstUpdateCalled { get; private set; }

#if VISUAL_TESTS
        /// <summary>
        ///     The visual screen type in the previous frame
        /// </summary>
        private Type LastVisualTestScreenType { get; set; }

        /// <summary>
        /// </summary>
        private Dictionary<string, Type> VisualTests { get; } = new Dictionary<string, Type>()
        {
            {"AutoMod", typeof(AutoModTestScreen)},
            {"Flags", typeof(FlagsTestScreen)},
            {"Global Icons", typeof(GlobalIconsTestScreen)},
            {"Global Gameplay Assets", typeof(GlobalGameplayAssetsTestScreen)},
            {"User Groups", typeof(UserGroupsTestScreen)},
            {"Main Menu", typeof(MainMenuScreen)},
            {"ResultsScreen (Multi)", typeof(TestResultsMultiScreen)},
            {"ResultsScreen", typeof(TestResultsScreen)},
            {"TournamentOverlay", typeof(TestTournamentOverlayScreen)},
            {"Editor", typeof(TestEditorScreen)},
            {"LuaImGui", typeof(TestLuaScriptingScreen)},
            {"LocalProfileContainer", typeof(TestUserProfileContainerScreen)},
            {"DifficultyGraph", typeof(TestDifficultyGraphScreen)},
            {"DownloadingScreen", typeof(DownloadingScreen)},
            {"Dropdown", typeof(DropdownTestScreen)},
            {"MenuBorder", typeof(MenuBorderTestScreen)},
            {"OptionsMenu", typeof(OptionsTestScreen)},
            {"VolumeController", typeof(TestVolumeControlScreen)},
            {"ReplayController", typeof(TestReplayControllerScreen)},
            {"SelectFilterPanel", typeof(FilterPanelTestScreen)},
            {"SelectJukebox", typeof(TestSelectJukeboxScreen)},
            {"DrawableMapset", typeof(TestMapsetScreen)},
            {"DrawableMapset (Multiple)", typeof(TestMapsetsMultipleScreen)},
            {"DifficultyBarDisplay", typeof(TestScreenDifficultyBar)},
            {"MapsetScrollContainer", typeof(TestScreenMapsetScrollContainer)},
            {"DrawableMap", typeof(TestDrawableMapScreen)},
            {"MapScrollContainer", typeof(TestScreenMapScrollContainer)},
            {"Leaderboard", typeof(TestLeaderboardScreen)},
            {"Leaderboard + Maps", typeof(TestLeaderboardWithMapsScreen)},
            {"DrawableLeaderboardScore", typeof(TestScreenDrawableLeaderboardScore)},
            {"ModifierSelector", typeof(TestModifierSelectorScreen)},
            {"CreatePlaylistDialog", typeof(TestScreenCreatePlaylist)},
            {"SelectionScreen", typeof(SelectionScreen)},
            {"YesNoDialog", typeof(TestYesNoDialogScreen)},
            {"DrawablePlaylist", typeof(TestScreenDrawablePlaylist)},
            {"MenuFooterJukebox", typeof(TestScreenMenuJukebox)},
            {"MusicPlayerScreen", typeof(MusicPlayerScreen)},
            {"DrawableListenerList", typeof(TestScreenListenerList)},
            {"OnlineHub", typeof(TestScreenOnlineHub)},
            {"OnlineHubDownloads", typeof(TestOnlineHubDownloadsScreen)},
            {"Notifications", typeof(TestNotificationScreen)},
            {"ChatOverlay", typeof(TestChatScreen)},
            {"MultiplayerGameScreen", typeof(MultiplayerGameScreen)},
            {"MultiplayerLobbyScreen", typeof(MultiplayerLobbyScreen)},
            {"CheckboxContainer", typeof(TestCheckboxContainerScreen)},
            {"ButtonPerformance", typeof(ButtonPerformanceTestScreen)},
        };

        public QuaverGame(HotLoader hl) : base(hl, ConfigureSdlVideoBackend())
#else
        public QuaverGame() : base(ConfigureSdlVideoBackend())
#endif
        {
#if VISUAL_TESTS
            hl.InitializeAssembly = InitializeHotReloadAssembly;
            hl.DisposeAssembly = DisposeHotReloadAssembly;
#endif
            Content.RootDirectory = "Content";
            _token = new Token(this);

            if (Environment.GetEnvironmentVariable("QUAVER_LOGLEVEL") is null)
                Logger.MinimumLogLevel = IsDeployedBuild ? LogLevel.Important : LogLevel.Debug;
        }

        /// <summary>
        ///     Applies SDL video backend preferences before MonoGame initializes SDL.
        /// </summary>
        /// <returns></returns>
        private static bool ConfigureSdlVideoBackend()
        {
            if (PreferCocoaEventLoop() &&
                string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SDL_VIDEODRIVER")))
            {
                Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "cocoa");
            }

            return ConfigManager.PreferWayland.Value;
        }

        /// <summary>
        ///     Whether to use the macOS Cocoa SDL event loop behavior.
        /// </summary>
        /// <returns></returns>
        private static bool PreferCocoaEventLoop() =>
            RuntimeInformation.IsOSPlatform(OSPlatform.OSX) && ConfigManager.PreferCocoaEventLoop.Value;

        /// <inheritdoc />
        /// <summary>
        ///     Allows the game to perform any initialization it needs to before starting to run.
        ///     This is where it can query for any required services and load any non-graphic
        ///     related content.  Calling base.Initialize will enumerate through any components
        ///     and initialize them as well.
        /// </summary>
        protected override void Initialize()
        {
            QuaverScreenManager.Initialize();
            WindowManager.ChangeBaseResolution(new Vector2(1920, 1080));
            QuaverLocalization.Configure(ConfigManager.Language.Value);
            Resources.AddStore(new DllResourceStore("Quaver.Resources.dll"));

#if VISUAL_TESTS
            Fonts.LoadWobbleFonts();
#endif

            Graphics.IsFullScreen = ConfigManager.WindowFullScreen.Value;
            Window.IsBorderless = ConfigManager.WindowBorderless.Value;
            ChangeResolution();

            // Don't change the actual display mode. Especially considering our support for arbitrary resolutions, this
            // can lead to completely locking up user's session (on Linux).
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                Graphics.HardwareModeSwitch = false;

            // Apply all graphics changes
            Graphics.ApplyChanges();

            // Handle file dropped event.
            Window.FileDropped += MapsetImporter.OnFileDropped;
            Window.ClientSizeChanged += OnClientSizeChanged;
            AudioManager.OutputDeviceChanged += OnAudioOutputDeviceChanged;
            AudioManager.ShouldSkipLostOutputDeviceCheck = () => CurrentScreen?.Type == QuaverScreenType.Gameplay;

            DevicePeriod = ConfigManager.DevicePeriod.Value;
            DeviceBufferLength = DevicePeriod * ConfigManager.DeviceBufferLengthMultiplier.Value;

            base.Initialize();
            FrameSync.DisplayChanged += OnFrameSyncDisplayChanged;
        }

        /// <inheritdoc />
        /// <summary>
        ///     LoadContent will be called once per game and is the place to load
        ///     all of your content.
        /// </summary>
        protected override void LoadContent()
        {
            base.LoadContent();
            GlobalIcons.Load();
            CapsuleIcons.Load();
            Flags.Load();
            GlobalGameplayAssets.Load();
            UserGroupAssets.Load();

            Logger.Important($"Currently running Quaver version: `{Version}`", LogType.Runtime);
            IsReadyToUpdate = true;

#if VISUAL_TESTS
            Window.Title = $"Quaver Visual Test Runner";
            QuaverScreenFactory.CreateInitialization().OnFirstUpdate();
#else
            Window.Title = !IsDeployedBuild ? $"Quaver - {Version}" : $"Quaver v{Version}";
            QuaverScreenManager.ScheduleScreenChange(() => QuaverScreenFactory.CreateInitialization(), true);
#endif
        }

        /// <inheritdoc />
        /// <summary>
        ///     UnloadContent will be called once per game and is the place to unload
        ///     game-specific content.
        /// </summary>
        protected override void UnloadContent()
        {
            FrameSync.DisplayChanged -= OnFrameSyncDisplayChanged;
            AudioManager.OutputDeviceChanged -= OnAudioOutputDeviceChanged;
            AudioManager.ShouldSkipLostOutputDeviceCheck = null;
            ConfigManager.WriteConfigFileAsync().Wait();
            Transitioner.Dispose();
            DiscordHelper.Shutdown();
            TooltipManager.TargetEligibilityFilter = null;
            GlobalIcons.Dispose();
            CapsuleIcons.Dispose();
            Flags.Dispose();
            GlobalGameplayAssets.Dispose();
            UserGroupAssets.Dispose();
            base.UnloadContent();

            if (SteamManager.IsInitialized)
                SteamAPI.Shutdown();
        }

        /// <inheritdoc />
        /// <summary>
        ///     Allows the game to run logic such as updating the world,
        ///     checking for collisions, gathering input, and playing audio.
        /// </summary>
        protected override void Update(GameTime gameTime)
        {
            if (!IsReadyToUpdate)
                return;

            base.Update(gameTime);

            if (SteamManager.IsInitialized)
                SteamAPI.RunCallbacks();

            if (!FirstUpdateCalled)
            {
                InitializeFpsLimiting();

                // Create the online hub on the first update, since it uses text, and we have to wait for things to
                // be initialized
                OnlineHub = new OnlineHub();
                OnlineChat = new OnlineChat();
                TooltipManager.TargetEligibilityFilter = target => OnlineChat.AllowsTooltip(target);
                VolumeController = new VolumeControl();
                FirstUpdateCalled = true;
            }

            // Run scheduled background tasks
            CommonTaskScheduler.Run();

            BackgroundHelper.Update(gameTime);
            DialogManager.Update(gameTime);

            HandleGlobalInput(gameTime);

            NotificationManager.Update(gameTime);
            VolumeController?.Update(gameTime);
            Transitioner.Update(gameTime);

#if VISUAL_TESTS
            SetVisualTestingPresence();
#endif

            SkinManager.HandleSkinReloading();
            LimitFpsOnInactiveWindow();
            HandleMuteAudioOnWindowInactive();
            HandleMusicVolumeFade(gameTime);
            UpdateFpsCounterPosition();

            Window.AllowUserResizing = QuaverWindowManager.CanChangeResolutionOnScene;
        }

        /// <inheritdoc />
        /// <summary>
        ///     Determines whether the game should draw this update.
        /// </summary>
        protected override bool BeginDraw() => base.BeginDraw() && ShouldRunMacOsDraw();

        /// <inheritdoc />
        /// <summary>
        ///     This is called when the game should draw itself.
        /// </summary>
        protected override void Draw(GameTime gameTime)
        {
            if (!IsReadyToUpdate)
                return;

            using (Transitioner.SuppressForegroundElements())
                base.Draw(gameTime);

            // Draw dialogs
            DialogManager.Draw(gameTime);

            NotificationManager.Draw(gameTime);
            VolumeController?.Draw(gameTime);
            GlobalUserInterface.Draw(gameTime);

            // Dialogs and F8 chat draw after Wobble's normal tooltip layer, so active tooltips
            // must be redrawn above them.
            if (DialogManager.Dialogs.Count > 0 || OnlineChat?.IsOpen == true)
                TooltipManager.Draw(gameTime);

            Transitioner.Draw(gameTime);
            Transitioner.DrawForegroundElements(gameTime);

            ClearAlphaChannel(gameTime);
        }

        /// <summary>
        ///     Performs any initial setup the game needs to run.
        /// </summary>
        public void PerformGameSetup()
        {
            DeleteTemporaryFiles();

            SetAudioDevice(true);
            DatabaseManager.Initialize();
            ScoreDatabaseCache.CreateTable();
            MapDatabaseCache.Load(false);
            QuaverSettingsDatabaseCache.Initialize();
            JudgementWindowsDatabaseCache.Load();
            UserProfileDatabaseCache.Load();
            BlockedUsers.Load();

            // Force garabge collection.
            GC.Collect();

            // Start watching for mapset changes in the folder.
            MapsetImporter.WatchForChanges();

            // Initially set the global volume.
            UpdateGlobalVolume(true);

            ConfigManager.VolumeGlobal.ValueChanged += (sender, e) => UpdateGlobalVolume();
            ConfigManager.VolumeMusic.ValueChanged += (sender, e) => UpdateGlobalVolume();
            ConfigManager.VolumeMenuMusic.ValueChanged += (sender, e) => UpdateGlobalVolume();
            ConfigManager.VolumeEffect.ValueChanged += (sender, e) => UpdateGlobalVolume();
            ConfigManager.MuteAudioOnWindowInactive.ValueChanged += (sender, e) => UpdateGlobalVolume();

            ConfigManager.Pitched.ValueChanged += (sender, e) =>
            {
                if (AudioEngine.Track != null && !AudioEngine.Track.IsDisposed)
                    AudioEngine.Track.ApplyRate(e.Value);
            };

            ConfigManager.FpsLimiterType.ValueChanged += (sender, e) => InitializeFpsLimiting();
            ConfigManager.CustomFpsLimit.ValueChanged += (sender, e) => InitializeFpsLimiting();
            ConfigManager.PreferCocoaEventLoop.ValueChanged += (sender, e) => InitializeFpsLimiting();
            ConfigManager.Language.ValueChanged += (sender, e) =>
            {
                QuaverLocalization.SetCurrentCulture(e.Value);
                Fonts.ReloadCjkFontFace(e.Value);
                NotificationManager.Show(NotificationLevel.Info,
                    LocalizationManager.Get("Notification_LanguageChangeRequiresScreenChange"));
            };

            ConfigManager.UseNewScreens.ValueChanged += (sender, e) =>
            {
                NotificationManager.Show(NotificationLevel.Info,
                    LocalizationManager.Get("Notification_NewScreensChangeRequiresScreenChange"));
            };
            
            ConfigManager.WindowFullScreen.ValueChanged += (sender, e) =>
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                    NotificationManager.Show(NotificationLevel.Info, "Full screen is not supported on macOS. Use the borderless window mode instead.");
                    
                    ConfigManager.WindowFullScreen.ChangeWithoutTrigger(false);
                }
                else
                {
                    Graphics.IsFullScreen = e.Value;
                }
            };
            
            ConfigManager.WindowBorderless.ValueChanged += (sender, e) => Window.IsBorderless = e.Value;
            ConfigManager.SelectedGameMode.ValueChanged += (sender, args) =>
            {
                DiscordHelper.Presence.LargeImageText = OnlineManager.GetRichPresenceLargeKeyText(args.Value);
                DiscordHelper.Presence.SmallImageKey = ModeHelper.ToShortHand(ConfigManager.SelectedGameMode.Value).ToLower();
                DiscordHelper.Presence.SmallImageText = ModeHelper.ToLongHand(ConfigManager.SelectedGameMode.Value);
                DiscordHelper.UpdatePresence();
            };

            ConfigManager.EnableHighProcessPriority.ValueChanged += (sender, args) => SetProcessPriority();

            // Handle discord rich presence.
            DiscordHelper.Initialize("376180410490552320");
            DiscordHelper.Presence = new DiscordRpc.RichPresence()
            {
                LargeImageKey = "quaver",
                LargeImageText = ConfigManager.Username.Value,
                EndTimestamp = 0
            };

#if VISUAL_TESTS
            DiscordHelper.Presence.StartTimestamp = (long) (TimeHelper.GetUnixTimestampMilliseconds() / 1000);
            DiscordHelper.Presence.State = "Visual Testing";
#endif
            DiscordHelper.UpdatePresence();

            MapManager.Selected.ValueChanged += (sender, args) =>
            {
                if (MapManager.RecentlyPlayed.Contains(args.Value))
                    MapManager.RecentlyPlayed.Remove(args.Value);

                MapManager.RecentlyPlayed.Add(args.Value);
            };

            InactiveSleepTime = GetInactiveSleepTime();
        }

        /// <summary>
        ///     Deletes all of the temporary files for the game if they exist.
        /// </summary>
        private static void DeleteTemporaryFiles()
        {
            try
            {
                foreach (var file in new DirectoryInfo(ConfigManager.TempDirectory).GetFiles("*", SearchOption.AllDirectories))
                    file.Delete();

                foreach (var dir in new DirectoryInfo(ConfigManager.TempDirectory).GetDirectories("*", SearchOption.AllDirectories))
                    dir.Delete(true);
            }
            catch (Exception)
            {
                // ignored
            }

            // Create a directory that displays the "Now playing" song.
            Directory.CreateDirectory($"{ConfigManager.TempDirectory}/Now Playing");
        }

        /// <summary>
        ///     Creates the FPS counter to display on a global state.
        /// </summary>
        public void CreateFpsCounter()
        {
            Fps = new FpsCounter(FontManager.GetWobbleFont(Fonts.InterSemiBold), 18)
            {
                Parent = GlobalUserInterface,
                Alignment = Alignment.BotRight,
                Size = new ScalableVector2(70, 30),
                X = -14,
                Visible = false
            };

            RefreshFpsCounterVisibility();
            ConfigManager.FpsCounter.ValueChanged += (o, e) => RefreshFpsCounterVisibility();
        }

        /// <summary>
        ///     Shows the FPS counter based on the current config variable and screen.
        /// </summary>
        internal void RefreshFpsCounterVisibility()
        {
            if (Fps == null)
                return;

#if DEBUG
            Fps.Visible = true;
#else
            Fps.Visible = ConfigManager.FpsCounter.Value &&
                          !(CurrentScreen is NewMainMenuScreen);
#endif
        }

        /// <summary>
        ///     Uses a custom fps config
        /// </summary>
        /// <param name="fpsLimitType"></param>
        /// <param name="customFpsLimit"></param>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public void SetFps(FpsLimitType fpsLimitType, int customFpsLimit)
        {
            MacOsCocoaEventLoopDrawLimiter = false;
            MacOsCocoaEventLoopDrawLimiterFps = 0;
            MacOsCocoaEventLoopActiveFps = 0;
            MacOsCocoaEventLoopDrawEpoch = 0;
            MacOsCocoaEventLoopNextDrawSlot = 0;

            switch (fpsLimitType)
            {
                case FpsLimitType.Unlimited:
                    FrameSync.SetMode(FrameSyncMode.Unlimited);
                    FrameSync.SetUseWaylandVsync(false);
                    break;
                case FpsLimitType.Limited:
                    FrameSync.SetCustomFpsLimit(240);
                    FrameSync.SetUseWaylandVsync(false);

                    if (PreferCocoaEventLoop())
                        SetMacOsCocoaEventLoopDrawLimiter(240);
                    else
                        FrameSync.ResetPacer();
                    break;
                case FpsLimitType.Vsync:
                    FrameSync.SetUseWaylandVsync(false);
                    FrameSync.SetMode(FrameSyncMode.Vsync);
                    break;
                case FpsLimitType.WaylandVsync:
                    FrameSync.SetUseWaylandVsync(true);
                    FrameSync.SetMode(FrameSyncMode.Vsync);
                    break;
                case FpsLimitType.Vrr:
                    FrameSync.SetMode(FrameSyncMode.Vrr);
                    FrameSync.SetUseWaylandVsync(false);

                    if (PreferCocoaEventLoop())
                        SetMacOsCocoaEventLoopDrawLimiter(FrameSync.VrrTargetFps);
                    else
                        FrameSync.ResetPacer();
                    break;
                case FpsLimitType.Custom:
                    if (customFpsLimit <= 0)
                        throw new ArgumentOutOfRangeException(nameof(customFpsLimit), customFpsLimit,
                            "Custom FPS limit must be greater than zero.");

                    FrameSync.SetCustomFpsLimit(customFpsLimit);
                    FrameSync.SetUseWaylandVsync(false);

                    if (PreferCocoaEventLoop())
                        SetMacOsCocoaEventLoopDrawLimiter(customFpsLimit);
                    else
                        FrameSync.ResetPacer();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private void OnFrameSyncDisplayChanged(object? sender, DisplayModeInfo info)
        {
            if (MacOsCocoaEventLoopDrawLimiter && FrameSync.IsVrrEnabled &&
                MacOsCocoaEventLoopDrawLimiterFps != FrameSync.VrrTargetFps)
            {
                SetMacOsCocoaEventLoopDrawLimiter(FrameSync.VrrTargetFps);
            }
        }

        /// <summary>
        ///     Limits rendered frames on macOS using monotonic slot pacing without blocking the Cocoa event loop.
        /// </summary>
        /// <param name="fps"></param>
        private void SetMacOsCocoaEventLoopDrawLimiter(int fps)
        {
            IsFixedTimeStep = false;
            MacOsCocoaEventLoopDrawLimiter = true;
            MacOsCocoaEventLoopDrawLimiterFps = fps;
            MacOsCocoaEventLoopActiveFps = 0;
            MacOsCocoaEventLoopDrawEpoch = 0;
            MacOsCocoaEventLoopNextDrawSlot = 0;
        }

        /// <summary>
        ///     Allows draws only when the next monotonic macOS frame slot arrives, while updates still pump SDL events.
        /// </summary>
        /// <returns></returns>
        private bool ShouldRunMacOsDraw()
        {
            var limitInactiveDraws = ShouldLimitMacOsInactiveDraws();

            if (!MacOsCocoaEventLoopDrawLimiter && !limitInactiveDraws)
            {
                MacOsCocoaEventLoopActiveFps = 0;
                return true;
            }

            var targetFps = limitInactiveDraws ? InactiveWindowFpsLimit : MacOsCocoaEventLoopDrawLimiterFps;
            if (targetFps <= 0)
                return true;

            var now = Stopwatch.GetTimestamp();

            if (MacOsCocoaEventLoopActiveFps != targetFps || MacOsCocoaEventLoopDrawEpoch == 0)
            {
                MacOsCocoaEventLoopActiveFps = targetFps;
                MacOsCocoaEventLoopDrawEpoch = now;
                MacOsCocoaEventLoopNextDrawSlot = 1;
                return true;
            }

            var deadline = MacOsCocoaEventLoopDrawEpoch +
                           (long)Math.Ceiling(MacOsCocoaEventLoopNextDrawSlot * (Stopwatch.Frequency / (double)targetFps));

            if (now < deadline)
                return false;

            // Discard slots lost to slow frames so we never burst draws to catch up.
            var elapsedSlots = (long)Math.Floor((now - MacOsCocoaEventLoopDrawEpoch) * (targetFps / (double)Stopwatch.Frequency));
            MacOsCocoaEventLoopNextDrawSlot = Math.Max(MacOsCocoaEventLoopNextDrawSlot + 1, elapsedSlots + 1);
            return true;
        }

        /// <summary>
        ///     Whether to throttle macOS inactive-window rendering without sleeping the Cocoa event loop.
        /// </summary>
        /// <returns></returns>
        private bool ShouldLimitMacOsInactiveDraws() => PreferCocoaEventLoop() &&
                                                        ConfigManager.LowerFpsOnWindowInactive.Value &&
                                                        !IsActive &&
                                                        OtherGameMapDatabaseCache.OnSyncableScreen() &&
                                                        !(CurrentScreen != null && CurrentScreen.Exiting);

        /// <summary>
        ///     Gets the sleep time used when the inactive-window limiter is allowed to throttle the full game loop.
        /// </summary>
        /// <returns></returns>
        private static TimeSpan GetInactiveSleepTime()
        {
            if (!ConfigManager.LowerFpsOnWindowInactive.Value || PreferCocoaEventLoop())
                return TimeSpan.Zero;

            return TimeSpan.FromSeconds(1d / InactiveWindowFpsLimit);
        }

        /// <summary>
        ///    Handles limiting/unlimiting FPS based on user config
        /// </summary>
        public void InitializeFpsLimiting()
        {
            SetFps(ConfigManager.FpsLimiterType.Value, ConfigManager.CustomFpsLimit.Value);
        }

        /// <summary>
        ///     Handles input's that can be executed everywhere.
        /// </summary>
        /// <param name="gameTime"></param>
        private void HandleGlobalInput(GameTime gameTime)
        {
            InputManager.HandleInput();
        }

        private void TogglePause()
        {
            switch (CurrentScreen?.Type)
            {
                case QuaverScreenType.Gameplay:
                case QuaverScreenType.Theatre:
                    break;
                default:
                    // Pause/Unpause music
                    if (AudioEngine.Track != null && !AudioEngine.Track.IsDisposed)
                    {
                        if (AudioEngine.Track.IsPaused)
                        {
                            AudioEngine.Track.Play();
                            NotificationManager.Show(NotificationLevel.Info, "Music Unpaused");
                        }
                        else if (AudioEngine.Track.IsPlaying)
                        {
                            AudioEngine.Track.Pause();
                            NotificationManager.Show(NotificationLevel.Info, "Music Paused");
                        }
                    }
                    break;
            }
        }

        /// <summary>
        ///     Handles when the user presses the F7 button
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        private void CycleFpsLimiter()
        {
            var availableFpsLimitTypes = GetAvailableFpsLimitTypes();
            var index = availableFpsLimitTypes.IndexOf(ConfigManager.FpsLimiterType.Value);

            if (index + 1 < availableFpsLimitTypes.Count)
                ConfigManager.FpsLimiterType.Value = availableFpsLimitTypes[index + 1];
            else
                ConfigManager.FpsLimiterType.Value = FpsLimitType.Unlimited;

            switch (ConfigManager.FpsLimiterType.Value)
            {
                case FpsLimitType.Unlimited:
                    NotificationManager.Show(NotificationLevel.Info, "FPS is now unlimited.");
                    break;
                case FpsLimitType.Limited:
                    NotificationManager.Show(NotificationLevel.Info, $"FPS is now limited to: 240 FPS");
                    break;
                case FpsLimitType.Vsync:
                    NotificationManager.Show(NotificationLevel.Info, $"Vsync Enabled");
                    break;
                case FpsLimitType.WaylandVsync:
                    NotificationManager.Show(NotificationLevel.Info,
                        "Wayland VSync is enabled. Note: it only works on Linux under Wayland.");
                    break;
                case FpsLimitType.Vrr:
                    NotificationManager.Show(NotificationLevel.Info, $"{GetVrrLabel(FrameSync)} enabled.");
                    break;
                case FpsLimitType.Custom:
                    NotificationManager.Show(NotificationLevel.Info,
                        $"FPS is now custom limited to: {ConfigManager.CustomFpsLimit.Value}");
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        /// <summary>
        ///     Formats the user-facing VRR label using the live display refresh rate when available.
        /// </summary>
        /// <param name="frameSync"></param>
        /// <returns></returns>
        internal static string GetVrrLabel(FrameSyncManager? frameSync)
        {
            if (frameSync == null)
                return "VRR";

            if (!frameSync.DisplayInfo.IsValid)
                frameSync.RefreshDisplayInfo();

            return frameSync.DisplayInfo.IsValid
                ? $"VRR ({frameSync.VrrTargetFps} FPS / {frameSync.DisplayInfo.RefreshRate} Hz)"
                : $"VRR ({frameSync.VrrTargetFps} FPS)";
        }

        /// <summary>
        /// </summary>
        /// <returns></returns>
        internal static List<FpsLimitType> GetAvailableFpsLimitTypes() =>
            Enum.GetValues(typeof(FpsLimitType))
                .Cast<FpsLimitType>()
                .Where(IsFpsLimitTypeAvailable)
                .ToList();

        /// <summary>
        /// </summary>
        /// <param name="fpsLimitType"></param>
        /// <returns></returns>
        private static bool IsFpsLimitTypeAvailable(FpsLimitType fpsLimitType) =>
            fpsLimitType != FpsLimitType.WaylandVsync || RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

        /// <summary>
        ///     Handles when the user holds either Control (CTRL) button and presses O
        /// </summary>
        private void OpenOptions()
        {
            if (DialogManager.Dialogs.Count > 0)
                return;

            switch (CurrentScreen?.Type)
            {
                case QuaverScreenType.Menu:
                case QuaverScreenType.Select:
                case QuaverScreenType.Editor:
                case QuaverScreenType.Multiplayer:
                case QuaverScreenType.Lobby:
                case QuaverScreenType.Music:
                case QuaverScreenType.Download:
                case QuaverScreenType.Results:
                    var useNewScreen = ConfigManager.UseNewScreens.Value;
                    DialogManager.Show(useNewScreen ? new OptionsV2Dialog() : new OptionsDialog());
                    break;
            }
        }

        /// <summary>
        ///    Handles when the user holds Control, Shift and Alt, and presses R
        /// </summary>
        private void ReloadSkin()
        {
            // Handle skin reloading
            switch (CurrentScreen?.Type)
            {
                case QuaverScreenType.Menu:
                case QuaverScreenType.Select:
                    Transitioner.FadeIn();
                    SkinManager.TimeSkinReloadRequested = GameBase.Game.TimeRunning;
                    break;
            }
        }

        /// <summary>
        ///    Handles when the user holds either Alt (ALT) button and presses Enter
        /// </summary>
        private void ToggleFullscreen()
        {
            // Don't allow to change to fullscreen when playing
            if (CurrentScreen?.Type == QuaverScreenType.Gameplay)
                return;

            ConfigManager.WindowFullScreen.Value = !ConfigManager.WindowFullScreen.Value;
        }

        /// <summary>
        ///     Handles taking screenshots of the game when the user presses F12, and shift to upload.
        /// </summary>
        private void Screenshot()
        {
            try
            {
                SkinManager.Skin.SoundScreenshot?.CreateChannel()?.Play();

                var w = GraphicsDevice.PresentationParameters.BackBufferWidth;
                var h = GraphicsDevice.PresentationParameters.BackBufferHeight;

                var backBuffer = new int[w * h];

                GraphicsDevice.GetBackBufferData(backBuffer);

                //copy into a texture
                var texture = new Texture2D(GraphicsDevice, w, h, false, GraphicsDevice.PresentationParameters.BackBufferFormat);
                texture.SetData(backBuffer);

                var now = DateTime.Now;

                var path = $"{ConfigManager.ScreenshotDirectory.Value}/{now.Month}{now.Day}{now.Year} {now.Hour}-{now.Minute}-" +
                           $"{now.Second}-{now.Millisecond}.jpg";

                var stream = File.OpenWrite(path);

                texture.SaveAsJpeg(stream, w, h);
                stream.Dispose();

                texture.Dispose();

                NotificationManager.Show(NotificationLevel.Success, $"Screenshot saved. Click here to view!",
                    (sender, args) => Utils.NativeUtils.HighlightInFileManager(path));

                // Upload file to imgur
                if (!KeyboardManager.CurrentState.IsKeyDown(Keys.LeftShift) && !KeyboardManager.CurrentState.IsKeyDown(Keys.RightShift))
                    return;

                NotificationManager.Show(NotificationLevel.Info, "Uploading screenshot. Please wait...");

                ThreadScheduler.Run(() =>
                {
                    try
                    {
                        var request = new APIRequestImgurUpload(path);
                        var response = request.ExecuteRequest();

                        if (response is null)
                        {
                            Logger.Error("Failed to upload screenshot to imgur", LogType.Network);
                            NotificationManager.Show(NotificationLevel.Error, "Failed to upload screenshot!");
                        }

                        Clipboard.NativeClipboard.SetText(response);
                        BrowserHelper.OpenURL(response, true);
                        NotificationManager.Show(NotificationLevel.Success, "Successfully uploaded screenshot!");
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, LogType.Network);
                        NotificationManager.Show(NotificationLevel.Error, "Failed to upload screenshot!");
                    }
                });
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                throw;
            }
        }

        /// <summary>
        ///     If true the current screen uses the gameplay music volume rather than the menu music volume.
        /// </summary>
        private bool UsesGameplayMusicVolume => CurrentScreen?.Type == QuaverScreenType.Gameplay
                                               || CurrentScreen?.Type == QuaverScreenType.Editor;

        /// <summary>
        ///     Recalculates the global audio volume muting it if the window is inactive
        ///     and the user has enabled that option. Uses the gameplay music volume while
        ///     a map is actively being played or edited and the menu music volume everywhere else.
        ///
        ///     The music volume is eased towards its new value by <see cref="HandleMusicVolumeFade"/>
        ///     every frame rather than being applied immediately so that switching between
        ///     gameplay/menu music (or muting) doesn't result in a jarring instant volume jump.
        /// </summary>
        /// <param name="immediate">If true, skips the fade and applies the music volume instantly.</param>
        private void UpdateGlobalVolume(bool immediate = false)
        {
            var muted = ConfigManager.MuteAudioOnWindowInactive.Value && !IsActive;
            var musicVolume = UsesGameplayMusicVolume ? ConfigManager.VolumeMusic.Value : ConfigManager.VolumeMenuMusic.Value;
            var target = muted ? 0 : ConfigManager.VolumeGlobal.Value * musicVolume / 100f;

            if (immediate)
            {
                TargetMusicVolume = target;
                AudioTrack.GlobalVolume = target;
            }
            else if (target != TargetMusicVolume)
            {
                MusicVolumeFadeStart = (float) AudioTrack.GlobalVolume;
                MusicVolumeFadeElapsed = 0;
                TargetMusicVolume = target;
            }

            AudioSample.GlobalVolume = muted ? 0 : ConfigManager.VolumeGlobal.Value * ConfigManager.VolumeEffect.Value / 100f;
        }

        /// <summary>
        ///     Smoothly fades music volume between the current and target values over
        ///     <see cref="MusicVolumeFadeTime"/>. The volume is calculated from elapsed
        ///     time instead of incrementally adjusting the current volume, ensuring
        ///     symmetric fade-in/out behavior.
        /// </summary>
        private void HandleMusicVolumeFade(GameTime gameTime)
        {
            if ((float) AudioTrack.GlobalVolume == TargetMusicVolume)
                return;

            MusicVolumeFadeElapsed += gameTime.ElapsedGameTime.TotalMilliseconds;

            var progress = (float) Math.Min(MusicVolumeFadeElapsed / MusicVolumeFadeTime, 1);
            AudioTrack.GlobalVolume = Microsoft.Xna.Framework.MathHelper.Lerp(MusicVolumeFadeStart, TargetMusicVolume, progress);
        }

        /// <summary>
        ///     Handles muting/restoring audio when the window's active state changes and
        ///     switching between gameplay/menu music volume when entering or leaving gameplay.
        /// </summary>
        private void HandleMuteAudioOnWindowInactive()
        {
            var usesGameplayMusicVolume = UsesGameplayMusicVolume;

            if (IsActive == WindowActiveInPreviousFrameForAudio && usesGameplayMusicVolume == WasUsingGameplayMusicVolumeInPreviousFrame)
                return;

            WindowActiveInPreviousFrameForAudio = IsActive;
            WasUsingGameplayMusicVolumeInPreviousFrame = usesGameplayMusicVolume;
            UpdateGlobalVolume();
        }

        /// <summary>
        ///     Handles limiting the game's FPS when the window isn't active.
        /// </summary>
        private void LimitFpsOnInactiveWindow()
        {
            if (!ConfigManager.LowerFpsOnWindowInactive.Value || CurrentScreen != null && CurrentScreen.Exiting)
                return;

            if (PreferCocoaEventLoop())
            {
                InactiveSleepTime = TimeSpan.Zero;
                WindowActiveInPreviousFrame = IsActive;
                return;
            }

            if (!IsActive && WindowActiveInPreviousFrame && OtherGameMapDatabaseCache.OnSyncableScreen() ||
                OtherGameMapDatabaseCache.OnSyncableScreen() && !IsActive && !WindowActiveInPreviousFrame)
            {
                InactiveSleepTime = TimeSpan.FromSeconds(1d / InactiveWindowFpsLimit);
            }
            // Restore user's settings
            else if (!WindowActiveInPreviousFrame && (IsActive || !OtherGameMapDatabaseCache.OnSyncableScreen()))
            {
                InactiveSleepTime = TimeSpan.Zero;
            }

            WindowActiveInPreviousFrame = IsActive;
        }

        /// <summary>
        /// </summary>
        private void UpdateFpsCounterPosition()
        {
            if (Fps == null)
                return;

            Fps.Y = -MenuBorder.HEIGHT - 10;

            if (CurrentScreen?.Type == QuaverScreenType.Editor)
                Fps.Y = -MenuBorder.HEIGHT - 50;
        }

        /// <summary>
        ///     Handles input when opening the online hub
        /// </summary>
        internal void ToggleOnlineHub()
        {
            if (CloseOnlineHubDialog())
                return;

            var useNewScreen = ConfigManager.UseNewScreens.Value;
            DialogManager.Show(useNewScreen ? new OverlayDialog() : new OnlineHubDialog());
        }

        private void ToggleChat()
        {
            if (!ConfigManager.UseNewScreens.Value)
            {
                if (OnlineChat == null)
                    return;

                if (OnlineChat.IsOpen)
                    OnlineChat.Close();
                else
                    OnlineChat.Open();

                return;
            }

            var chat = DialogManager.Dialogs.OfType<ChatV2Dialog>().LastOrDefault();
            if (chat == null)
                DialogManager.Show(new ChatV2Dialog());
            else
                chat.Close();
        }

        /// <summary>
        /// </summary>
        /// <returns></returns>
        private bool CloseOnlineHubDialog()
        {
            if (DialogManager.Dialogs.Count == 0)
                return false;

            var dialog = DialogManager.Dialogs.Last();

            if (dialog is OverlayDialog hub)
            {
                hub.Close();
                return true;
            }

            if (dialog is OnlineHubDialog legacyHub)
            {
                legacyHub.Close();
                return true;
            }

            return false;
        }

        /// <summary>
        /// </summary>
        public void ChangeResolution()
        {
            if (!QuaverWindowManager.CanChangeResolutionOnScene)
                return;

            if (Graphics.PreferredBackBufferWidth != ConfigManager.WindowWidth.Value || Graphics.PreferredBackBufferHeight != ConfigManager.WindowHeight.Value)
                WindowManager.ChangeScreenResolution(new Point(ConfigManager.WindowWidth.Value, ConfigManager.WindowHeight.Value));

            var ratio = (float)ConfigManager.WindowWidth.Value / ConfigManager.WindowHeight.Value;

            if (ratio >= 16 / 9f)
                WindowManager.ChangeVirtualScreenSize(new Vector2(WindowManager.BaseResolution.Y * ratio, WindowManager.BaseResolution.Y));
            else
                WindowManager.ChangeVirtualScreenSize(new Vector2(WindowManager.BaseResolution.X, WindowManager.BaseResolution.X / ratio));

            if (CurrentScreen == null)
                return;

            switch (CurrentScreen?.Type)
            {
                case QuaverScreenType.Menu:
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateMainMenu());
                    break;
                case QuaverScreenType.Select:
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateSelection());
                    break;
                case QuaverScreenType.Download:
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateDownloading(CurrentScreen.Type));
                    break;
                case QuaverScreenType.Lobby:
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateMultiplayerLobby());
                    break;
                case QuaverScreenType.Multiplayer:
                    if (CurrentScreen is IMultiplayerGameScreenState multiplayerState)
                        multiplayerState.DontLeaveGameUponScreenSwitch = true;
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateMultiplayerGame());
                    break;
                case QuaverScreenType.Music:
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateMusicPlayer());
                    break;
                case QuaverScreenType.Theatre:
                    CurrentScreen?.Exit(() => QuaverScreenFactory.CreateTheater());
                    break;
            }

            VolumeController?.Destroy();
            VolumeController = new VolumeControl();
        }

        private void OnClientSizeChanged(object sender, EventArgs e)
        {
            ConfigManager.WindowWidth.Value = Window.ClientBounds.Width;
            ConfigManager.WindowHeight.Value = Window.ClientBounds.Height;

            ChangeResolution();
        }

        private static void OnAudioOutputDeviceChanged(string deviceName)
        {
            if (ConfigManager.AudioOutputDevice.Value != deviceName)
                ConfigManager.AudioOutputDevice.Value = deviceName;
        }

        public void SetProcessPriority()
        {
            var priority = ProcessPriorityClass.Normal;

            if (ConfigManager.EnableHighProcessPriority.Value)
                priority = ProcessPriorityClass.High;

            try
            {
                using (var p = Process.GetCurrentProcess())
                    p.PriorityClass = priority;
            }
            catch (Win32Exception) { /* do nothing */ }
        }

        public static void SetAudioDevice(bool reloadResources = false)
        {
            for (var i = 1; i < Bass.DeviceCount; i++)
            {
                if (ConfigManager.AudioOutputDevice.Value != Bass.GetDeviceInfo(i).Name)
                    continue;

                var deviceBufferLength =
                    ConfigManager.DevicePeriod.Value * ConfigManager.DeviceBufferLengthMultiplier.Value;
                AudioManager.Initialize(ConfigManager.DevicePeriod.Value, deviceBufferLength, i);
                break;
            }

            if (!reloadResources)
                return;

            AudioEngine.Track?.Stop();
            CustomAudioSampleCache.Dispose();
            SkinManager.Skin.LoadSoundEffects();
        }

#if VISUAL_TESTS
        protected override HotLoaderScreen InitializeHotLoaderScreen() => new HotLoaderScreen(VisualTests);

        private static void InitializeHotReloadAssembly(Assembly assembly)
        {
            InvokeHotReloadAssetMethod(assembly, typeof(GlobalIcons), nameof(GlobalIcons.Load));
            InvokeHotReloadAssetMethod(assembly, typeof(CapsuleIcons), nameof(CapsuleIcons.Load));
            InvokeHotReloadAssetMethod(assembly, typeof(Flags), nameof(Flags.Load));
            InvokeHotReloadAssetMethod(assembly, typeof(GlobalGameplayAssets), nameof(GlobalGameplayAssets.Load));
            InvokeHotReloadAssetMethod(assembly, typeof(UserGroupAssets), nameof(UserGroupAssets.Load));
        }

        private static void DisposeHotReloadAssembly(Assembly assembly)
        {
            InvokeHotReloadAssetMethod(assembly, typeof(GlobalIcons), nameof(GlobalIcons.Dispose));
            InvokeHotReloadAssetMethod(assembly, typeof(CapsuleIcons), nameof(CapsuleIcons.Dispose));
            InvokeHotReloadAssetMethod(assembly, typeof(Flags), nameof(Flags.Dispose));
            InvokeHotReloadAssetMethod(assembly, typeof(GlobalGameplayAssets), nameof(GlobalGameplayAssets.Dispose));
            InvokeHotReloadAssetMethod(assembly, typeof(UserGroupAssets), nameof(UserGroupAssets.Dispose));
        }

        private static void InvokeHotReloadAssetMethod(Assembly assembly, Type assetType, string methodName)
        {
            var type = assembly.GetType(assetType.FullName!);
            var method = type?.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic);

            if (method == null)
                throw new MissingMethodException(assembly.FullName, $"{assetType.FullName}.{methodName}");

            method.Invoke(null, null);
        }

        private void SetVisualTestingPresence()
        {
            var view = HotLoaderScreen.View as HotLoaderScreenView;

            var screen = view.HotLoader?.Screen;

            if (screen == null)
                return;

            var type = screen?.GetType();

            if (LastVisualTestScreenType == null || LastVisualTestScreenType != type)
            {
                var val = VisualTests.FirstOrDefault(x => x.Value.ToString() == type.ToString()).Key;

                DiscordHelper.Presence.Details = val;
                DiscordRpc.UpdatePresence(ref DiscordHelper.Presence);
            }

            LastVisualTestScreenType = type;
        }
#endif
    }
}
