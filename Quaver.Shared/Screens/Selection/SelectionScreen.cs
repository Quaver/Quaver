using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Discord;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Graphics.Transitions;
using Quaver.Shared.Input.Global;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Modifiers.Mods;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Edit;
using Quaver.Shared.Screens.Loading;
using Quaver.Shared.Screens.Main;
using Quaver.Shared.Screens.Multi;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Dialogs;
using Quaver.Shared.Screens.Selection.UI.FilterPanel.Search;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Selection.UI.Maps;
using Quaver.Shared.Screens.Selection.UI.Mapsets;
using Quaver.Shared.Screens.Tournament;
using Quaver.Shared.Skinning;
using Wobble;
using Wobble.Audio.Tracks;
using Wobble.Bindables;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;
using Wobble.Logging;

namespace Quaver.Shared.Screens.Selection
{
    public sealed class SelectionScreen : QuaverScreen, IHasLeftPanel, ISelectionScreenState
    {
        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override QuaverScreenType Type { get; } = QuaverScreenType.Select;

        /// <summary>
        ///     If the user is in multiplayer, this is the current screen
        /// </summary>
        public bool IsMultiplayer { get; }

        /// <summary>
        ///     Stores the currently available mapsets to play in the screen
        /// </summary>
        public Bindable<List<Mapset>> AvailableMapsets { get; private set; }

        /// <summary>
        ///    The user's search term/query
        /// </summary>
        public Bindable<string> CurrentSearchQuery { get; private set; } = null!;

        /// <summary>
        ///     The currently active panel on the left side of the screen
        /// </summary>
        public Bindable<SelectContainerPanel> ActiveLeftPanel { get; set; } = null!;

        /// <summary>
        ///     The currently active scroll container on the right-side of the screen
        /// </summary>
        public Bindable<SelectScrollContainerType> ActiveScrollContainer { get; private set; } = null!;

        SelectScrollContainerType ISelectionScreenState.ActiveScrollContainer => ActiveScrollContainer.Value;

        SelectContainerPanel ISelectionScreenState.ActiveLeftPanel => ActiveLeftPanel.Value;

        /// <summary>
        /// </summary>
        private Random Rng { get; } = new Random();

        /// <summary>
        ///     The panel that should be active when the screen is initialized.
        /// </summary>
        private SelectContainerPanel InitialActiveLeftPanel { get; }

        /// <summary>
        ///     The scroll container that should be active when the screen is initialized.
        /// </summary>
        private SelectScrollContainerType? InitialActiveScrollContainer { get; }

        /// <summary>
        ///     Contains the currently history of the random maps
        /// </summary>
        public Stack<Map> RngHistory { get; set; } = new Stack<Map>();

        /// <summary>
        ///     Invoked when a random mapset has been selected
        /// </summary>
        public static event EventHandler<RandomMapsetSelectedEventArgs>? RandomMapsetSelected;

        /// <summary>
        ///     If the user is currently exporting a mapset
        /// </summary>
        private bool IsExportingMapset { get; set; }

        /// <summary>
        ///     Keeps track of if the user is play testing in the map preview
        /// </summary>
        public Bindable<bool> IsPlayTestingInPreview { get; private set; } = null!;

        private GlobalInputScopeToken GlobalInputToken { get; }

        private class Token(SelectionScreen screen) : GlobalInputScopeToken
        {
            public override GlobalInputScope Scope => GlobalInputScope.Selection;

            public override GlobalInputHandleResult Handle(GlobalKeybindActions action, bool isKeyPress = true,
                bool isRelease = false) => screen.HandleGlobalInputAction(action, isKeyPress, isRelease);
        }

        /// <summary>
        /// </summary>
        public SelectionScreen(SelectScrollContainerType? activeScrollContainer = null,
            SelectContainerPanel activeLeftPanel = SelectContainerPanel.Leaderboard)
        {
            InitialActiveScrollContainer = activeScrollContainer;
            InitialActiveLeftPanel = activeLeftPanel;
            IsMultiplayer = OnlineManager.CurrentGame != null;

            // The paused modifier is gameplay-only state and should never persist into song select.
            if (ModManager.IsActivated(ModIdentifier.Paused))
                ModManager.RemoveMod(ModIdentifier.Paused);

            if (IsMultiplayer)
                OnlineManager.Client?.SetGameCurrentlySelectingMap(true);
            else
                SetRichPresence();

            var pendingPlaylist = PlaylistManager.ConsumePendingPlaylistToOpen();
            var hasPendingPlaylist = pendingPlaylist != null && PlaylistManager.Playlists.Contains(pendingPlaylist);
            if (hasPendingPlaylist)
            {
                ConfigManager.SelectGroupMapsetsBy.Value = GroupMapsetsBy.Playlists;
                PlaylistManager.Selected.Value = pendingPlaylist!;
            }

            InitializeSearchQueryBindable();
            if (hasPendingPlaylist)
            {
                CurrentSearchQuery!.Value = string.Empty;
                FilterPanelSearchBox.PreviousSearchTerm = string.Empty;
            }

            InitializeAvailableMapsetsBindable();
            InitializeActiveLeftPanelBindable();
            InitializeActiveScrollContainerBindable();
            InitializeTestPlayingBindable();
            InitializeSelectedPlaylist();

            // Do initial filtering of mapsets for the screen
            AvailableMapsets!.Value = MapsetHelper.FilterMapsets(CurrentSearchQuery!);

            MapManager.MapsetDeleted += OnMapsetDeleted;
            MapManager.MapDeleted += OnMapDeleted;
            MapManager.MapUpdated += OnMapUpdated;
            MapManager.SongRequestPlayed += OnSongRequestPlayed;
            MapManager.Selected.ValueChanged += OnSelectedMapChangedForStreamerFiles;
            ConfigManager.AutoLoadOsuBeatmaps.ValueChanged += OnAutoLoadOsuBeatmapsChanged;

            MapLoadingScreen.QueueStreamerFilesWrite();

            View = new SelectionScreenView(this);
            GlobalInputToken = new Token(this);
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void OnFirstUpdate()
        {
            GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;
            FadeAudioTrackIn();

            SkinManager.StartWatching();
            ScreenExiting += (_, _) => SkinManager.StopWatching();

            base.OnFirstUpdate();
        }

        /// <inheritdoc />
        /// <summary>
        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        public override void Update(GameTime gameTime)
        {
            if (!Exiting)
                GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;

            HandleInput(gameTime);
            base.Update(gameTime);
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            CurrentSearchQuery?.Dispose();
            AvailableMapsets?.Dispose();
            ActiveLeftPanel?.Dispose();
            ActiveScrollContainer?.Dispose();
            IsPlayTestingInPreview?.Dispose();
            GlobalInputToken.Dispose();
            RandomMapsetSelected = null!;
            MapManager.MapsetDeleted -= OnMapsetDeleted;
            MapManager.MapDeleted -= OnMapDeleted;
            MapManager.MapUpdated -= OnMapUpdated;
            MapManager.SongRequestPlayed -= OnSongRequestPlayed;
            MapManager.Selected.ValueChanged -= OnSelectedMapChangedForStreamerFiles;
            SkinManager.StopWatching();

            // ReSharper disable once DelegateSubtraction
            ConfigManager.AutoLoadOsuBeatmaps.ValueChanged -= OnAutoLoadOsuBeatmapsChanged;

            base.Destroy();
        }

        /// <summary>
        ///     Initializes the bindable which stores the user's search query <see cref="CurrentSearchQuery"/>
        /// </summary>
        private void InitializeSearchQueryBindable()
            => CurrentSearchQuery = new Bindable<string>(null!) { Value = FilterPanelSearchBox.PreviousSearchTerm };

        /// <summary>
        ///     Initializes the bindable which stores the available mapsets for the screen <see cref="AvailableMapsets"/>
        /// </summary>
        private void InitializeAvailableMapsetsBindable()
            => AvailableMapsets = new Bindable<List<Mapset>>(null!) { Value = new List<Mapset>() };

        /// <summary>
        ///     Initializes the bindable which keeps track of which panel on the left side of the screen is active
        /// </summary>
        private void InitializeActiveLeftPanelBindable()
        {
            ActiveLeftPanel = new Bindable<SelectContainerPanel>(SelectContainerPanel.Leaderboard)
            {
                Value = InitialActiveLeftPanel
            };
        }

        /// <summary>
        ///     Initializes the bindable which keeps track of which scroll container is active
        /// </summary>
        private void InitializeActiveScrollContainerBindable()
        {
            ActiveScrollContainer = new Bindable<SelectScrollContainerType>(SelectScrollContainerType.Mapsets)
            {
                Value = SelectScrollContainerType.Mapsets
            };

            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists)
                ActiveScrollContainer.Value = SelectScrollContainerType.Playlists;

            // If the user is playing maps from a playlist, then automatically use the mapset container
            // this is except when the selected playlist has no maps
            if (PlaylistManager.Selected.Value != null && ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists
                && PlaylistManager.Selected.Value.Maps.Count > 0)
                ActiveScrollContainer.Value = SelectScrollContainerType.Mapsets;

            if (InitialActiveScrollContainer.HasValue)
                ActiveScrollContainer.Value = InitialActiveScrollContainer.Value;
        }

        /// <summary>
        ///     Initializes the bindable that determines if we're currently play testing
        /// </summary>
        /// <exception cref="NotImplementedException"></exception>
        private void InitializeTestPlayingBindable()
            => IsPlayTestingInPreview = new Bindable<bool>(false) { Value = false };

        /// <summary>
        ///     Switches to the playlists tab and opens a newly imported playlist.
        /// </summary>
        internal void FocusImportedPlaylist(Playlist playlist)
        {
            if (Exiting || playlist == null)
                return;

            View?.Container?.AddScheduledUpdate(() =>
            {
                if (Exiting || !PlaylistManager.Playlists.Contains(playlist))
                    return;

                ConfigManager.SelectGroupMapsetsBy.Value = GroupMapsetsBy.Playlists;
                PlaylistManager.Selected.Value = playlist;
                CurrentSearchQuery!.Value = string.Empty;
                FilterPanelSearchBox.PreviousSearchTerm = string.Empty;
                ActiveScrollContainer.Value = playlist.Maps.Count > 0
                    ? SelectScrollContainerType.Mapsets
                    : SelectScrollContainerType.Playlists;
                AvailableMapsets!.Value = MapsetHelper.FilterMapsets(CurrentSearchQuery!);
            });
        }

        /// <summary>
        ///     If the initial playlist is null this will set it apporpriately
        /// </summary>
        private void InitializeSelectedPlaylist()
        {
            if (PlaylistManager.Selected.Value == null && PlaylistManager.Playlists.Count != 0)
                PlaylistManager.Selected.Value = PlaylistManager.Playlists.First();
        }

        /// <summary>
        ///     Handles all input for the screen
        /// </summary>
        /// <param name="gameTime"></param>
        private void HandleInput(GameTime gameTime)
        {
            if (Exiting)
                return;

            if (DialogManager.Dialogs.Count != 0)
                return;

            HandleThumb1MouseButtonClick();

            if (ActiveLeftPanel.Value == SelectContainerPanel.Leaderboard)
                HandleKeyPressTab();
        }

        /// <summary>
        ///     Toggles the modifier panel.
        /// </summary>
        private void ToggleModifiersPanel()
        {
            if (ActiveLeftPanel.Value == SelectContainerPanel.Modifiers)
                ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
            else
                ActiveLeftPanel.Value = SelectContainerPanel.Modifiers;
        }

        /// <summary>
        ///     Selects a random map or the previous random map.
        /// </summary>
        /// <param name="action"></param>
        private void HandleSelectRandomMapAction(GlobalKeybindActions action)
        {
            switch (action)
            {
                case GlobalKeybindActions.SelectionSelectPreviousRandomMap:
                    SelectPrevRandomMap();
                    break;
                case GlobalKeybindActions.SelectionSelectRandomMap:
                    SelectRandomMap();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }
        }

        /// <summary>
        ///    Toggles the map preview panel.
        /// </summary>
        private void ToggleMapPreviewPanel()
        {
            if (KeyboardManager.IsCtrlDown())
                return;

            if (ActiveLeftPanel.Value == SelectContainerPanel.MapPreview)
                ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
            else
                ActiveLeftPanel.Value = SelectContainerPanel.MapPreview;
        }

        /// <summary>
        /// </summary>
        private void ToggleUserProfilePanel()
        {
            if (KeyboardManager.IsCtrlDown())
                return;

            if (ActiveLeftPanel.Value == SelectContainerPanel.UserProfile)
                ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
            else
                ActiveLeftPanel.Value = SelectContainerPanel.UserProfile;
        }

        /// <summary>
        ///		Prompts the user to begin a force refresh for mapsets.
        ///	</summary>
        private void HandleRefreshAction()
        {
            if (KeyboardManager.IsCtrlDown())
                return;

            DialogManager.Show(new RefreshDialog());
        }

        /// <summary>
        ///     Handles song selection confirmation.
        /// </summary>
        private void HandleNavigateSelectAction()
        {
            if (KeyboardManager.IsAltDown())
                return;

            switch (ActiveScrollContainer.Value)
            {
                case SelectScrollContainerType.Mapsets:
                    if (MapsetHelper.IsSingleDifficultySorted())
                        ExitToGameplay();
                    else
                        ActiveScrollContainer.Value = SelectScrollContainerType.Maps;
                    break;
                case SelectScrollContainerType.Maps:
                    ExitToGameplay();
                    break;
                case SelectScrollContainerType.Playlists:
                    ActiveScrollContainer.Value = SelectScrollContainerType.Mapsets;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        /// <summary>
        ///     Handles when the user presses the tab key
        /// </summary>
        public static void HandleKeyPressTab()
        {
            if (!KeyboardManager.IsUniqueKeyPress(Keys.Tab))
                return;

            var index = (int)ConfigManager.LeaderboardSection.Value;
            var length = Enum.GetNames(typeof(LeaderboardType)).Length;

            int newIndex;
            if (KeyboardManager.IsShiftDown())
            {
                if (index - 1 >= 0)
                    newIndex = index - 1;
                else
                    newIndex = length - 1;
            }
            else
            {
                if (index + 1 < length)
                    newIndex = index + 1;
                else
                    newIndex = 0;
            }

            ConfigManager.LeaderboardSection.Value = (LeaderboardType)newIndex;
        }

        private GlobalInputHandleResult HandleGlobalInputAction(GlobalKeybindActions action,
            bool isKeyPress = true, bool isRelease = false)
        {
            if (Exiting || DialogManager.Dialogs.Count != 0 || !isKeyPress || isRelease)
                return GlobalInputHandleResult.Pass;

            switch (action.BaseWithLayer())
            {
                case GlobalKeybindActions.Back:
                    HandleBackAction();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.NavigateSelect:
                    HandleNavigateSelectAction();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.SelectionToggleModifiers:
                    ToggleModifiersPanel();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.SelectionSelectRandomMap:
                    HandleSelectRandomMapAction(action);
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.SelectionToggleMapPreview:
                    ToggleMapPreviewPanel();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.SelectionToggleUserProfile:
                    ToggleUserProfilePanel();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.SelectionRefresh:
                    HandleRefreshAction();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.IncreaseRate:
                    ModManager.AddSpeedMods(GetNextRate(
                        !action.HasFlag(GlobalKeybindActions.Reverse),
                        action.HasFlag(GlobalKeybindActions.Small)));
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.TogglePitch:
                    ConfigManager.Pitched.Value = !ConfigManager.Pitched.Value;
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.RemoveMods:
                    ModManager.RemoveAllMods();
                    return GlobalInputHandleResult.Consumed;
                case GlobalKeybindActions.ToggleMirror:
                    if (ModManager.IsActivated(ModIdentifier.Mirror))
                        ModManager.RemoveMod(ModIdentifier.Mirror);
                    else
                        ModManager.AddMod(ModIdentifier.Mirror);
                    return GlobalInputHandleResult.Consumed;
                default:
                    return GlobalInputHandleResult.Pass;
            }
        }

        /// <summary>
        ///     Handles when the user clicks the thumb1 mouse button.
        ///     If the user has the maps container open, this'll bring back the mapset container
        /// </summary>
        private void HandleThumb1MouseButtonClick()
        {
            if (!MouseManager.IsUniqueClick(MouseButton.Thumb1))
                return;

            var view = (SelectionScreenView)View;

            switch (ActiveScrollContainer.Value)
            {
                case SelectScrollContainerType.Mapsets:
                    if (ConfigManager.SelectGroupMapsetsBy.Value != GroupMapsetsBy.Playlists)
                        return;

                    if (!view.MapsetContainer.IsHovered())
                        return;

                    ActiveScrollContainer.Value = SelectScrollContainerType.Playlists;
                    break;
                case SelectScrollContainerType.Maps:
                    if (!view.MapContainer.IsHovered())
                        return;

                    ActiveScrollContainer.Value = SelectScrollContainerType.Mapsets;
                    break;
                case SelectScrollContainerType.Playlists:
                    return;
            }
        }

        /// <summary>
        ///     Handles the back button action
        /// </summary>
        public void HandleBackAction()
        {
            switch (ActiveLeftPanel.Value)
            {
                case SelectContainerPanel.Leaderboard:
                case SelectContainerPanel.MapPreview:
                    if (ActiveScrollContainer.Value == SelectScrollContainerType.Maps)
                    {
                        ActiveScrollContainer.Value = SelectScrollContainerType.Mapsets;
                        return;
                    }

                    if (ActiveScrollContainer.Value == SelectScrollContainerType.Mapsets &&
                        ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists)
                    {
                        ActiveScrollContainer.Value = SelectScrollContainerType.Playlists;
                        return;
                    }

                    if (ActiveLeftPanel.Value == SelectContainerPanel.Leaderboard)
                        ExitToMenu();

                    if (ActiveLeftPanel.Value == SelectContainerPanel.MapPreview)
                        ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
                    break;
                default:
                    ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
                    break;
            }
        }

        /// <summary>
        ///     Gets the adjacent rate value.
        ///
        ///     For example, if the current rate is 1.0x, the adjacent value would be either 0.95x or 1.1x,
        ///     depending on the argument.
        /// </summary>
        /// <param name="faster">If true, returns the higher rate, otherwise the lower rate.</param>
        /// <param name="forceHalfRate"></param>
        /// <returns></returns>
        public static float GetNextRate(bool faster, bool forceHalfRate = false)
        {
            var current = ModHelper.GetRateFromMods(ModManager.Mods);
            var adjustment = 0.1f;

            // ReSharper disable once CompareOfFloatsByEqualityOperator
            if (current < 1.0f || forceHalfRate || current == 1.0f && !faster)
                adjustment = 0.05f;

            var next = current + adjustment * (faster ? 1f : -1f);
            next = Math.Clamp(next, ModSpeed.MinSpeed, ModSpeed.MaxSpeed);
            return (float)Math.Round(next, 2);
        }

        /// <summary>
        ///     Fades the track back to the config setting
        /// </summary>
        private void FadeAudioTrackIn()
        {
            if (ConfigManager.VolumeMusic == null)
                return;

            if (AudioEngine.Track != null && AudioEngine.Track.IsPlaying)
                AudioEngine.Track?.Fade(100, 300);
        }

        /// <summary>
        ///     Undoes the random map choice
        /// </summary>
        public void SelectPrevRandomMap()
        {
            if (AvailableMapsets.Value.Count == 0)
                return;

            if (RngHistory.Count == 0)
                return;

            var map = RngHistory.Pop();
            var index = AvailableMapsets.Value.FindIndex(0, AvailableMapsets.Value.Count, x => x.Maps.Contains(map));

            while (index == -1)
            {
                if (RngHistory.Count == 0)
                    return;

                map = RngHistory.Pop();
                index = AvailableMapsets.Value.FindIndex(0, AvailableMapsets.Value.Count, x => x.Maps.Contains(map));
            }

            MapManager.Selected.Value = map;
            RandomMapsetSelected?.Invoke(this, new RandomMapsetSelectedEventArgs(map.Mapset, index));

        }

        /// <summary>
        ///     Selects a random map
        /// </summary>
        public void SelectRandomMap()
        {
            if (AvailableMapsets.Value.Count == 0)
                return;

            ActiveScrollContainer.Value = SelectScrollContainerType.Mapsets;

            var index = Rng.Next(AvailableMapsets.Value.Count);
            var mapIndex = Rng.Next(AvailableMapsets.Value[index].Maps.Count);

            RngHistory.Push(MapManager.Selected.Value);
            MapManager.Selected.Value = AvailableMapsets.Value[index].Maps[mapIndex];
            RandomMapsetSelected?.Invoke(this, new RandomMapsetSelectedEventArgs(AvailableMapsets.Value[index], index));
        }

        /// <summary>
        ///     Exits the screen to gameplay
        /// </summary>
        public void ExitToGameplay()
        {
            if (MapManager.Selected.Value == null)
                return;

            if (OnlineManager.CurrentGame != null)
            {
                SelectMultiplayerMap();
                return;
            }

            if (SkinManager.Skin.SoundSelect != null)
            {
                AudioEngine.Track.Pause();
                SkinManager.Skin.SoundSelect.CreateChannel().Play();
            }

            if (OnlineManager.IsSpectatingSomeone)
                OnlineManager.Client?.StopSpectating();

            if (ModManager.IsActivated(ModIdentifier.Coop))
            {
                Exit(() => new TournamentScreen(2));
                return;
            }
            Exit(() => QuaverScreenFactory.CreateMapLoading(new List<Score>()));
        }

        /// <summary>
        ///     Exits the current screen back to menu
        /// </summary>
        public void ExitToMenu()
        {
            Exit(() =>
            {
                if (IsMultiplayer)
                {
                    OnlineManager.Client?.SetGameCurrentlySelectingMap(false);
                    return QuaverScreenFactory.CreateMultiplayerGame();
                }

                return QuaverScreenFactory.CreateMainMenu();
            });
        }

        /// <summary>
        ///     Exits the current screen and goes to the editor
        /// </summary>
        public void ExitToEditor()
        {
            if (MapManager.Selected.Value == null)
                return;

            if (AudioEngine.Track != null && !AudioEngine.Track.IsStopped)
                AudioEngine.Track.Stop();

            if (OnlineManager.CurrentGame != null)
            {
                NotificationManager.Show(NotificationLevel.Error, "You cannot use the editor while playing multiplayer.");
                return;
            }

            if (OnlineManager.IsSpectatingSomeone)
                OnlineManager.Client?.StopSpectating();

            try
            {
                IAudioTrack track;

                try
                {
                    track = new AudioTrack(MapManager.GetAudioPath(MapManager.Selected.Value), false, false);
                }
                catch (Exception)
                {
                    track = new AudioTrackVirtual(MapManager.Selected.Value.SongLength + 5000);
                }

                ModManager.RemoveAllMods();
                Exit(() => new EditScreen(MapManager.Selected.Value, track));
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                NotificationManager.Show(NotificationLevel.Error, "Failed to load the editor with this map!");
            }
        }

        /// <summary>
        ///     Handles the selection of multiplayer maps
        /// </summary>
        private void SelectMultiplayerMap()
        {
            var map = MapManager.Selected.Value;

            if (!CheckMultiplayerDifficultyRange())
                return;

            if (!CheckMultiplayerSongLength())
                return;

            if (!CheckMultiplayerGameMode())
                return;

            if (!CheckMultiplayerLongNotePercentage())
                return;

            // Start the fade out early to make it look like the screen is loading
            Transitioner.FadeIn();

            ThreadScheduler.Run(() =>
            {
                OnlineManager.Client.ChangeMultiplayerGameMap(map.Md5Checksum, map.MapId,
                    map.MapSetId, map.ToString(), (byte)map.Mode, map.DifficultyFromMods(ModManager.Mods),
                    map.GetDifficultyRatings(), map.GetJudgementCount(), MapManager.Selected.Value.GetAlternativeMd5());

                OnlineManager.Client.SetGameCurrentlySelectingMap(false);

                Exit(() => QuaverScreenFactory.CreateMultiplayerGame());
            });
        }

        /// <summary>
        /// </summary>
        /// <returns></returns>
        private bool CheckMultiplayerDifficultyRange()
        {
            var diff = MapManager.Selected.Value.DifficultyFromMods(ModManager.Mods);

            // Prevent host from picking a map not within difficulty range
            if (diff < OnlineManager.CurrentGame.MinimumDifficultyRating || diff > OnlineManager.CurrentGame.MaximumDifficultyRating)
            {
                NotificationManager.Show(NotificationLevel.Error,
                    $"Difficulty rating must be between {OnlineManager.CurrentGame.MinimumDifficultyRating} " +
                    $"and {OnlineManager.CurrentGame.MaximumDifficultyRating} for this multiplayer match!");

                return false;
            }

            return true;
        }

        /// <summary>
        ///     Checks if the host is selecting a map that fits the length criteria
        /// </summary>
        /// <returns></returns>
        private bool CheckMultiplayerSongLength()
        {
            var length = MapManager.Selected.Value.SongLength * ModHelper.GetRateFromMods(ModManager.Mods) / 1000;

            // Pevent host from picking a map not in max song length range
            if (length > OnlineManager.CurrentGame.MaximumSongLength)
            {
                NotificationManager.Show(NotificationLevel.Error,
                    $"The maximum length allowed for this multiplayer match is: {OnlineManager.CurrentGame.MaximumSongLength} seconds");

                return false;
            }

            return true;
        }

        /// <summary>
        ///     Checks if the host is selecting a map that fits the game mode criteria
        /// </summary>
        /// <returns></returns>
        private bool CheckMultiplayerGameMode()
        {
            // Prevent disallowed game modes from being selected
            if (!OnlineManager.CurrentGame.AllowedGameModes.Contains((byte)MapManager.Selected.Value.Mode))
            {
                NotificationManager.Show(NotificationLevel.Error, "You cannot pick maps of this game mode in this multiplayer match!");
                return false;
            }

            return true;
        }

        /// <summary>
        ///     Checks if the host is selecting a map within the LN% range
        /// </summary>
        /// <returns></returns>
        private bool CheckMultiplayerLongNotePercentage()
        {
            var map = MapManager.Selected.Value;

            // Prevent maps not in range of the minimum and maximum LN%
            if (map.LNPercentage < OnlineManager.CurrentGame.MinimumLongNotePercentage || map.LNPercentage > OnlineManager.CurrentGame.MaximumLongNotePercentage)
            {
                NotificationManager.Show(NotificationLevel.Error,
                    $"You cannot select this map. The long note percentage must be between " +
                    $"{OnlineManager.CurrentGame.MinimumLongNotePercentage}%-{OnlineManager.CurrentGame.MaximumLongNotePercentage}% " +
                                                                  $"for this multiplayer match.");

                return false;
            }

            return true;
        }

        /// <summary>
        ///     Exports the current mapset to a zip file and opens it in the file manager
        /// </summary>
        public void ExportSelectedMapset()
        {
            if (MapManager.Selected.Value == null)
                return;

            if (IsExportingMapset)
            {
                NotificationManager.Show(NotificationLevel.Warning, "Slow down! You must wait for your previous mapset to export");
                return;
            }

            IsExportingMapset = true;

            ThreadScheduler.Run(() =>
            {
                NotificationManager.Show(NotificationLevel.Info, "Exporting mapset to zip archive. Please wait!");

                MapManager.Selected.Value.Mapset.ExportToZip();
                IsExportingMapset = false;

                NotificationManager.Show(NotificationLevel.Success,
                    $"Successfully exported {MapManager.Selected.Value.Mapset.Artist} - {MapManager.Selected.Value.Mapset.Title}!");
            });
        }

        /// <summary>
        /// </summary>
        private void SetRichPresence()
        {
            DiscordHelper.Presence.PartySize = 0;
            DiscordHelper.Presence.PartyMax = 0;
            DiscordHelper.Presence.StartTimestamp = 0;
            DiscordHelper.Presence.EndTimestamp = 0;
            DiscordHelper.Presence.LargeImageText = OnlineManager.GetRichPresenceLargeKeyText(ConfigManager.SelectedGameMode.Value);
            DiscordHelper.Presence.SmallImageKey = ModeHelper.ToShortHand(ConfigManager.SelectedGameMode.Value).ToLower();
            DiscordHelper.Presence.SmallImageText = ModeHelper.ToLongHand(ConfigManager.SelectedGameMode.Value);

            Helpers.RichPresenceHelper.UpdateRichPresence("In the menus", "Selecting a song");
        }

        /// <summary>
        ///     When a mapset has been deleted, refilter the mapsets
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnMapsetDeleted(object? sender, MapsetDeletedEventArgs e)
        {
            ThreadScheduler.Run(() =>
            {
                var index = 0;

                if (e.Index == -1)
                    index = 0;

                if (e.Index - 1 >= 0)
                    index = e.Index - 1;

                lock (AvailableMapsets.Value)
                    AvailableMapsets!.Value = MapsetHelper.FilterMapsets(CurrentSearchQuery!);

                if (TryShowPlaylistListOnEmptyPlaylist())
                    return;

                // Change the map
                if (index >= 0 && index < AvailableMapsets.Value.Count)
                {
                    MapManager.SelectMapFromMapset(AvailableMapsets.Value[index]);
                    ShowActiveScrollContainer();
                    return;
                }

                // Stop the current track if there are no more mapsets left
                lock (AudioEngine.Track)
                {
                    if (AudioEngine.Track.IsDisposed && !AudioEngine.Track.IsStopped)
                        AudioEngine.Track.Dispose();
                }
            });
        }

        /// <summary>
        ///     Called when a map has been deleted
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnMapDeleted(object? sender, MapDeletedEventArgs e)
        {
            ThreadScheduler.Run(() =>
            {
                lock (AvailableMapsets.Value)
                    AvailableMapsets!.Value = MapsetHelper.FilterMapsets(CurrentSearchQuery!);

                if (TryShowPlaylistListOnEmptyPlaylist())
                    return;

                var mapsetIndex = AvailableMapsets.Value.FindIndex(x => x.Maps.Contains(e.Map));

                if (mapsetIndex == -1 && AvailableMapsets.Value.Count != 0)
                {
                    MapManager.SelectMapFromMapset(AvailableMapsets.Value.First());
                    ShowActiveScrollContainer();
                    return;
                }

                // Stop the current track if there are no more mapsets left
                lock (AudioEngine.Track)
                {
                    if (AudioEngine.Track.IsDisposed && !AudioEngine.Track.IsStopped)
                        AudioEngine.Track.Dispose();
                }
            });
        }

        /// <summary>
        ///     Returns to the playlist list when deletion emptied the selected playlist.
        /// </summary>
        /// <returns></returns>
        private bool TryShowPlaylistListOnEmptyPlaylist()
        {
            if (ConfigManager.SelectGroupMapsetsBy.Value != GroupMapsetsBy.Playlists ||
                PlaylistManager.Selected.Value?.Maps.Count != 0)
                return false;

            View.Container.AddScheduledUpdate(() =>
                ActiveScrollContainer.Value = SelectScrollContainerType.Playlists);
            return true;
        }

        /// <summary>
        ///     Moves the active scroll container back on-screen after the mapset list has been refreshed.
        /// </summary>
        private void ShowActiveScrollContainer() => View.Container.AddScheduledUpdate(ActiveScrollContainer.TriggerChange);

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnMapUpdated(object? sender, MapUpdatedEventArgs e) => AvailableMapsets.Value = MapsetHelper.FilterMapsets(CurrentSearchQuery);

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnSongRequestPlayed(object? sender, SongRequestPlayedEventArgs e)
        {
            ThreadScheduler.Run(() =>
            {
                MapManager.Selected.Value = e.Map;

                lock (AvailableMapsets.Value)
                    AvailableMapsets!.Value = MapsetHelper.FilterMapsets(CurrentSearchQuery!);
            });
        }

        /// <summary>
        ///     Writes the streamer "Now Playing" files when the selected song changes.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnSelectedMapChangedForStreamerFiles(object? sender, BindableValueChangedEventArgs<Map> e)
            => MapLoadingScreen.QueueStreamerFilesWrite(250);

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        /// <exception cref="NotImplementedException"></exception>
        private void OnAutoLoadOsuBeatmapsChanged(object? sender, BindableValueChangedEventArgs<bool> e)
            => Exit(() => QuaverScreenFactory.CreateImporting(null, true),
                transitionMode: ScreenTransitionMode.CapturedBackdrop);

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <returns></returns>
        public override UserClientStatus GetClientStatus() => new UserClientStatus(ClientStatus.Selecting, -1, "", 0, "", 0);
    }
}
