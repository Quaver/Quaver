/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
*/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using IniFileParser;
using IniFileParser.Exceptions;
using IniFileParser.Model;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Server.Client.Helpers;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Overlays.Hub.OnlineUsers;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Edit.UI.Playfield;
using Quaver.Shared.Screens.Edit.UI.Playfield.Spectrogram;
using Quaver.Shared.Screens.Edit.UI.Playfield.Waveform;
using Quaver.Shared.Screens.MultiplayerLobby.UI.Filter;
using Quaver.Shared.Screens.Results.UI.Tabs.Overview.Graphs;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics.Sprites;
using Wobble.Input;
using Wobble.Logging;

namespace Quaver.Shared.Config
{
    public static class ConfigManager
    {
        /// <summary>
        ///     These are all values that should never ben
        /// </summary>
        private static string _gameDirectory = null!;
        internal static Bindable<string> GameDirectory { get; private set; } = null!;

        /// <summary>
        ///     The skin directory
        /// </summary>
        private static string _skinDirectory = null!;
        internal static Bindable<string> SkinDirectory { get; private set; } = null!;

        /// <summary>
        ///     The screenshot directory
        /// </summary>
        private static string _screenshotDirectory = null!;
        internal static Bindable<string> ScreenshotDirectory { get; private set; } = null!;

        /// <summary>
        ///     The replay directory
        /// </summary>
        private static string _replayDirectory = null!;
        internal static Bindable<string> ReplayDirectory { get; private set; } = null!;

        /// <summary>
        ///     The Logs directory
        /// </summary>
        private static string _logsDirectory = null!;
        internal static Bindable<string> LogsDirectory { get; private set; } = null!;

        /// <summary>
        ///     The data directory
        /// </summary>
        private static string _dataDirectory = null!;
        internal static Bindable<string> DataDirectory { get; private set; } = null!;

        /// <summary>
        ///     The temp directory
        /// </summary>
        internal static string BackupDirectory => Path.Join(DataDirectory.Value, "Backups");

        /// <summary>
        ///     The temp directory
        /// </summary>
        internal static string MapBackupDirectory => Path.Join(BackupDirectory, "Maps");

        /// <summary>
        ///     The temp directory
        /// </summary>
        internal static string TempDirectory => Path.Join(DataDirectory.Value, "Temp");

        /// <summary>
        ///     Directory for optional user-provided custom UI fonts (loaded on game startup).
        /// </summary>
        internal static string CustomFontsDirectory => Path.Join(WobbleGame.WorkingDirectory, "CustomFonts");

        /// <summary>
        ///     The song directory
        /// </summary>
        private static string _songDirectory = null!;
        internal static Bindable<string> SongDirectory { get; private set; } = null!;

        /// <summary>
        ///     The directory of the Steam workshop
        /// </summary>
        private static string _steamWorkshopDirectory = null!;
        internal static Bindable<string> SteamWorkshopDirectory { get; private set; } = null!;

        /// <summary>
        ///     The username of the user.
        /// </summary>
        internal static Bindable<string> Username { get; private set; } = null!;

        /// <summary>
        ///     The culture code used for localized strings.
        /// </summary>
        internal static Bindable<string> Language { get; private set; } = null!;

        /// <summary>
        ///     Most recently edited V2 option IDs, newest first.
        /// </summary>
        internal static Bindable<string> RecentlyChangedOptions { get; private set; } = null!;

        /// <summary>
        ///     The selected V2 options preset, if any.
        /// </summary>
        internal static Bindable<Guid> SelectedOptionsPresetId { get; private set; } = null!;

        /// <summary>
        ///     Whether chat messages should be censored on the client.
        /// </summary>
        internal static Bindable<bool> ChatCensorEnabled { get; private set; } = null!;

        /// <summary>
        ///     The skin in the Skins directory that is loaded. Default is the only exception, as it'll be overrided.
        /// </summary>
        internal static Bindable<string> Skin { get; private set; } = null!;

        /// <summary>
        ///     The default skin that will be loaded if the skin property is blank
        /// </summary>
        internal static Bindable<DefaultSkins> DefaultSkin { get; private set; } = null!;

        /// <summary>
        ///     The default editor skin that will be loaded if the skin property is blank
        /// </summary>
        internal static Bindable<DefaultSkins?> DefaultEditorSkin { get; private set; } = null!;

        /// <summary>
        ///     The master volume of the game.
        /// </summary>
        internal static BindableInt VolumeGlobal { get; private set; } = null!;

        /// <summary>
        ///     The SFX volume of the game.
        /// </summary>
        internal static BindableInt VolumeEffect { get; private set; } = null!;

        /// <summary>
        ///     The Music volume of the gamne. Only applies while actively playing a map.
        /// </summary>
        internal static BindableInt VolumeMusic { get; private set; } = null!;

        /// <summary>
        ///     The music volume used in menus and song select.
        /// </summary>
        internal static BindableInt VolumeMenuMusic { get; private set; } = null!;

        /// <summary>
        ///     The BASS device period.
        /// </summary>
        internal static BindableInt DevicePeriod { get; private set; } = null!;

        /// <summary>
        ///     The BASS device buffer length divided by DevicePeriod.
        /// </summary>
        internal static BindableInt DeviceBufferLengthMultiplier { get; private set; } = null!;

        /// <summary>
        ///     The dim for backgrounds during gameplay
        /// </summary>
        internal static BindableInt BackgroundBrightness { get; private set; } = null!;

        /// <summary>
        ///     The height of the window.
        /// </summary>
        internal static BindableInt WindowHeight { get; private set; } = null!;

        /// <summary>
        ///     The width of the window.
        /// </summary>
        internal static BindableInt WindowWidth { get; private set; } = null!;

        /// <summary>
        ///     Is the window fullscreen?
        /// </summary>
        internal static Bindable<bool> WindowFullScreen { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> WindowBorderless { get; private set; } = null!;

        /// <summary>
        ///     Whether fullscreen uses a hardware display mode switch. Forced off on Linux.
        /// </summary>
        internal static Bindable<bool> HardwareModeSwitch { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt PlayfieldScale { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> PreferWayland { get; private set; } = null!;

        /// <summary>
        ///     Should the game display the FPS Counter?
        /// </summary>
        internal static Bindable<bool> FpsCounter { get; private set; } = null!;

        /// <summary>
        ///     The type of FPS limiter that is activated
        /// </summary>
        internal static Bindable<FpsLimitType> FpsLimiterType { get; private set; } = null!;

        /// <summary>
        ///     Whether paced frame limit modes decouple Update (UPS) from Draw (FPS).
        /// </summary>
        internal static Bindable<bool> UncappedUpdates { get; private set; } = null!;

        /// <summary>
        ///     The custom value for FPS limiting
        /// </summary>
        internal static BindableInt CustomFpsLimit { get; private set; } = null!;

        /// <summary>
        ///     Whether to use frame time or audio time for notes.
        /// </summary>
        internal static Bindable<bool> SmoothAudioTimingGameplay { get; private set; } = null!;

        /// <summary>
        ///     Determines if we should show the song time progress display in the
        ///     gameplay screen.
        /// </summary>
        internal static Bindable<bool> DisplaySongTimeProgress { get; private set; } = null!;

        /// <summary>
        ///     The amount of Percy (long-note shrinkage) applied to long notes for visual effect.
        ///     Percy refers to the shrinking of a long note so that it appears
        ///     shorter visually than actual. This makes LN maps easier to read, since
        ///     long note bodies take up less space than before.
        ///     This value is scaled by the scroll speed of the current timing group.
        /// </summary>
        internal static BindableInt PercyAmount { get; private set; } = null!;

        [IgnoreWrite]
        internal static Dictionary<GameMode, BindableInt> ScrollSpeeds { get; private set; } = null!;

        [IgnoreWrite]
        internal static Dictionary<GameMode, Bindable<ScrollDirection>> ScrollDirections { get; private set; } = null!;

        /// <summary>
        ///     Percentage of scaling applied when changing rates
        /// </summary>
        internal static BindableInt NormaliseScrollVelocityByRatePercentage { get; private set; } = null!;

        /// <summary>
        ///     The offset of the notes compared to the song start.
        /// </summary>
        internal static BindableInt GlobalAudioOffset { get; private set; } = null!;

        /// <summary>
        ///     Dictates whether or not the song audio is pitched while using the ManiaModSpeed gameplayModifier.
        /// </summary>
        internal static Bindable<bool> Pitched { get; private set; } = null!;
        
        /// <summary>
        ///     Key to toggle the pitch of the audio
        /// </summary>
        
        [IgnoreWrite]
        internal static Bindable<Keys> KeyTogglePitch { get; private set; } = null!;
        
        /// <summary>
        ///     Key to remove all mods
        /// </summary>
        
        [IgnoreWrite]
        internal static Bindable<Keys> KeyRemoveAllMods { get; private set; } = null!;

        /// <summary>
        ///     The path of the osu!.db file
        /// </summary>
        internal static Bindable<string> OsuDbPath { get; private set; } = null!;

        /// <summary>
        ///     The path of the etterna cache.db file
        /// </summary>
        internal static Bindable<string> EtternaDbPath { get; private set; } = null!;

        /// <summary>
        ///     Dictates where or not we should load osu! maps from osu!.db on game start
        /// </summary>
        internal static Bindable<bool> AutoLoadOsuBeatmaps { get; private set; } = null!;

        /// <summary>
        ///     Delete the original mapset file after importing
        /// </summary>
        internal static Bindable<bool> DeleteOriginalFileAfterImport { get; private set; } = null!;

        /// <summary>
        ///     Enable the Discord Rich Presence
        /// </summary>
        internal static Bindable<bool> DiscordRichPresence { get; private set; } = null!;

        /// <summary>
        ///     If the scoreboard is currently visible.
        /// </summary>
        internal static Bindable<bool> ScoreboardVisible { get; private set; } = null!;

        /// <summary>
        ///     Display the ranked accuracy in gameplay instead of the custom judgement windows accuracy
        /// </summary>
        internal static Bindable<bool> DisplayRankedAccuracy { get; private set; } = null!;

        /// <summary>
        ///     Display the ranked accuracy for local leaderboards instead of the custom judgement windows accuracy
        /// </summary>
        internal static Bindable<bool> LeaderboardRankedAccuracy { get; private set; } = null!;

        /// <summary>
        ///     If true, the hitlighting will be tinted to the judgement color in the skin
        /// </summary>
        internal static Bindable<bool> TintHitLightingBasedOnJudgementColor { get; private set; } = null!;

        /// <summary>
        ///     Dictates how to order the mapsets during song select.Get
        /// </summary>
        internal static Bindable<OrderMapsetsBy> SelectOrderMapsetsBy { get; private set; } = null!;

        /// <summary>
        ///     Dictates how to order the playlists during song select.
        /// </summary>
        internal static Bindable<OrderPlaylistsBy> SelectOrderPlaylistsBy { get; private set; } = null!;

        /// <summary>
        ///     Dictates how to group mapsets in song select
        /// </summary>
        internal static Bindable<GroupMapsetsBy> SelectGroupMapsetsBy { get; private set; } = null!;

        /// <summary>
        ///     Dictates how to filter song select mpas
        /// </summary>
        internal static Bindable<GameMode> SelectFilterGameModeBy { get; private set; } = null!;

        /// <summary>
        ///     The map origin displayed in song select
        /// </summary>
        internal static Bindable<SelectionMapOriginFilter> SelectMapOrigin { get; private set; } = null!;

        /// <summary>
        ///     The currently selected game mode.
        /// </summary>
        internal static Bindable<GameMode> SelectedGameMode { get; private set; } = null!;

        /// <summary>
        ///     The type of leaderboard that is displayed during song select.
        /// </summary>
        internal static Bindable<LeaderboardType> LeaderboardSection { get; private set; } = null!;

        /// <summary>
        ///     If true, mapset and playlist banners will be displayed during song select.
        /// </summary>
        internal static Bindable<bool> DisplaySongSelectBanners { get; private set; } = null!;

        /// <summary>
        ///     If true, the user will be auto logged into the server.
        /// </summary>
        internal static Bindable<bool> AutoLoginToServer { get; private set; } = null!;

        /// <summary>
        ///     If true, timing lines will be displayed during gameplay
        /// </summary>
        internal static Bindable<bool> DisplayTimingLines { get; private set; } = null!;

        /// <summary>
        ///     If true, hit bubbles will be displayed during gameplay
        /// </summary>
        internal static Bindable<bool> DisplayHitBubbles { get; private set; } = null!;

        /// <summary>
        ///     If true, the audio visualizer in the menus will be displayed.
        /// </summary>
        internal static Bindable<bool> DisplayMenuAudioVisualizer { get; private set; } = null!;

        /// <summary>
        ///     If true, hitsounds in gameplay will be played.
        /// </summary>
        internal static Bindable<bool> EnableHitsounds { get; private set; } = null!;

        /// <summary>
        ///     If true, a hitsound will be played when releasing a long note
        /// </summary>
        internal static Bindable<bool> EnableLongNoteReleaseHitsounds { get; private set; } = null!;

        /// <summary>
        ///     If true, keysounds in gameplay will be played.
        /// </summary>
        internal static Bindable<bool> EnableKeysounds { get; private set; } = null!;

        /// <summary>
        ///     If enabled, the user will be able to tap to pause instead of having to hold for 500ms to pause.
        /// </summary>
        internal static Bindable<bool> TapToPause { get; private set; } = null!;

        /// <summary>
        ///     If enabled, the user will be able to continue playing the map when dying, but with No Fail mod enabled.
        /// </summary>
        internal static Bindable<bool> KeepPlayingUponFailing { get; private set; } = null!;

        /// <summary>
        ///     If enabled, single player uses the experimental health drain. These scores are not submitted online.
        /// </summary>
        internal static Bindable<bool> ExperimentalHealth { get; private set; } = null!;

        /// <summary>
        ///     If enabled, the user will be able to tap to restart instead of having to hold for 200ms to restart.
        /// </summary>
        internal static Bindable<bool> TapToRestart { get; private set; } = null!;

        /// <summary>
        ///     The top lane cover's adjustable height between levels 0-50
        /// </summary>
        internal static BindableInt LaneCoverTopHeight { get; private set; } = null!;

        /// <summary>
        ///     The bottom lane cover's adjustable height between levels 0-50
        /// </summary>
        internal static BindableInt LaneCoverBottomHeight { get; private set; } = null!;

        /// <summary>
        ///     If enabled, gameplay will have a top lane cover using the adjustable height.
        /// </summary>
        internal static Bindable<bool> LaneCoverTop { get; private set; } = null!;

        /// <summary>
        ///     If enabled, gameplay will have a bottom lane cover using the adjustable height.
        /// </summary>
        internal static Bindable<bool> LaneCoverBottom { get; private set; } = null!;

        /// <summary>
        ///     If enabled, the lane covers will be displayed under the ui elements.
        /// </summary>
        internal static Bindable<bool> UIElementsOverLaneCover { get; private set; } = null!;

        /// <summary>
        ///     If enabled, the receptors will be displayed over the lane cover.
        /// </summary>
        internal static Bindable<bool> ReceptorsOverLaneCover { get; private set; } = null!;

        /// <summary>
        ///     If enabled, failed scores will not show in local scores.
        /// </summary>
        internal static Bindable<bool> DisplayFailedLocalScores { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayComboAlerts { get; private set; } = null!;

        /// <summary>
        ///     Scaling of ImGui windows and texts
        /// </summary>
        internal static BindableInt EditorPlayfieldAlpha { get; private set; } = null!;

        /// <summary>
        ///     Scaling of ImGui windows and texts
        /// </summary>
        internal static BindableInt EditorImGuiScalePercentage { get; private set; } = null!;

        /// <summary>
        ///     Scaling applied to V2 screens via virtual screen size.
        /// </summary>
        internal static BindableInt V2UiScalePercentage { get; private set; } = null!;

        /// <summary>
        ///     Font size used by editor ImGui windows and texts.
        /// </summary>
        internal static BindableInt EditorImGuiFontSize { get; private set; } = null!;

        /// <summary>
        ///     User-created color presets displayed in the shared editor color picker.
        /// </summary>
        internal static Bindable<string> EditorColorPresets { get; private set; } = null!;

        /// <summary>
        ///     The scroll speed used in the editor.
        /// </summary>
        internal static BindableInt EditorScrollSpeedKeys { get; private set; } = null!;

        /// <summary>
        ///     Whether to snap notes when livemapping
        /// </summary>
        internal static Bindable<bool> EditorLiveMapSnap { get; private set; } = null!;

        /// <summary>
        ///     The offset applied to every hit objects placed by livemapping
        /// </summary>
        internal static BindableInt EditorLiveMapOffset { get; private set; } = null!;

        /// <summary>
        ///     Whether long notes can be placed when live mapping
        /// </summary>
        internal static Bindable<bool> EditorLiveMapLongNote { get; private set; } = null!;

        /// <summary>
        ///     Minimum time needed to press the key to place a long note when live mapping
        /// </summary>
        internal static BindableInt EditorLiveMapLongNoteThreshold { get; private set; } = null!;

        /// <summary>
        ///     Whether or not to play hitsounds in the editor.
        /// </summary>
        internal static Bindable<bool> EditorEnableHitsounds { get; private set; } = null!;

        /// <summary>
        ///     Whether or not to play keysounds in the editor.
        /// </summary>
        internal static Bindable<bool> EditorEnableKeysounds { get; private set; } = null!;

        /// <summary>
        ///     The type of beat snap colors that'll be displayed in the editor.
        /// </summary>
        internal static Bindable<EditorBeatSnapColor> EditorBeatSnapColorType { get; private set; } = null!;

        /// <summary>
        ///     Whether or not the user only wants to display measure lines while editing.
        /// </summary>
        internal static Bindable<bool> EditorOnlyShowMeasureLines { get; private set; } = null!;

        /// <summary>
        ///     Whether or not the user would like to display the lines that divide the lanes.
        /// </summary>
        internal static Bindable<bool> EditorShowLaneDividerLines { get; private set; } = null!;

        /// <summary>
        ///     Anchors HitObjects to the middle, so the snap lines are in the middle of the object.
        /// </summary>
        internal static Bindable<bool> EditorHitObjectsMidpointAnchored { get; private set; } = null!;

        /// <summary>
        ///     Whether or jot the user wants to play the metronome in the editor
        /// </summary>
        internal static Bindable<bool> EditorPlayMetronome { get; private set; } = null!;

        /// <summary>
        ///     If the metronome in the editor will play half beats.
        /// </summary>
        internal static Bindable<bool> EditorMetronomePlayHalfBeats { get; private set; } = null!;

        /// <summary>
        ///     If true, it'll display the numbers for the song time progress
        /// </summary>
        internal static Bindable<bool> DisplaySongTimeProgressNumbers { get; private set; } = null!;

        /// <summary>
        ///
        /// </summary>
        internal static Bindable<bool> DisplayJudgementCounter { get; private set; } = null!;

        /// <summary>
        /// The amount of time in milliseconds a hit in the hiterror takes to disappear
        /// </summary>
        internal static BindableInt HitErrorFadeTime { get; private set; } = null!;

        /// <summary>
        ///     If true, the hit error chevron changes color for early and late hits.
        /// </summary>
        internal static Bindable<bool> ColorHitErrorByTiming { get; private set; } = null!;
        
        /// <summary>
        /// The amount of time in milliseconds a hit need to deviate from the expected hit time such that
        /// the chevron will change its color to reflect if the hit is an early/late
        /// </summary>
        internal static BindableInt HitErrorEarlyLateWindow { get; private set; } = null!;

        /// <summary></summary>
        ///     If true, the user will skip the results screen after quitting the game.
        /// </summary>
        internal static Bindable<bool> SkipResultsScreenAfterQuit { get; private set; } = null!;

        /// <summary>
        /// If true, the windows key is locked during gameplay
        /// </summary>
        internal static Bindable<bool> LockWinkeyDuringGameplay { get; private set; } = null!;

        /// <summary>
        ///     If true, it'll use hitobjects specifically for viewing layers in the editor.
        /// </summary>
        internal static Bindable<HitObjectColoring> EditorObjectColoring { get; private set; } = null!;

        /// <summary>
        ///     If true, SV editor lines will be colored by their timing group
        /// </summary>
        internal static Bindable<bool> EditorColorSvLineByTimingGroup { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> LobbyFilterHasPassword { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> LobbyFilterFullGame { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> LobbyFilterOwnsMap { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> LobbyFilterHasFriends { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EnableBattleRoyaleBackgroundFlashing { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EnableBattleRoyaleAlerts { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayUnbeatableScoresDuringGameplay { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> ShowSpectators { get; private set; } = null!;

        /// <summary>
        ///     The selected judgement window preset
        /// </summary>
        internal static Bindable<string> JudgementWindows { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<OrderMapsetsBy> MusicPlayerOrderMapsBy { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<OnlineUserListFilter> OnlineUserListFilterType { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayFriendOnlineNotifications { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplaySongRequestNotifications { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<MultiplayerLobbyRuleset> MultiplayerLobbyRulesetType { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<MultiplayerLobbyGameMode> MultiplayerLobbyGameModeType { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<MultiplayerLobbyMapStatus> MultiplayerLobbyMapStatusType { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<MultiplayerLobbyRoomVisibility> MultiplayerLobbyVisibilityType { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> UseSteamWorkshopSkin { get; private set; } = null!;

        /// <summary>
        ///     Whether newly-created menu screens should use registered replacement implementations.
        /// </summary>
        internal static Bindable<bool> UseNewScreens { get; private set; } = null!;

        /// <summary>
        /// </summary>
        /// <returns></returns>
        internal static Bindable<bool> LowerFpsOnWindowInactive { get; private set; } = null!;

        /// <summary>
        ///     If true, audio will be muted when Quaver isn't the focused window
        /// </summary>
        internal static Bindable<bool> MuteAudioOnWindowInactive { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DownloadDisplayOwnedMapsets { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DownloadDisplayExplicitMapsets { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DownloadReverseSort { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayNotificationsBottomToTop { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt SelectedProfileId { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorBackgroundBrightness { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorHitsoundVolume { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorScaleSpeedWithRate { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<EditorPlayfieldWaveformFilter> EditorAudioFilter { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorShowWaveform { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorShowSpectrogram { get; private set; } = null!;

        /// <summary>
        ///     Whether or not bookmarks are displayed in the editor.
        /// </summary>
        internal static Bindable<bool> EditorShowBookmarks { get; private set; } = null!;

        internal static Bindable<int> EditorSpectrogramMaximumFrequency { get; private set; } = null!;

        internal static Bindable<int> EditorSpectrogramMinimumFrequency { get; private set; } = null!;

        internal static Bindable<float> EditorSpectrogramCutoffFactor { get; private set; } = null!;

        internal static Bindable<float> EditorSpectrogramIntensityFactor { get; private set; } = null!;

        internal static Bindable<EditorPlayfieldSpectrogramFrequencyScale> EditorSpectrogramFrequencyScale { get; private set; } = null!;

        internal static BindableInt EditorSpectrogramFftSize { get; private set; } = null!;

        /// <summary>
        ///     The number of times the song's fft will be taken. Linearly increases the time to load
        /// </summary>
        internal static BindableInt EditorSpectrogramInterleaveCount { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<EditorPlayfieldWaveformAudioDirection> EditorAudioDirection { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorWaveformColorR { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorWaveformColorG { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorWaveformColorB { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorWaveformBrightness { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorSpectrogramBrightness { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorPlaceObjectsOnNearestTick { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorLiveMapping { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorInvertBeatSnapScroll { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt EditorLongNoteOpacity { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt GameplayNoteScale { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EditorDisplayGameplayPreview { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<string> EditorNoteSkin { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static BindableInt VisualOffset { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> Display1v1TournamentOverlay { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> TournamentDisplay1v1PlayfieldScores { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> ReloadSkinOnChange { get; private set; } = null!;

        /// <summary>
        /// </summary>
        
        //this was removed somewhat recently, keeping as a comment to keep the door open for reimplementation in the future
        //internal static Bindable<bool> EnableRealtimeOnlineScoreboard { get; private set; }

        [IgnoreWrite]
        internal static Dictionary<GameMode, Bindable<bool>> ScratchLanesLeft { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> AcceptedTermsAndPrivacyPolicy { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayGameplayOverlay { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> EnableHighProcessPriority { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayNotificationsInGameplay { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayPauseWarning { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayFailWarning { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<bool> DisplayEpilepsyWarning { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<string> TournamentPlayer2Skin { get; private set; } = null!;

        /// <summary>
        ///     Keybinding for leftward navigation.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyNavigateLeft { get; private set; } = null!;

        /// <summary>
        ///     Keybinding for rightward navigation.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyNavigateRight { get; private set; } = null!;

        /// <summary>
        ///     Keybinding for upward navigation.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyNavigateUp { get; private set; } = null!;

        /// <summary>
        ///     Keybinding for downward navigation.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyNavigateDown { get; private set; } = null!;

        /// <summary>
        ///     Keybinding for backward navigation.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyNavigateBack { get; private set; } = null!;

        /// <summary>
        ///     Keybinding for selection in navigation interface.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyNavigateSelect { get; private set; } = null!;

        [IgnoreWrite]
        internal static Dictionary<GameMode, List<Bindable<GenericKey>>> KeyLayouts { get; private set; } = null!;

        [IgnoreWrite]
        internal static Dictionary<GameMode, List<Bindable<GenericKey>>> CoopKeyLayouts { get; private set; } = null!;

        [IgnoreWrite]
        internal static Dictionary<GameMode, List<Bindable<GenericKey>>> ScratchKeyLayouts { get; private set; } = null!;

        internal static GenericKey DefaultKeyLayout(GameMode mode, int index)
        {
            var keyCount = ModeHelper.ToKeyCount(mode);
            var half = keyCount / 2;

            var keys = new[] { Keys.A, Keys.S, Keys.D, Keys.F, Keys.V, Keys.B, Keys.H, Keys.J, Keys.K, Keys.L };
            var middleKey = Keys.Space;

            if (keyCount % 2 != 0 && index == half)
                return new GenericKey() { KeyboardKey = middleKey };
            else if (index <= half - 1)
                return new GenericKey() { KeyboardKey = keys[index] };
            else
                return new GenericKey() { KeyboardKey = keys[^(keyCount - index)] };
        }

        /// <summary>
        ///     The key pressed to pause and menu-back.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<GenericKey> KeyPause { get; private set; } = null!;

        /// <summary>
        ///     The key pressed to skip the song introduction
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<GenericKey> KeySkipIntro { get; private set; } = null!;

        /// <summary>
        ///     The key to toggle the overlay
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyToggleOverlay { get; private set; } = null!;

        /// <summary>
        ///     The key to toggle the mirror mod while in song select
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyToggleMirror { get; private set; } = null!;

        /// <summary>
        ///     The key to decrease the gameplay rate while in song select
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyDecreaseGameplayAudioRate { get; private set; } = null!;

        /// <summary>
        ///     The key to increase the gameplay rate while in song select
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyIncreaseGameplayAudioRate { get; private set; } = null!;

        /// <summary>
        ///     The key pressed to restart the map.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyRestartMap { get; private set; } = null!;

        /// <summary>
        ///     The keys to increase/decrease scroll speed.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyIncreaseScrollSpeed { get; private set; } = null!;
        [IgnoreWrite]
        internal static Bindable<Keys> KeyDecreaseScrollSpeed { get; private set; } = null!;

        /// <summary>
        ///     The keys to increase/decrease map offset.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyIncreaseMapOffset { get; private set; } = null!;
        [IgnoreWrite]
        internal static Bindable<Keys> KeyDecreaseMapOffset { get; private set; } = null!;
        
        [IgnoreWrite]
        internal static Bindable<Keys> KeyResetMapOffset { get; private set; } = null!;

        /// <summary>
        ///     The keys to toggle autoplay during playtesting
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyTogglePlaytestAutoplay { get; private set; } = null!;

        /// <summary>
        ///     The key to hide the scoreboard in-game.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyScoreboardVisible { get; private set; } = null!;

        /// <summary>
        ///     The key to quickly exit the map.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyQuickExit { get; private set; } = null!;

        /// <summary>
        ///     The key to pause/play the track in the editor.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyEditorPausePlay { get; private set; } = null!;

        /// <summary>
        ///     The key to lower the audio rate in the editor.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyEditorDecreaseAudioRate { get; private set; } = null!;

        /// <summary>
        ///     The key to increase the audio rate in the editor.
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyEditorIncreaseAudioRate { get; private set; } = null!;

        /// <summary>
        ///     Whether global scrolling is inverted.
        /// </summary>
        internal static Bindable<bool> InvertScrolling { get; private set; } = null!;

        /// <summary>
        ///     Whether scrolling in editor is inverted.
        /// </summary>
        internal static Bindable<bool> InvertEditorScrolling { get; private set; } = null!;

        /// <summary>
        /// </summary>
        [IgnoreWrite]
        internal static Bindable<Keys> KeyScreenshot { get; private set; } = null!;

        /// <summary>
        /// </summary>
        internal static Bindable<ResultGraphs> ResultGraph { get; private set; } = null!;

        internal static Bindable<string> AudioOutputDevice { get; private set; } = null!;

        /// <summary>
        ///     Target difficulty used for selecting a default map in a mapset.
        ///     Stored as an integer, divide by 10 for actual target difficulty.
        /// </summary>
        [IgnoreWrite]
        internal static Dictionary<GameMode, BindableInt> PrioritizedMapDifficulty { get; private set; } = null!;

        /// <summary>
        ///     Prioritize which keymode when selecting a default map in a mapset.
        /// </summary>
        internal static Bindable<GameMode> PrioritizedGameMode { get; private set; } = null!;

        /// <summary>
        ///     Dictates whether or not this is the first write of the file for the current game session.
        ///     (Not saved in Config)
        /// </summary>
        [IgnoreWrite]
        private static bool FirstWrite { get; set; }

        /// <summary>
        ///     The last time we've wrote config.
        /// </summary>
        [IgnoreWrite]
        private static long LastWrite { get; set; }

        /// <summary>
        ///     Important!
        ///     Responsible for initializing directory properties,
        ///     writing a new config file if it doesn't exist and also reading config files.
        ///     This should be the one of the first things that is called upon game launch.
        /// </summary>
        public static void Initialize()
        {
            // When initializing, we manually set the directory fields rather than the props,
            // because we only want to write the config file one time at this stage.
            // Usually when a property is modified, it will automatically write the config file again,
            // so that's what we're preventing here.
            _gameDirectory = Directory.GetCurrentDirectory();

            _skinDirectory = _gameDirectory + "/Skins";
            Directory.CreateDirectory(_skinDirectory);

            _screenshotDirectory = _gameDirectory + "/Screenshots";
            Directory.CreateDirectory(_screenshotDirectory);

            _logsDirectory = _gameDirectory + "/Logs";
            Directory.CreateDirectory(_logsDirectory);

            _replayDirectory = _gameDirectory + "/Replays";
            Directory.CreateDirectory(_replayDirectory);

            _dataDirectory = _gameDirectory + "/Data";
            Directory.CreateDirectory(_dataDirectory);
            Directory.CreateDirectory(_dataDirectory + "/r/");

            _songDirectory = _gameDirectory + "/Songs";
            Directory.CreateDirectory(_songDirectory);

            Directory.CreateDirectory($"{WobbleGame.WorkingDirectory}/Plugins");
            Directory.CreateDirectory($"{WobbleGame.WorkingDirectory}/Tournament");
            Directory.CreateDirectory(CustomFontsDirectory);

            // If we already have a config file, we'll just want to read that.
            ReadConfigFile();
            Logger.Important("Config file has been successfully read.", LogType.Runtime);
        }

        /// <summary>
        ///     Reads a quaver.cfg file and sets all of the successfully read values.
        ///     At the end of reading, we write the config file, changing any invalid data/
        /// </summary>
        private static void ReadConfigFile()
        {
            var configFilePath = _gameDirectory + "/quaver.cfg";

            if (File.Exists(configFilePath))
            {
                try
                {
                    // Delete the config file if we catch an exception.
                    var _ = new IniFileParser.IniFileParser(new ConcatenateDuplicatedKeysIniDataParser()).ReadFile(configFilePath)["Config"];
                }
                catch (ParsingException)
                {
                    Logger.Important("Config file couldn't be read.", LogType.Runtime);
                    File.Copy(configFilePath, _gameDirectory + "/quaver.corrupted." + TimeHelper.GetUnixTimestampMilliseconds() + ".cfg");
                    File.Delete(configFilePath);
                }
            }

            // We'll want to write a quaver.cfg file if it doesn't already exist.
            // There's no need to read the config file afterwards, since we already have
            // all of the default values.
            if (!File.Exists(configFilePath))
            {
                File.WriteAllText(configFilePath, "; Quaver Configuration File");
                Logger.Important("Creating a new config file...", LogType.Runtime);
            }

            var data = new IniFileParser.IniFileParser(new ConcatenateDuplicatedKeysIniDataParser()).ReadFile(configFilePath, Encoding.UTF8)["Config"];

            // Read / Set Config Values
            // NOTE: MAKE SURE TO SET THE VALUE TO AUTO-SAVE WHEN CHANGING! THIS ISN'T DONE AUTOMATICALLY.
            // YOU CAN DO THIS DOWN BELOW, AFTER THE CONFIG HAS WRITTEN FOR THE FIRST TIME.
            GameDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"GameDirectory", _gameDirectory, data);
            SkinDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"SkinDirectory", _skinDirectory, data);
            ScreenshotDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"ScreenshotDirectory", _screenshotDirectory, data);
            ReplayDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"ReplayDirectory", _replayDirectory, data);
            LogsDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"LogsDirectory", _logsDirectory, data);
            DataDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"DataDirectory", _dataDirectory, data);
            SongDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"SongDirectory", _songDirectory, data);
            _steamWorkshopDirectory = $"{GameDirectory.Value}/../../workshop/content/{SteamManager.ApplicationId}";
            SteamWorkshopDirectory = ReadSpecialConfigType(SpecialConfigType.Directory, @"SteamWorkshopDirectory", _steamWorkshopDirectory, data);
            SelectedGameMode = ReadValue(@"SelectedGameMode", GameMode.Keys4, data);
            Username = ReadValue(@"Username", "Player", data);
            Language = ReadValue(@"Language", "en", data);
            RecentlyChangedOptions = ReadValue(@"RecentlyChangedOptions", "", data);
            SelectedOptionsPresetId = ReadValue(@"SelectedOptionsPresetId", Guid.Empty, data);
            ChatCensorEnabled = ReadValue(@"ChatCensorEnabled", false, data);
            VolumeGlobal = ReadInt(@"VolumeGlobal", 20, 0, 100, data);
            VolumeEffect = ReadInt(@"VolumeEffect", 20, 0, 100, data);
            VolumeMusic = ReadInt(@"VolumeMusic", 50, 0, 100, data);
            VolumeMenuMusic = ReadInt(@"VolumeMenuMusic", VolumeMusic.Value, 0, 100, data);
            DevicePeriod = ReadInt(@"DevicePeriod", 2, 1, 100, data);
            DeviceBufferLengthMultiplier = ReadInt(@"DeviceBufferLengthMultiplier", 4, 2, 10, data);
            BackgroundBrightness = ReadInt(@"BackgroundBrightness", 50, 0, 100, data);
            WindowHeight = ReadInt(@"WindowHeight", 768, 360, short.MaxValue, data);
            WindowWidth = ReadInt(@"WindowWidth", 1366, 640, short.MaxValue, data);
            WindowBorderless = ReadValue(@"WindowBorderless", false, data);
            HardwareModeSwitch = ReadValue(@"HardwareModeSwitch", !RuntimeInformation.IsOSPlatform(OSPlatform.Linux), data);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                HardwareModeSwitch.ChangeWithoutTrigger(false);
            PlayfieldScale = ReadInt(@"PlayfieldScale", 100, 25, 100, data);
            PreferWayland = ReadValue(@"PreferWayland", false, data);
            DisplaySongTimeProgress = ReadValue(@"DisplaySongTimeProgress", true, data);
            WindowFullScreen = ReadValue(@"WindowFullScreen", false, data);
            FpsCounter = ReadValue(@"FpsCounter", false, data);

            // Migrate removed WaylandVsync enum entries to Vsync (FrameSync handles Wayland VSync automatically).
            if (string.Equals(data[@"FpsLimiterType"], @"WaylandVsync", StringComparison.OrdinalIgnoreCase))
                data[@"FpsLimiterType"] = nameof(FpsLimitType.Vsync);

            FpsLimiterType = ReadValue(@"FpsLimiterType", FpsLimitType.Unlimited, data);
            UncappedUpdates = ReadValue(@"UncappedUpdates", false, data);
            CustomFpsLimit = ReadInt(@"CustomFpsLimit", 240, 60, 5000, data);
            SmoothAudioTimingGameplay = ReadValue(@"SmoothAudioTimingGameplay", false, data);
            NormaliseScrollVelocityByRatePercentage = ReadInt(@"NormaliseScrollVelocityByRatePercentage", 0, 0, 100, data);
            GlobalAudioOffset = ReadInt(@"GlobalAudioOffset", 0, -500, 500, data);
            Skin = ReadValue(@"Skin", "", data);
            DefaultSkin = ReadValue(@"DefaultSkin", DefaultSkins.Bar, data);
            DefaultEditorSkin = ReadValue<DefaultSkins?>(@"DefaultEditorSkin", null, data);
            Pitched = ReadValue(@"Pitched", true, data);
            KeyTogglePitch = ReadValue(@"KeyTogglePitch", Keys.OemPipe, data);
            KeyRemoveAllMods = ReadValue(@"KeyRemoveAllMods", Keys.D0, data);
            ScoreboardVisible = ReadValue(@"ScoreboardVisible", true, data);
            DisplayRankedAccuracy = ReadValue(@"DisplayRankedAccuracy", false, data);
            LeaderboardRankedAccuracy = ReadValue(@"LeaderboardRankedAccuracy", false, data);
            SelectOrderMapsetsBy = ReadValue(@"SelectOrderMapsetsBy", OrderMapsetsBy.Artist, data);
            SelectOrderPlaylistsBy = ReadValue(@"SelectOrderPlaylistsBy", OrderPlaylistsBy.Title, data);
            LeaderboardSection = ReadValue(@"LeaderboardSection", LeaderboardType.Local, data);
            OsuDbPath = ReadSpecialConfigType(SpecialConfigType.Path, @"OsuDbPath", "", data);
            EtternaDbPath = ReadSpecialConfigType(SpecialConfigType.Path, @"EtternaDbPath", "", data);
            AutoLoadOsuBeatmaps = ReadValue(@"AutoLoadOsuBeatmaps", false, data);
            DeleteOriginalFileAfterImport = ReadValue(@"DeleteOriginalFileAfterImport", true, data);
            DiscordRichPresence = ReadValue(@"DiscordRichPresence", true, data);
            AutoLoginToServer = ReadValue(@"AutoLoginToServer", true, data);
            DisplayTimingLines = ReadValue(@"DisplayTimingLines", true, data);
            DisplayHitBubbles = ReadValue(@"DisplayHitBubbles", true, data);
            DisplayMenuAudioVisualizer = ReadValue(@"DisplayMenuAudioVisualizer", true, data);
            DisplaySongSelectBanners = ReadValue(@"DisplaySongSelectBanners", true, data);
            EnableHitsounds = ReadValue(@"EnableHitsounds", true, data);
            EnableLongNoteReleaseHitsounds = ReadValue(@"EnableLongNoteReleaseHitsounds", false, data);
            EnableKeysounds = ReadValue(@"EnableKeysounds", true, data);
            KeyNavigateLeft = ReadValue(@"KeyNavigateLeft", Keys.Left, data);
            KeyNavigateRight = ReadValue(@"KeyNavigateRight", Keys.Right, data);
            KeyNavigateUp = ReadValue(@"KeyNavigateUp", Keys.Up, data);
            KeyNavigateDown = ReadValue(@"KeyNavigateDown", Keys.Down, data);
            KeyNavigateBack = ReadValue(@"KeyNavigateBack", Keys.Escape, data);
            KeyNavigateSelect = ReadValue(@"KeyNavigateSelect", Keys.Enter, data);
            KeySkipIntro = ReadGenericKey(@"KeySkipIntro", new GenericKey { KeyboardKey = Keys.Space }, data);
            KeyPause = ReadGenericKey(@"KeyPause", new GenericKey { KeyboardKey = Keys.Escape }, data);
            KeyToggleOverlay = ReadValue(@"KeyToggleOverlay", Keys.F8, data);
            KeyToggleMirror = ReadValue(@"KeyToggleMirror", Keys.H, data);
            KeyDecreaseGameplayAudioRate = ReadValue(@"KeyDecreaseGameplayAudioRate", Keys.OemMinus, data);
            KeyIncreaseGameplayAudioRate = ReadValue(@"KeyIncreaseGameplayAudioRate", Keys.OemPlus, data);
            KeyRestartMap = ReadValue(@"KeyRestartMap", Keys.OemTilde, data);
            KeyDecreaseScrollSpeed = ReadValue(@"KeyDecreaseScrollSpeed", Keys.F3, data);
            KeyIncreaseScrollSpeed = ReadValue(@"KeyIncreaseScrollSpeed", Keys.F4, data);
            KeyDecreaseMapOffset = ReadValue(@"KeyDecreaseMapOffset", Keys.OemMinus, data);
            KeyIncreaseMapOffset = ReadValue(@"KeyIncreaseMapOffset", Keys.OemPlus, data);
            KeyResetMapOffset = ReadValue(@"KeyResetMapOffset", Keys.D0, data);
            KeyTogglePlaytestAutoplay = ReadValue(@"KeyTogglePlaytestAutoplay", Keys.Tab, data);
            KeyScoreboardVisible = ReadValue(@"KeyScoreboardVisible", Keys.Tab, data);
            KeyQuickExit = ReadValue(@"KeyQuickExit", Keys.F1, data);
            KeyScreenshot = ReadValue(@"KeyScreenshot", Keys.F12, data);
            TapToPause = ReadValue(@"TapToPause", false, data);
            KeepPlayingUponFailing = ReadValue(@"KeepPlayingUponFailing", false, data);
            ExperimentalHealth = ReadValue(@"ExperimentalHealth", false, data);
            TapToRestart = ReadValue(@"TapToRestart", false, data);
            DisplayFailedLocalScores = ReadValue(@"DisplayFailedLocalScores", true, data);
            EditorScrollSpeedKeys = ReadInt(@"EditorScrollSpeedKeys", 16, 5, 100, data);
            EditorImGuiScalePercentage = ReadInt(@"EditorImGuiScalePercentage", 100, 25, 300, data);
            V2UiScalePercentage = ReadInt(@"V2UiScalePercentage", 100, 50, 140, data);
            EditorImGuiFontSize = ReadInt(@"EditorImGuiFontSize", 16, 8, 32, data);
            EditorColorPresets = ReadValue(@"EditorColorPresets", "", data);
            EditorPlayfieldAlpha = ReadInt(@"EditorPlayfieldAlpha", 100, 0, 100, data);
            KeyEditorPausePlay = ReadValue(@"KeyEditorPausePlay", Keys.Space, data);
            KeyEditorDecreaseAudioRate = ReadValue(@"KeyEditorDecreaseAudioRate", Keys.OemMinus, data);
            KeyEditorIncreaseAudioRate = ReadValue(@"KeyEditorIncreaseAudioRate", Keys.OemPlus, data);
            InvertScrolling = ReadValue(@"InvertScrolling", false, data);
            InvertEditorScrolling = ReadValue(@"InvertEditorScrolling", true, data);
            EditorLiveMapSnap = ReadValue(@"EditorLiveMapSnap", false, data);
            EditorLiveMapOffset = ReadInt(@"EditorLiveMapOffset", 0, -200, 200, data);
            EditorLiveMapLongNote = ReadValue(@"EditorLiveMapLongNote", true, data);
            EditorLiveMapLongNoteThreshold = ReadInt(@"EditorLiveMapLongNoteThreshold", 100, 0, 1000, data);
            EditorEnableHitsounds = ReadValue(@"EditorEnableHitsounds", true, data);
            EditorEnableKeysounds = ReadValue(@"EditorEnableKeysounds", true, data);
            EditorBeatSnapColorType = ReadValue(@"EditorBeatSnapColorType", EditorBeatSnapColor.Default, data);
            EditorOnlyShowMeasureLines = ReadValue(@"EditorOnlyShowMeasureLines", false, data);
            EditorShowLaneDividerLines = ReadValue(@"EditorShowLaneDividerLines", true, data);
            EditorHitObjectsMidpointAnchored = ReadValue(@"EditorHitObjectsMidpointAnchored", false, data);
            EditorPlayMetronome = ReadValue(@"EditorPlayMetronome", true, data);
            EditorMetronomePlayHalfBeats = ReadValue(@"EditorMetronomePlayHalfBeats", false, data);
            DisplaySongTimeProgressNumbers = ReadValue(@"DisplaySongTimeProgressNumbers", true, data);
            DisplayJudgementCounter = ReadValue(@"DisplayJudgementCounter", true, data);
            HitErrorFadeTime = ReadInt(@"HitErrorFadeTime", 1000, 100, 5000, data);
            HitErrorEarlyLateWindow = ReadInt(@"HitErrorEarlyLateWindow", 10, 0, 100, data);
            ColorHitErrorByTiming = ReadValue(@"ColorHitErrorByTiming", true, data);
            SkipResultsScreenAfterQuit = ReadValue(@"SkipResultsScreenAfterQuit", false, data);
            LockWinkeyDuringGameplay = ReadValue(@"LockWinkeyDuringGameplay", true, data);
            DisplayComboAlerts = ReadValue(@"DisplayComboAlerts", true, data);
            LaneCoverTopHeight = ReadInt(@"LaneCoverTopHeight", 25, 0, 75, data);
            LaneCoverBottomHeight = ReadInt(@"LaneCoverBottomHeight", 25, 0, 75, data);
            LaneCoverTop = ReadValue(@"LaneCoverTop", false, data);
            LaneCoverBottom = ReadValue(@"LaneCoverBottom", false, data);
            UIElementsOverLaneCover = ReadValue(@"UIElementsOverLaneCover", true, data);
            ReceptorsOverLaneCover = ReadValue(@"ReceptorsOverLaneCover", false, data);
            EditorObjectColoring = ReadValue(@"EditorObjectColoring", HitObjectColoring.None, data);
            EditorColorSvLineByTimingGroup = ReadValue(@"EditorColorSVLineByTimingGroup", true, data);
            LobbyFilterHasPassword = ReadValue(@"LobbyFilterHasPassword", true, data);
            LobbyFilterFullGame = ReadValue(@"LobbyFilterFullGame", false, data);
            LobbyFilterOwnsMap = ReadValue(@"LobbyFilterOwnsMap", false, data);
            LobbyFilterHasFriends = ReadValue(@"LobbyFilterHasFriends", false, data);
            EnableBattleRoyaleBackgroundFlashing = ReadValue(@"EnableBattleRoyaleBackgroundFlashing", true, data);
            EnableBattleRoyaleAlerts = ReadValue(@"EnableBattleRoyaleAlerts", true, data);
            SelectFilterGameModeBy = ReadValue(@"SelectFilterGameModeBy", (GameMode)0, data);
            SelectMapOrigin = ReadValue(@"SelectMapOrigin", SelectionMapOriginFilter.All, data);
            DisplayUnbeatableScoresDuringGameplay = ReadValue(@"DisplayUnbeatableScoresDuringGameplay", true, data);
            ShowSpectators = ReadValue(@"ShowSpectators", true, data);
            JudgementWindows = ReadValue("JudgementWindows", "", data);
            SelectGroupMapsetsBy = ReadValue(@"SelectGroupMapsetsBy", GroupMapsetsBy.None, data);
            MusicPlayerOrderMapsBy = ReadValue(@"MusicPlayerOrderMapsBy", OrderMapsetsBy.Artist, data);
            OnlineUserListFilterType = ReadValue(@"OnlineUserListFilterType", OnlineUserListFilter.All, data);
            DisplayFriendOnlineNotifications = ReadValue(@"DisplayFriendOnlineNotifications", true, data);
            DisplaySongRequestNotifications = ReadValue(@"DisplaySongRequestNotifications", true, data);
            MultiplayerLobbyRulesetType = ReadValue(@"MultiplayerLobbyRulesetType", MultiplayerLobbyRuleset.All, data);
            MultiplayerLobbyGameModeType = ReadValue(@"MultiplayerLobbyGameModeType", MultiplayerLobbyGameMode.All, data);
            MultiplayerLobbyMapStatusType = ReadValue(@"MultiplayerLobbyMapStatusType", MultiplayerLobbyMapStatus.All, data);
            MultiplayerLobbyVisibilityType = ReadValue(@"MultiplayerLobbyVisibilityType", MultiplayerLobbyRoomVisibility.All, data);
            UseSteamWorkshopSkin = ReadValue(@"UseSteamWorkshopSkin", false, data);
            UseNewScreens = ReadValue(@"UseNewScreens", false, data);
            LowerFpsOnWindowInactive = ReadValue(@"LowerFpsOnWindowInactive", true, data);
            MuteAudioOnWindowInactive = ReadValue(@"MuteAudioOnWindowInactive", false, data);
            DownloadDisplayOwnedMapsets = ReadValue(@"DownloadDisplayOwnedMapsets", true, data);
            DownloadDisplayExplicitMapsets = ReadValue(@"DownloadDisplayExplicitMapsets", false, data);
            DownloadReverseSort = ReadValue(@"DownloadReverseSort", false, data);
            DisplayNotificationsBottomToTop = ReadValue(@"DisplayNotificationsBottomToTop", false, data);
            SelectedProfileId = ReadInt(@"SelectedProfileId", -1, -1, int.MaxValue, data);
            EditorBackgroundBrightness = ReadInt(@"EditorBackgroundBrightness", 40, 0, 100, data);
            EditorHitsoundVolume = ReadInt(@"EditorHitsoundVolume", -1, -1, 100, data);
            EditorScaleSpeedWithRate = ReadValue(@"EditorScaleSpeedWithRate", true, data);
            EditorLongNoteOpacity = ReadInt(@"EditorLongNoteOpacity", 100, 30, 100, data);
            GameplayNoteScale = ReadInt(@"GameplayNoteScale", 100, 25, 100, data);
            EditorDisplayGameplayPreview = ReadValue(@"EditorDisplayGameplayPreview", false, data);
            EditorNoteSkin = ReadValue<string>(@"EditorNoteSkin", null!, data);
            EditorPlaceObjectsOnNearestTick = ReadValue(@"EditorPlaceObjectsOnNearestTick", true, data);
            EditorInvertBeatSnapScroll = ReadValue(@"EditorInvertBeatSnapScroll", false, data);
            EditorLiveMapping = ReadValue(@"EditorLiveMapping", true, data);
            EditorAudioFilter = ReadValue(@"EditorAudioFilter", EditorPlayfieldWaveformFilter.None, data);
            EditorShowWaveform = ReadValue(@"EditorShowWaveform", true, data);
            EditorShowSpectrogram = ReadValue(@"EditorShowSpectrogram", false, data);
            EditorShowBookmarks = ReadValue(@"EditorShowBookmarks", true, data);
            EditorSpectrogramMaximumFrequency = ReadInt(@"EditorSpectrogramMaximumFrequency", 7000, 5000, 10000, data);
            EditorSpectrogramMinimumFrequency = ReadInt("EditorSpectrogramMinimumFrequency", 125, 0, 1500, data);
            EditorSpectrogramCutoffFactor = ReadValue("EditorSpectrogramCutoffFactor", 0.34f, data);
            EditorSpectrogramIntensityFactor = ReadValue("EditorSpectrogramIntensityFactor", 9.5f, data);
            EditorSpectrogramFrequencyScale = ReadValue("EditorSpectrogramFrequencyScale", EditorPlayfieldSpectrogramFrequencyScale.Linear, data);
            EditorSpectrogramFftSize = ReadInt(@"EditorSpectrumFftSize", 512, 256, 16384, data);
            EditorSpectrogramInterleaveCount = ReadInt(@"EditorSpectrogramInterleaveCount", 4, 1, 16, data);
            EditorAudioDirection = ReadValue(@"EditorAudioDirection", EditorPlayfieldWaveformAudioDirection.Both, data);
            EditorWaveformColorR = ReadInt(@"EditorWaveformColorR", 0, 0, 255, data);
            EditorWaveformColorG = ReadInt(@"EditorWaveformColorG", 200, 0, 255, data);
            EditorWaveformColorB = ReadInt(@"EditorWaveformColorB", 255, 0, 255, data);
            EditorWaveformBrightness = ReadInt(@"EditorWaveformBrightness", 50, 0, 100, data);
            EditorSpectrogramBrightness = ReadInt(@"EditorSpectrogramBrightness", 50, 0, 100, data);
            VisualOffset = ReadInt(@"VisualOffset", 0, -500, 500, data);
            TintHitLightingBasedOnJudgementColor = ReadValue(@"TintHitLightingBasedOnJudgementColor", false, data);
            Display1v1TournamentOverlay = ReadValue(@"Display1v1TournamentOverlay", true, data);
            TournamentDisplay1v1PlayfieldScores = ReadValue(@"TournamentDisplay1v1PlayfieldScores", true, data);
            ReloadSkinOnChange = ReadValue(@"ReloadSkinOnChange", false, data);
            //EnableRealtimeOnlineScoreboard = ReadValue(@"EnableRealtimeOnlineScoreboard", false, data);
            AcceptedTermsAndPrivacyPolicy = ReadValue(@"AcceptedTermsAndPrivacyPolicy", false, data);
            DisplayGameplayOverlay = ReadValue(@"DisplayGameplayOverlay", true, data);
            EnableHighProcessPriority = ReadValue(@"EnableHighProcessPriority", false, data);
            DisplayNotificationsInGameplay = ReadValue(@"DisplayNotificationsInGameplay", false, data);
            DisplayPauseWarning = ReadValue(@"DisplayPauseWarning", true, data);
            DisplayFailWarning = ReadValue(@"DisplayFailWarning", true, data);
            DisplayEpilepsyWarning = ReadValue(@"DisplayEpilepsyWarning", true, data);
            TournamentPlayer2Skin = ReadValue(@"TournamentPlayer2Skin", "", data);
            ResultGraph = ReadValue(@"ResultGraph", ResultGraphs.Deviance, data);
            AudioOutputDevice = ReadValue(@"AudioOutputDevice", "Default", data);
            PrioritizedGameMode = ReadValue(@"PrioritizedGameMode", (GameMode)0, data);
            PercyAmount = ReadInt(@"PercyAmount", 0, -50, 200, data);

            KeyLayouts = new();
            CoopKeyLayouts = new();
            ScratchKeyLayouts = new();
            PrioritizedMapDifficulty = new();
            ScrollSpeeds = new();
            ScrollDirections = new();
            ScratchLanesLeft = new();
            for (var keyCount = 1; keyCount <= ModeHelper.MaxKeyCount; keyCount++)
            {
                var mode = ModeHelper.FromKeyCount(keyCount);

                KeyLayouts.Add(mode, new List<Bindable<GenericKey>>());
                CoopKeyLayouts.Add(mode, new List<Bindable<GenericKey>>());
                for (var key = 1; key <= keyCount; key++)
                {
                    KeyLayouts[mode].Add(ReadGenericKey($"KeyMania{keyCount}K{key}", DefaultKeyLayout(mode, key - 1), data));
                    CoopKeyLayouts[mode].Add(ReadGenericKey($"KeyCoop2P{keyCount}K{key}", new GenericKey() { KeyboardKey = Keys.None }, data));
                }

                ScratchKeyLayouts.Add(mode, new List<Bindable<GenericKey>>
                {
                    ReadGenericKey($"KeyScratch{keyCount}K1", new GenericKey() { KeyboardKey = Keys.None }, data),
                    ReadGenericKey($"KeyScratch{keyCount}K2", new GenericKey() { KeyboardKey = Keys.None }, data)
                });

                PrioritizedMapDifficulty.Add(mode, ReadInt($"PrioritizedMapDifficulty{keyCount}K", 0, 0, 1000, data));

                ScrollSpeeds.Add(mode, ReadInt($"ScrollSpeed{keyCount}K", 150, 50, 1000, data));

                ScrollDirections.Add(mode, ReadValue($"ScrollDirection{keyCount}K", ScrollDirection.Down, data));

                ScratchLanesLeft.Add(mode, ReadValue($"ScratchLaneLeft{keyCount}K", true, data));
            }

            // Bind global inverted scrolling so ScrollContainers get InvertScrolling setting too
            ScrollContainer.GlobalInvertedScrolling = InvertScrolling;

            // Have to do this manually.
            if (string.IsNullOrEmpty(Username.Value))
                Username.Value = "Player";

            WriteConfigFileAsync().Wait();
        }

        /// <summary>
        ///     Reads a Bindable<T>. Works on all types.
        /// </summary>
        /// <returns></returns>
        private static Bindable<T> ReadValue<T>(string name, T defaultVal, KeyDataCollection ini)
        {
            var binded = new Bindable<T>(name, defaultVal);
            var converter = TypeDescriptor.GetConverter(typeof(T));

            // Attempt to parse the value and default it if it can't.
            try
            {
                binded.Value = (T)converter.ConvertFromString(null, CultureInfo.InvariantCulture, ini[name])!;
            }
            catch (Exception)
            {
                binded.Value = defaultVal;
            }

            binded.ValueChanged += AutoSaveConfiguration;
            return binded;
        }

        /// <summary>
        ///     Reads an Int32 to a BindableInt
        /// </summary>
        /// <param name="name"></param>
        /// <param name="defaultVal"></param>
        /// <param name="min"></param>
        /// <param name="max"></param>
        /// <param name="ini"></param>
        /// <returns></returns>
        private static BindableInt ReadInt(string name, int defaultVal, int min, int max, KeyDataCollection ini)
        {
            var binded = new BindableInt(name, defaultVal, min, max);
            binded.Value = int.TryParse(ini[name], out var value) ? value : defaultVal;
            binded.ValueChanged += AutoSaveConfiguration;
            return binded;
        }

        /// <summary>
        ///     Reads a float
        /// </summary>
        private static BindableFloat ReadFloat(string name, float defaultVal, float min, float max, KeyDataCollection ini)
        {
            var binded = new BindableFloat(name, defaultVal, min, max);
            binded.Value = float.TryParse(ini[name], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : defaultVal;
            binded.ValueChanged += AutoSaveConfiguration;
            return binded;
        }

        /// <summary>
        ///     Reads a special configuration string type. These values need to be read and written in a
        ///     certain way.
        /// </summary>
        /// <returns></returns>
        private static Bindable<string> ReadSpecialConfigType(SpecialConfigType type, string name, string defaultVal, KeyDataCollection ini)
        {
            var binded = new Bindable<string>(name, defaultVal);

            try
            {
                // Get parsed config value.
                var parsedVal = ini[name];

                switch (type)
                {
                    case SpecialConfigType.Directory:
                        if (Directory.Exists(parsedVal))
                            binded.Value = parsedVal;
                        else
                        {
                            // Make sure the default directory is created.
                            Directory.CreateDirectory(defaultVal);
                            binded.Value = defaultVal;
                        }

                        break;
                    case SpecialConfigType.Path:
                        binded.Value = File.Exists(parsedVal) ? parsedVal : defaultVal;
                        break;
                    case SpecialConfigType.Skin:
                        break;
                    default:
                        binded.Value = defaultVal;
                        break;
                }
            }
            catch (Exception)
            {
                binded.Value = defaultVal;
            }

            binded.ValueChanged += AutoSaveConfiguration;
            return binded;
        }

        /// <summary>
        ///     Reads a Bindable<GenericKey>.
        /// </summary>
        /// <returns></returns>
        private static Bindable<GenericKey> ReadGenericKey(string name, GenericKey defaultVal, KeyDataCollection ini)
        {
            var binded = new Bindable<GenericKey>(name, defaultVal);

            GenericKey key;

            if (GenericKey.TryParse(ini[name], out key))
                binded.Value = key;

            binded.ValueChanged += AutoSaveConfiguration;
            return binded;
        }

        /// <summary>
        ///     Config Autosave functionality for Bindable<T>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="d"></param>
        private static void AutoSaveConfiguration<T>(object? sender, BindableValueChangedEventArgs<T> d)
        {
            // ReSharper disable once ArrangeMethodOrOperatorBody
            CommonTaskScheduler.Add(CommonTask.WriteConfig);
        }

        internal static void WriteKeySpecific(StringBuilder sb)
        {
            for (var keyCount = 1; keyCount <= ModeHelper.MaxKeyCount; keyCount++)
            {
                var mode = ModeHelper.FromKeyCount(keyCount);
                for (var key = 1; key <= keyCount; key++)
                {
                    sb.AppendLine($"KeyMania{keyCount}K{key} = {KeyLayouts[mode][key - 1].Value}");
                    sb.AppendLine($"KeyCoop2P{keyCount}K{key} = {CoopKeyLayouts[mode][key - 1].Value}");
                }

                sb.AppendLine($"KeyScratch{keyCount}K1 = {ScratchKeyLayouts[mode][0].Value}");
                sb.AppendLine($"KeyScratch{keyCount}K2 = {ScratchKeyLayouts[mode][1].Value}");

                sb.AppendLine($"PrioritizedMapDifficulty{keyCount}K = {PrioritizedMapDifficulty[mode].Value}");

                sb.AppendLine($"ScrollSpeed{keyCount}K = {ScrollSpeeds[mode].Value}");
                sb.AppendLine($"ScrollDirection{keyCount}K = {ScrollDirections[mode].Value}");

                sb.AppendLine($"ScratchLaneLeft{keyCount}K = {ScratchLanesLeft[mode].Value}");
            }
        }

        /// <summary>
        ///     Takes all of the current values from the ConfigManager class and creates a file with them.
        ///     This will automatically be called whenever a configuration value is changed in the code.
        /// </summary>
        internal static async Task WriteConfigFileAsync()
        {
            // Tracks the number of attempts to write the file it has made.
            var attempts = 0;

            var sb = new StringBuilder();

            // Top file information
            // sb.AppendLine("; Quaver Configuration File");
            sb.AppendLine("; Last Updated On: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();
            sb.AppendLine("[Config]");
            sb.AppendLine("; Quaver Configuration Values");

            // For every line we want to append "PropName = PropValue" to the string
            foreach (var prop in typeof(ConfigManager).GetProperties(BindingFlags.Static | BindingFlags.NonPublic))
            {
                if (prop.GetCustomAttribute<IgnoreWriteAttribute>() != null)
                    continue;

                try
                {
                    sb.AppendLine(prop.Name + " = " + prop.GetValue(null));
                }
                catch (Exception)
                {
                    sb.AppendLine(prop.Name + " = ");
                }
            }

            WriteKeySpecific(sb);

            try
            {
                // Create a new stream
                var sw = new StreamWriter(_gameDirectory + "/quaver.cfg")
                {
                    AutoFlush = true
                };

                // Write to file and close it.;
                await sw.WriteLineAsync(sb.ToString());
                sw.Close();

                FirstWrite = false;
            }
            catch (Exception)
            {
                // Try to write the file again 3 times.
                while (attempts != 2)
                {
                    attempts++;

                    // Create a new stream
                    var sw = new StreamWriter(_gameDirectory + "/quaver.cfg")
                    {
                        AutoFlush = true
                    };

                    // Write to file and close it.
                    await sw.WriteLineAsync(sb.ToString());
                    sw.Close();
                }

                // If too many attempts were made.
                if (attempts == 2)
                    Logger.Error("Too many write attempts to the config file have been made.", LogType.Runtime);
            }

            LastWrite = GameBase.Game?.TimeRunning ?? -1;
        }

        /// <summary>
        ///     Checks if the file is ready to be written to.
        /// </summary>
        /// <param name="sFilename"></param>
        /// <returns></returns>
        public static bool IsFileReady(string sFilename)
        {
            // If the file can be opened for exclusive access it means that the file
            // is no longer locked by another process.
            try
            {
                using (var inputStream = File.Open(sFilename, FileMode.Open, FileAccess.Read, FileShare.None))
                    return (inputStream.Length > 0);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>
    ///     Enum containing special config types. We want to read and default these in
    ///     a very particular way.
    /// </summary>
    internal enum SpecialConfigType
    {
        Directory,
        Path,
        Skin
    }

    /// <summary>
    ///     Enum containing a number representation of the default skins we have available
    /// </summary>
    public enum DefaultSkins
    {
        Arrow,
        Bar,
        Circle,
    }

    internal sealed class IgnoreWriteAttribute : Attribute { }
}
