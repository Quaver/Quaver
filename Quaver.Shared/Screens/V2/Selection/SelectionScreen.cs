using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Assets;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Discord;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Graphics.Transitions;
using Quaver.Shared.Input.Global;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Modifiers.Mods;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Loading;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.Components;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Dialogs;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Selection.UI.Mapsets;
using Quaver.Shared.Screens.Edit;
using Quaver.Shared.Screens.Tournament;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Audio.Tracks;
using Wobble.Bindables;
using Wobble.Graphics.Animations;
using Wobble.Graphics.UI;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Navigation;
using Wobble.Input;
using Wobble.Logging;
using Wobble.Managers;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Selection
{
    /// <summary>
    ///     Owns Song Select V2 state, input handling, map selection and gameplay navigation
    /// </summary>
    internal sealed class SelectionScreen : SkinV2Screen, IHasLeftPanel, ISelectionScreenState
    {
        private const double DifficultyFilterDebounceMilliseconds = 200;

        internal const float MinimumDifficultyGap = 5f;

        public override QuaverScreenType Type { get; } = QuaverScreenType.Select;

        internal List<Mapset> AvailableMapsets { get; private set; } = null!;
        internal List<Playlist> AvailablePlaylists { get; private set; } = new();
        internal Playlist OpenedPlaylist { get; private set; } = null!;
        private static Playlist PreviousOpenedPlaylist { get; set; } = null!;
        internal bool UsesSingleDifficultyRows => MapsetHelper.IsSingleDifficultyOrder(ConfigManager.SelectOrderMapsetsBy.Value);
        private static string PreviousSearchQuery { get; set; } = string.Empty;
        private static string PreviousPlaylistSearchQuery { get; set; } = string.Empty;

        internal Bindable<string> SearchQuery { get; } = new(PreviousSearchQuery);
        internal Bindable<string> PlaylistSearchQuery { get; } = new(PreviousPlaylistSearchQuery);
        internal BindableFloat MinimumDifficulty { get; } = new(0, 0, 99.99f);
        internal BindableFloat MaximumDifficulty { get; } = new(99.99f, 0, 99.99f);
        internal Bindable<SelectionMapOriginFilter> MapOrigin => ConfigManager.SelectMapOrigin;
        internal Bindable<bool> IsPlayTestingInPreview { get; } = new(false);
        private Bindable<GameMode> UnfilteredGameMode { get; } = new((GameMode) 0);

        internal event Action<bool>? LibraryChanged;

        public Bindable<SelectContainerPanel> ActiveLeftPanel { get; set; } = new Bindable<SelectContainerPanel>(SelectContainerPanel.Leaderboard);

        SelectScrollContainerType ISelectionScreenState.ActiveScrollContainer =>
            ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null
                ? SelectScrollContainerType.Playlists
                : SelectScrollContainerType.Mapsets;

        SelectContainerPanel ISelectionScreenState.ActiveLeftPanel => ActiveLeftPanel.Value;

        private bool IsMultiplayer { get; }
        private SelectContainerPanel PreviousLeftPanelTab { get; set; } = SelectContainerPanel.Leaderboard;
        private SelectJukebox Jukebox { get; }
        private GlobalInputScopeToken InputToken { get; }
        private Random Rng { get; } = new();
        private Stack<Map> RngHistory { get; } = new();
        private double DifficultyFilterRefreshTimeRemaining { get; set; } = -1;
        private float AppliedMinimumDifficulty { get; set; }
        private float AppliedMaximumDifficulty { get; set; }
        private bool LibraryRefreshScheduled { get; set; }
        private bool DifficultyRefreshScheduled { get; set; }
        private bool AnimateLibraryRefreshScheduled { get; set; }
        internal bool IsRefreshingDifficultyFilter { get; private set; }
        private bool Destroyed { get; set; }
        private bool SuppressSelectedPlaylistRefresh { get; set; }
        private bool SuppressSearchQueryRefresh { get; set; }
        private NavigationBar SelectionBackground { get; set; } = null!;
        private SkinV2SelectionBackgroundConfig BackgroundConfig { get; set; } = null!;
        private Map RequestedBackgroundMap { get; set; } = null!;

        protected override ISkinV2EditorHost SkinEditorHost => (SelectionScreenView)View;

        internal bool CanHandleInput => !Destroyed && !Exiting && !EditorCapturesInput && DialogManager.Dialogs.Count == 0 && ReferenceEquals(((QuaverGame)GameBase.Game).CurrentScreen, this);

        // Keep the factory signature compatible while the remaining panels are rebuilt.
        internal SelectionScreen(SelectScrollContainerType? activeScrollContainer = null, SelectContainerPanel activeLeftPanel = SelectContainerPanel.Leaderboard)
        {
            var pendingPlaylist = PlaylistManager.ConsumePendingPlaylistToOpen();
            if (pendingPlaylist != null && PlaylistManager.Playlists.Contains(pendingPlaylist))
            {
                ConfigManager.SelectGroupMapsetsBy.Value = GroupMapsetsBy.Playlists;
                PlaylistManager.Selected.Value = pendingPlaylist;
                PlaylistSearchQuery.Value = string.Empty;
                PreviousPlaylistSearchQuery = string.Empty;

                if (pendingPlaylist.Maps.Count > 0)
                {
                    SetOpenedPlaylist(pendingPlaylist);
                    SearchQuery.Value = string.Empty;
                    PreviousSearchQuery = string.Empty;
                }
                else
                {
                    SetOpenedPlaylist(null!);
                }
            }
            else if (activeScrollContainer == SelectScrollContainerType.Playlists)
            {
                ConfigManager.SelectGroupMapsetsBy.Value = GroupMapsetsBy.Playlists;
                SetOpenedPlaylist(null!);
            }
            else if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists &&
                     PreviousOpenedPlaylist != null &&
                     PlaylistManager.Playlists.Contains(PreviousOpenedPlaylist) &&
                     PreviousOpenedPlaylist.Maps.Count > 0)
            {
                OpenedPlaylist = PreviousOpenedPlaylist;
                PlaylistManager.Selected.Value = OpenedPlaylist;
            }
            else
            {
                PreviousOpenedPlaylist = null!;
            }
            
            ActiveLeftPanel.Value = activeLeftPanel;
            if (activeLeftPanel is SelectContainerPanel.Leaderboard or SelectContainerPanel.Modifiers)
                PreviousLeftPanelTab = activeLeftPanel;
            ActiveLeftPanel.ValueChanged += OnActiveLeftPanelChanged;
            IsMultiplayer = OnlineManager.CurrentGame != null;
            if (ModManager.IsActivated(ModIdentifier.Paused))
                ModManager.RemoveMod(ModIdentifier.Paused);

            AppliedMinimumDifficulty = MinimumDifficulty.Value;
            AppliedMaximumDifficulty = MaximumDifficulty.Value;

            RefreshLibrary();
            if (PlaylistManager.Selected.Value == null && AvailablePlaylists.Count > 0)
                PlaylistManager.Selected.Value = AvailablePlaylists[0];
            Jukebox = new SelectJukebox(this);
            View = new SelectionScreenView(this);
            InputToken = new SelectionInputToken(this);

            MapManager.MapsetDeleted += OnLibraryChanged;
            MapManager.MapDeleted += OnLibraryChanged;
            MapManager.MapUpdated += OnLibraryChanged;
            MapManager.SongRequestPlayed += OnSongRequestPlayed;
            PlaylistManager.PlaylistCreated += OnPlaylistCreated;
            PlaylistManager.PlaylistDeleted += OnPlaylistDeleted;
            PlaylistManager.PlaylistMapsManaged += OnPlaylistMapsManaged;
            PlaylistManager.Selected.ValueChanged += OnSelectedPlaylistChanged;
            MapManager.Selected.ValueChanged += OnSelectedMapChanged;
            ConfigManager.SelectOrderMapsetsBy.ValueChanged += OnSortChanged;
            ConfigManager.SelectOrderPlaylistsBy.ValueChanged += OnPlaylistSortChanged;
            ConfigManager.SelectGroupMapsetsBy.ValueChanged += OnGroupChanged;
            ConfigManager.SelectFilterGameModeBy.ValueChanged += OnKeymodeChanged;
            SearchQuery.ValueChanged += OnSearchQueryChanged;
            PlaylistSearchQuery.ValueChanged += OnPlaylistSearchQueryChanged;
            MinimumDifficulty.ValueChanged += OnDifficultyRangeChanged;
            MaximumDifficulty.ValueChanged += OnDifficultyRangeChanged;
            MapOrigin.ValueChanged += OnMapOriginChanged;

            if (IsMultiplayer)
                OnlineManager.Client?.SetGameCurrentlySelectingMap(true);
            else
                SetRichPresence();

            MapLoadingScreen.QueueStreamerFilesWrite();
        }

        public override void OnFirstUpdate()
        {
            GameBase.Game.GlobalUserInterface.Cursor.Show(1);
            GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;

            if (AudioEngine.Track?.IsPlaying == true)
                AudioEngine.Track.Fade(100, 300);

            SkinManager.StartWatching();
            ScreenExiting += OnScreenExiting;

            base.OnFirstUpdate();
        }

        public override void Update(GameTime gameTime)
        {
            if (MapDatabaseCache.NeedsExternalMapReload && CanHandleInput)
            {
                Exit(() => QuaverScreenFactory.CreateImporting(fromSelect: true),
                    transitionMode: ScreenTransitionMode.CapturedBackdrop);
                return;
            }

            if (CanHandleInput && (!IsSkinEditorActive || !((SelectionScreenView)View).IsTextInputFocused))
                HandleKeyboardInput();

            UpdateDifficultyFilterDebounce(gameTime);
            Jukebox.Update(gameTime);
            base.Update(gameTime);
        }

        /// <summary>
        ///     Handles Song Select navigation
        /// </summary>
        private void HandleKeyboardInput()
        {
            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
            {
                if (!EditorCapturesDirectionalInput)
                {
                    if (KeyboardManager.IsUniqueKeyPress(Keys.Down) || KeyboardManager.IsUniqueKeyPress(Keys.Right))
                        ((SelectionScreenView)View).MovePlaylistSelection(1);
                    else if (KeyboardManager.IsUniqueKeyPress(Keys.Up) || KeyboardManager.IsUniqueKeyPress(Keys.Left))
                        ((SelectionScreenView)View).MovePlaylistSelection(-1);
                }

                if (ActiveLeftPanel.Value == SelectContainerPanel.Leaderboard)
                    HandleKeyPressTab();

                return;
            }

            if (KeyboardManager.IsCtrlDown() && KeyboardManager.IsUniqueKeyPress(Keys.PageDown))
                MoveSingleDifficultySelection(1);
            else if (KeyboardManager.IsCtrlDown() && KeyboardManager.IsUniqueKeyPress(Keys.PageUp))
                MoveSingleDifficultySelection(-1);
            else if (!KeyboardManager.IsAltDown() && !EditorCapturesDirectionalInput)
            {
                if (KeyboardManager.IsUniqueKeyPress(Keys.Down))
                    MoveDifficultyOrMapsetSelection(1);
                else if (KeyboardManager.IsUniqueKeyPress(Keys.Up))
                    MoveDifficultyOrMapsetSelection(-1);
                else if (KeyboardManager.IsUniqueKeyPress(Keys.Right))
                    HandleRightKey();
                else if (KeyboardManager.IsUniqueKeyPress(Keys.Left))
                    MoveSelection(-1, true);
            }

            if (ActiveLeftPanel.Value == SelectContainerPanel.Leaderboard)
                HandleKeyPressTab();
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

        public override UserClientStatus GetClientStatus() => new UserClientStatus(ClientStatus.Selecting, -1, string.Empty, 0, string.Empty, 0);

        internal NavigationBar CreateSelectionBackground(SkinStoreV2Lease skin, SkinV2SelectionConfig config)
        {
            ReleaseSelectionBackground();

            if (config.UseMapBackground)
            {
                config.Background.Type = SkinV2SelectionBackgroundType.MapBackground;
                config.UseMapBackground = false;
            }

            SelectionBackground = new NavigationBar(WindowManager.Width, WindowManager.Height);
            if (config.Background.Type != SkinV2SelectionBackgroundType.MapBackground)
            {
                SkinV2Background.Apply(SelectionBackground, skin, config.Background.ToStandardBackground());
                return SelectionBackground;
            }

            SelectionBackground.Background = new NavigationBarBackgroundOptions
            {
                Type = NavigationBarBackgroundType.Image,
                Image = UserInterface.TrianglesWallpaper,
                ImageFit = NavigationBarImageFit.Cover
            };

            BackgroundConfig = config.Background;
            MapManager.Selected.ValueChanged += OnBackgroundMapChanged;
            BackgroundHelper.Loaded += OnBackgroundLoaded;
            RequestedBackgroundMap = MapManager.Selected.Value;
            BackgroundHelper.Load(RequestedBackgroundMap);
            return SelectionBackground;
        }

        internal void ReleaseSelectionBackground()
        {
            if (BackgroundConfig != null)
            {
                MapManager.Selected.ValueChanged -= OnBackgroundMapChanged;
                BackgroundHelper.Loaded -= OnBackgroundLoaded;
            }

            SelectionBackground = null!;
            BackgroundConfig = null!;
            RequestedBackgroundMap = null!;
        }

        private void OnBackgroundMapChanged(object? sender, BindableValueChangedEventArgs<Map> args)
        {
            var background = SelectionBackground;
            if (background == null)
                return;

            background.AddScheduledUpdate(() =>
            {
                if (background.IsDisposed || !ReferenceEquals(SelectionBackground, background) ||
                    ReferenceEquals(RequestedBackgroundMap, MapManager.Selected.Value))
                    return;

                RequestedBackgroundMap = MapManager.Selected.Value;
                background.ClearAnimations();
                background.FadeToColor(Color.Black, Easing.Linear, 250);
                BackgroundHelper.Load(RequestedBackgroundMap);
            });
        }

        private void OnBackgroundLoaded(object? sender, BackgroundLoadedEventArgs args)
        {
            var background = SelectionBackground;
            var config = BackgroundConfig;
            if (background == null || background.IsDisposed || config == null ||
                args.Map != RequestedBackgroundMap || args.Map != MapManager.Selected.Value ||
                args.Texture == null || args.Texture.IsDisposed)
                return;

            var startTint = background.Tint;
            background.Background = new NavigationBarBackgroundOptions
            {
                Type = NavigationBarBackgroundType.Image,
                Image = args.Texture,
                ImageFit = NavigationBarImageFit.Cover
            };
            background.Tint = startTint;
            background.ClearAnimations();

            var brightness = Math.Clamp(config.MapBackgroundBrightness, 0, 100) / 100f;
            background.FadeToColor(new Color(brightness, brightness, brightness, 1f), Easing.Linear, 250);
        }

        internal void SelectMapset(Mapset mapset) => SelectMapset(mapset, true);

        private void SelectMapset(Mapset mapset, bool expand)
        {
            if (!CanHandleInput || !AvailableMapsets.Contains(mapset) ||
                mapset.Maps.Contains(MapManager.Selected.Value))
                return;

            ((SelectionScreenView)View).SetNextSelectionExpanded(expand, mapset);
            MapManager.SelectMapFromMapset(mapset);
        }

        internal void SelectMap(Map map)
        {
            if (!CanHandleInput || map == null || !AvailableMapsets.Any(set => set.Maps.Contains(map)))
                return;

            ((SelectionScreenView)View).SetNextSelectionExpanded(true, null!);
            MapManager.Selected.Value = map;
        }

        /// <summary>
        ///     Selects a random mapset and difficulty while remembering the current selection
        /// </summary>
        internal void SelectRandomMap()
        {
            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
            {
                OpenPlaylist((PlaylistManager.Selected.Value ?? AvailablePlaylists.FirstOrDefault())!);
                if (OpenedPlaylist == null)
                    return;
            }

            if (!CanHandleInput || AvailableMapsets.Count == 0)
                return;

            var mapset = AvailableMapsets[Rng.Next(AvailableMapsets.Count)];
            if (mapset.Maps.Count == 0)
                return;

            RngHistory.Push(MapManager.Selected.Value);
            SelectMap(mapset.Maps[Rng.Next(mapset.Maps.Count)]);
        }

        /// <summary>
        ///     Restores the selection that preceded the latest random choice
        /// </summary>
        private void SelectPreviousRandomMap()
        {
            while (RngHistory.Count > 0)
            {
                var map = RngHistory.Pop();
                if (!AvailableMapsets.Any(set => set.Maps.Contains(map)))
                    continue;

                SelectMap(map);
                return;
            }
        }

        internal void HandleBackAction()
        {
            if (!CanHandleInput)
                return;

            if (IsSkinEditorActive && OpenedPlaylist == null)
                return;

            if (OpenedPlaylist != null)
                ClosePlaylist();
            else
                ExitToMenu();
        }

        internal void HandleFooterPlayAction()
        {
            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
                OpenPlaylist((PlaylistManager.Selected.Value ?? AvailablePlaylists.FirstOrDefault())!);
            else
                ExitToGameplay();
        }

        internal void OpenPlaylist(Playlist playlist)
        {
            if (!CanHandleInput || playlist == null)
                return;

            if (OpenedPlaylist == playlist)
            {
                ClosePlaylist();
                return;
            }

            if (playlist.Maps.Count == 0)
            {
                NotificationManager.Show(NotificationLevel.Warning, "There are no maps inside of this playlist! You can right-click maps to add to it");
                return;
            }

            SetOpenedPlaylist(playlist);
            PlaylistManager.Selected.Value = playlist;
            if (!string.IsNullOrEmpty(SearchQuery.Value))
            {
                SuppressSearchQueryRefresh = true;
                try
                {
                    SearchQuery.Value = string.Empty;
                }
                finally
                {
                    SuppressSearchQueryRefresh = false;
                }
            }
            RefreshLibrary();
            LibraryChanged?.Invoke(false);
            ((SelectionScreenView)View).ShowPlaylist(playlist);
        }

        internal void ClosePlaylist() => ShowPlaylist(null!);

        internal void ShowPlaylist(Playlist playlist, bool animate = true)
        {
            if (OpenedPlaylist == playlist)
            {
                if (!animate)
                    ((SelectionScreenView)View).ShowPlaylist(playlist, false);
                return;
            }

            SetOpenedPlaylist(playlist);
            ((SelectionScreenView)View).ShowPlaylist(playlist, animate);
            RefreshLibrary();
            LibraryChanged?.Invoke(false);
        }

        internal void FocusImportedPlaylist(Playlist playlist)
        {
            if (Destroyed || Exiting || playlist == null)
                return;

            View?.Container?.AddScheduledUpdate(() =>
            {
                if (Destroyed || Exiting || !PlaylistManager.Playlists.Contains(playlist))
                    return;

                PlaylistSearchQuery.Value = string.Empty;
                PreviousPlaylistSearchQuery = string.Empty;
                ConfigManager.SelectGroupMapsetsBy.Value = GroupMapsetsBy.Playlists;
                PlaylistManager.Selected.Value = playlist;

                if (playlist.Maps.Count == 0)
                {
                    SetOpenedPlaylist(null!);
                    RefreshLibrary();
                    LibraryRefreshScheduled = false;
                    LibraryChanged?.Invoke(false);
                    ((SelectionScreenView)View).ShowPlaylist(null!);
                    return;
                }

                SetOpenedPlaylist(playlist);
                if (!string.IsNullOrEmpty(SearchQuery.Value))
                {
                    SuppressSearchQueryRefresh = true;
                    try
                    {
                        SearchQuery.Value = string.Empty;
                    }
                    finally
                    {
                        SuppressSearchQueryRefresh = false;
                    }
                }

                RefreshLibrary();
                LibraryRefreshScheduled = false;
                LibraryChanged?.Invoke(false);
                ((SelectionScreenView)View).ShowPlaylist(playlist);
            });
        }

        private void MoveSelection(int direction, bool expand = true)
        {
            var selected = MapManager.Selected.Value;
            var index = AvailableMapsets.FindIndex(set => set.Maps.Contains(selected));
            var next = index < 0 ? 0 : index + direction;
            if (next >= 0 && next < AvailableMapsets.Count)
                SelectMapset(AvailableMapsets[next], expand);
        }

        internal void MoveDifficultyOrMapsetSelection(int direction)
        {
            if (!CanHandleInput)
                return;

            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
            {
                ((SelectionScreenView)View).MovePlaylistSelection(direction);
                return;
            }

            if (!UsesSingleDifficultyRows && ((SelectionScreenView)View).IsSelectedMapsetExpanded)
            {
                var selected = MapManager.Selected.Value;
                var mapset = AvailableMapsets.Find(set => set.Maps.Contains(selected));
                if (mapset != null)
                {
                    var difficultyIndex = mapset.Maps.IndexOf(selected);
                    var nextDifficultyIndex = difficultyIndex + direction;
                    if (difficultyIndex >= 0 && nextDifficultyIndex >= 0 && nextDifficultyIndex < mapset.Maps.Count)
                    {
                        SelectMap(mapset.Maps[nextDifficultyIndex]);
                        return;
                    }
                }
            }

            MoveSelection(direction, false);
        }

        private void HandleRightKey()
        {
            if (!UsesSingleDifficultyRows && ((SelectionScreenView)View).TryExpandSelectedMapset())
                return;

            MoveSelection(1, true);
        }

        /// <summary>
        ///     Opens a collapsed mapset before confirming its selected difficulty
        /// </summary>
        private void HandleNavigateSelectAction()
        {
            if (KeyboardManager.IsAltDown())
                return;

            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
            {
                OpenPlaylist((PlaylistManager.Selected.Value ?? AvailablePlaylists.FirstOrDefault())!);
                return;
            }

            if (!UsesSingleDifficultyRows && ((SelectionScreenView)View).TryExpandSelectedMapset())
                return;

            ExitToGameplay();
        }

        /// <summary>
        ///     Selects another difficulty from the same mapset when every difficulty is shown as its own row
        /// </summary>
        private void MoveSingleDifficultySelection(int direction)
        {
            if (!UsesSingleDifficultyRows || AvailableMapsets.Count == 0)
                return;

            var selected = MapManager.Selected.Value;
            if (selected == null)
                return;

            var selectedIndex = AvailableMapsets.FindIndex(set => set.Maps.Contains(selected));
            if (selectedIndex < 0)
                return;

            for (var offset = 1; offset < AvailableMapsets.Count; offset++)
            {
                var index = (selectedIndex + direction * offset) % AvailableMapsets.Count;
                if (index < 0)
                    index += AvailableMapsets.Count;

                var map = AvailableMapsets[index].Maps.FirstOrDefault(candidate => candidate.Mapset == selected.Mapset);
                if (map == null || map == selected)
                    continue;

                SelectMap(map);
                return;
            }
        }

        private void ToggleLeftPanel(SelectContainerPanel panel) =>
            ActiveLeftPanel.Value = ActiveLeftPanel.Value == panel ? SelectContainerPanel.Leaderboard : panel;

        internal void ToggleMapPreview() =>
            ActiveLeftPanel.Value = ActiveLeftPanel.Value == SelectContainerPanel.MapPreview
                ? PreviousLeftPanelTab
                : SelectContainerPanel.MapPreview;

        /// <summary>
        ///     Closes the live map preview before capturing a static backdrop snapshot (e.g. for V2 importing)
        ///     so scrolling preview notes don't appear frozen behind the overlay.
        /// </summary>
        internal void PrepareForBackdropCapture()
        {
            if (Destroyed || ActiveLeftPanel.Value != SelectContainerPanel.MapPreview)
                return;

            IsPlayTestingInPreview.Value = false;
            ToggleMapPreview();
            View?.Container?.Update(new GameTime());
        }

        private void OnActiveLeftPanelChanged(object? sender, BindableValueChangedEventArgs<SelectContainerPanel> args)
        {
            if (args.Value is SelectContainerPanel.Leaderboard or SelectContainerPanel.Modifiers)
                PreviousLeftPanelTab = args.Value;
        }

        private void HandleRefreshAction()
        {
            if (!KeyboardManager.IsCtrlDown())
                DialogManager.Show(new RefreshDialog());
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

        private void SetOpenedPlaylist(Playlist playlist)
        {
            OpenedPlaylist = playlist;
            PreviousOpenedPlaylist = playlist;
        }

        private void RefreshLibrary()
        {
            if (OpenedPlaylist != null && !PlaylistManager.Playlists.Contains(OpenedPlaylist))
                SetOpenedPlaylist(null!);

            AvailablePlaylists = OrderPlaylists(FilterPlaylists(PlaylistManager.Playlists, PlaylistSearchQuery.Value));
            var browsingPlaylists = ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null;
            if (browsingPlaylists && (PlaylistManager.Selected.Value == null || !AvailablePlaylists.Contains(PlaylistManager.Selected.Value)))
            {
                var nextPlaylist = AvailablePlaylists.Count > 0 ? AvailablePlaylists[0] : null;
                if (!ReferenceEquals(PlaylistManager.Selected.Value, nextPlaylist))
                {
                    SuppressSelectedPlaylistRefresh = true;
                    try
                    {
                        PlaylistManager.Selected.Value = nextPlaylist!;
                    }
                    finally
                    {
                        SuppressSelectedPlaylistRefresh = false;
                    }
                }
            }

            var playlist = ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists
                ? OpenedPlaylist ?? PlaylistManager.Selected.Value
                : null;
            
            var sourceMapsets = playlist == null
                ? MapManager.Mapsets.Where(set => set.Maps != null && set.Maps.Count > 0)
                : playlist.Maps.GroupBy(map => map.Directory).Select(group => new Mapset
                {
                    Directory = group.Key,
                    Maps = group.ToList(),
                    PreferredMap = group.First()
                });
            
            List<Mapset> mapsets;
            HashSet<SearchFilterOption> searchFilters;

            if (string.IsNullOrWhiteSpace(SearchQuery.Value))
            {
                searchFilters = new HashSet<SearchFilterOption>();
                mapsets = sourceMapsets
                    .Select(set => new Mapset
                    {
                        Directory = set.Directory,
                        Maps = set.Maps.ToList(),
                        PreferredMap = set.PreferredMap
                    }).ToList();
            }
            else
            {
                mapsets = MapsetHelper.SearchMapsets(sourceMapsets, SearchQuery.Value, out searchFilters);
            }

            ApplyExtendedFilters(mapsets, searchFilters);

            var gameModeFilter = searchFilters.Contains(SearchFilterOption.Keys) ? UnfilteredGameMode : ConfigManager.SelectFilterGameModeBy;
            var separateMapsets = playlist == null || UsesSingleDifficultyRows;
            AvailableMapsets = MapsetHelper.OrderMapsetsByConfigValue(mapsets, separateMapsets, gameModeFilter, ConfigManager.SelectOrderMapsetsBy);

            var selected = MapManager.Selected.Value;
            var current = selected == null ? null : AvailableMapsets.SelectMany(set => set.Maps)
                .FirstOrDefault(map => map.Md5Checksum == selected.Md5Checksum);

            if (current != null)
            {
                if (!ReferenceEquals(current, selected))
                    MapManager.Selected.Value = current;
            }
            else if (AvailableMapsets.Count > 0)
                MapManager.SelectMapFromMapset(AvailableMapsets[0]);
            else if (selected != null)
                MapManager.Selected.Value = null!;
        }

        private void OnLibraryChanged(object? sender, EventArgs args) => ScheduleLibraryRefresh();

        private void OnSongRequestPlayed(object? sender, SongRequestPlayedEventArgs args)
        {
            if (Destroyed || Exiting || args.Map == null)
                return;

            View.Container.AddScheduledUpdate(() =>
            {
                if (Destroyed || Exiting)
                    return;

                var target = FindAvailableMap(args.Map);
                if (target == null && !string.IsNullOrEmpty(SearchQuery.Value))
                {
                    SuppressSearchQueryRefresh = true;
                    try
                    {
                        SearchQuery.Value = string.Empty;
                    }
                    finally
                    {
                        SuppressSearchQueryRefresh = false;
                    }

                    MapManager.Selected.Value = args.Map;
                    RefreshLibrary();
                    LibraryChanged?.Invoke(false);
                    target = FindAvailableMap(args.Map);
                }

                if (target != null)
                {
                    ((SelectionScreenView)View).SetNextSelectionExpanded(true, null!);
                    if (ReferenceEquals(MapManager.Selected.Value, target))
                        ((SelectionScreenView)View).OpenMapset(target);
                    else
                        MapManager.Selected.Value = target;

                    return;
                }

                MapManager.Selected.Value = args.Map;
            });
        }

        private Map FindAvailableMap(Map map) =>
            (map == null
                ? null
                : AvailableMapsets.SelectMany(set => set.Maps)
                    .FirstOrDefault(candidate => candidate.Md5Checksum == map.Md5Checksum))!;

        private void OnPlaylistCreated(object? sender, PlaylistCreatedEventArgs args) => ScheduleLibraryRefresh();

        private void OnPlaylistDeleted(object? sender, PlaylistDeletedEventArgs args)
        {
            if (OpenedPlaylist == args.Playlist)
            {
                SetOpenedPlaylist(null!);
                ((SelectionScreenView)View).ShowPlaylist(null!, false);
            }

            ScheduleLibraryRefresh();
        }

        private void OnPlaylistMapsManaged(object? sender, PlaylistMapsManagedEventArgs args) => ScheduleLibraryRefresh();

        private void OnSelectedPlaylistChanged(object? sender, BindableValueChangedEventArgs<Playlist> args)
        {
            if (SuppressSelectedPlaylistRefresh)
                return;

            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
                ScheduleLibraryRefresh();
        }

        private void OnSortChanged(object? sender, BindableValueChangedEventArgs<OrderMapsetsBy> args) => ScheduleLibraryRefresh(animate: true);

        private void OnPlaylistSortChanged(object? sender, BindableValueChangedEventArgs<OrderPlaylistsBy> args) => ScheduleLibraryRefresh();

        private void OnGroupChanged(object? sender, BindableValueChangedEventArgs<GroupMapsetsBy> args)
        {
            if (args.Value != GroupMapsetsBy.Playlists)
                SetOpenedPlaylist(null!);

            ScheduleLibraryRefresh();
        }

        private static IEnumerable<Playlist> FilterPlaylists(IEnumerable<Playlist> playlists, string query)
        {
            query = query?.Trim()!;
            if (string.IsNullOrEmpty(query))
                return playlists;

            return playlists.Where(playlist =>
                playlist.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) == true ||
                playlist.Description?.Contains(query, StringComparison.OrdinalIgnoreCase) == true);
        }

        private static List<Playlist> OrderPlaylists(IEnumerable<Playlist> playlists) => ConfigManager.SelectOrderPlaylistsBy.Value switch
        {
            OrderPlaylistsBy.Creator => playlists.OrderBy(x => x.Creator).ThenBy(x => x.Name).ToList(),
            OrderPlaylistsBy.DateAdded => playlists.OrderByDescending(x => x.Id).ThenBy(x => x.Name).ToList(),
            OrderPlaylistsBy.Game => playlists.OrderBy(x => x.PlaylistGame).ThenBy(x => x.Name).ToList(),
            OrderPlaylistsBy.Difficulty => playlists.OrderBy(x => x.Maps.Count == 0 ? 0 : x.Maps.Min(map => map.DifficultyFromMods(ModManager.Mods))).ThenBy(x => x.Name).ToList(),
            OrderPlaylistsBy.Length => playlists.OrderBy(x => x.Maps.Count).ThenBy(x => x.Name).ToList(),
            _ => playlists.OrderBy(x => x.Name).ToList()
        };

        private void OnKeymodeChanged(object? sender, BindableValueChangedEventArgs<GameMode> args) =>
            ScheduleLibraryRefresh(animate: true);

        private void OnSearchQueryChanged(object? sender, BindableValueChangedEventArgs<string> args)
        {
            PreviousSearchQuery = args.Value ?? string.Empty;
            if (!SuppressSearchQueryRefresh)
                ScheduleLibraryRefresh(animate: true);
        }

        private void OnPlaylistSearchQueryChanged(object? sender, BindableValueChangedEventArgs<string> args)
        {
            PreviousPlaylistSearchQuery = args.Value ?? string.Empty;
            if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists && OpenedPlaylist == null)
                ScheduleLibraryRefresh();
        }

        private void OnDifficultyRangeChanged(object? sender, BindableValueChangedEventArgs<float> args) =>
            DifficultyFilterRefreshTimeRemaining = DifficultyFilterDebounceMilliseconds;

        private void OnMapOriginChanged(object? sender,
            BindableValueChangedEventArgs<SelectionMapOriginFilter> args) =>
            ScheduleLibraryRefresh(animate: true);

        private void ApplyExtendedFilters(List<Mapset> mapsets, HashSet<SearchFilterOption> searchFilters)
        {
            var searchFiltersDifficulty = searchFilters.Contains(SearchFilterOption.Difficulty);
            var filterMinimum = !searchFiltersDifficulty && AppliedMinimumDifficulty > MinimumDifficulty.MinValue;
            var filterMaximum = !searchFiltersDifficulty && AppliedMaximumDifficulty < MaximumDifficulty.MaxValue;
            var filterOrigin = !searchFilters.Contains(SearchFilterOption.Game) && MapOrigin.Value != SelectionMapOriginFilter.All;
            if (!filterMinimum && !filterMaximum && !filterOrigin)
                return;

            foreach (var mapset in mapsets)
            {
                mapset.Maps.RemoveAll(map =>
                {
                    if (filterOrigin && !MatchesMapOrigin(map.Game))
                        return true;

                    if (!filterMinimum && !filterMaximum)
                        return false;

                    var difficulty = map.DifficultyFromMods(ModManager.Mods);
                    return filterMinimum && difficulty < AppliedMinimumDifficulty ||
                           filterMaximum && difficulty > AppliedMaximumDifficulty;
                });
            }

            mapsets.RemoveAll(mapset => mapset.Maps.Count == 0);
        }

        private bool MatchesMapOrigin(MapGame game) => MapOrigin.Value switch
        {
            SelectionMapOriginFilter.Quaver => game == MapGame.Quaver,
            SelectionMapOriginFilter.Osu => game == MapGame.Osu,
            SelectionMapOriginFilter.Etterna => game == MapGame.Etterna,
            _ => true
        };

        /// <summary>
        ///     Applies difficulty filtering only after its slider values have stopped changing
        /// </summary>
        private void UpdateDifficultyFilterDebounce(GameTime gameTime)
        {
            if (DifficultyFilterRefreshTimeRemaining < 0)
                return;

            DifficultyFilterRefreshTimeRemaining -= gameTime.ElapsedGameTime.TotalMilliseconds;
            if (DifficultyFilterRefreshTimeRemaining > 0)
                return;

            DifficultyFilterRefreshTimeRemaining = -1;
            AppliedMinimumDifficulty = MinimumDifficulty.Value;
            AppliedMaximumDifficulty = MaximumDifficulty.Value;
            
            ScheduleLibraryRefresh(true, true);
        }

        private void ScheduleLibraryRefresh(bool difficultyChanged = false, bool animate = false)
        {
            if (Destroyed || Exiting)
                return;

            DifficultyRefreshScheduled |= difficultyChanged;
            AnimateLibraryRefreshScheduled |= animate;
            if (LibraryRefreshScheduled)
                return;

            LibraryRefreshScheduled = true;
            View.Container.AddScheduledUpdate(() =>
            {
                if (Destroyed || Exiting)
                    return;

                LibraryRefreshScheduled = false;
                IsRefreshingDifficultyFilter = DifficultyRefreshScheduled;
                DifficultyRefreshScheduled = false;
                try
                {
                    RefreshLibrary();
                    LibraryChanged?.Invoke(AnimateLibraryRefreshScheduled);
                }
                finally
                {
                    IsRefreshingDifficultyFilter = false;
                    AnimateLibraryRefreshScheduled = false;
                }
            });
        }

        private void OnSelectedMapChanged(object? sender, BindableValueChangedEventArgs<Map> args) => MapLoadingScreen.QueueStreamerFilesWrite();

        private void OnScreenExiting(object? sender, ScreenExitingEventArgs args) => SkinManager.StopWatching();

        private static void SetRichPresence()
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

        internal void ExitToGameplay()
        {
            if (IsSkinEditorActive)
                return;

            var map = MapManager.Selected.Value;
            if (map == null)
                return;

            if (OnlineManager.CurrentGame != null)
            {
                SelectMultiplayerMap(map);
                return;
            }

            if (SkinManager.Skin?.SoundSelect != null)
            {
                AudioEngine.Track?.Pause();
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

        internal void ExitToEditor()
        {
            if (IsSkinEditorActive)
                return;

            if (MapManager.Selected.Value == null)
                return;

            if (OnlineManager.CurrentGame != null)
            {
                NotificationManager.Show(NotificationLevel.Error, "You cannot use the editor while playing multiplayer.");
                return;
            }

            if (AudioEngine.Track != null && !AudioEngine.Track.IsStopped)
                AudioEngine.Track.Stop();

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

        private void ExitToMenu()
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

        private void SelectMultiplayerMap(Map map)
        {
            var game = OnlineManager.CurrentGame;
            if (game == null)
                return;

            var difficulty = map.DifficultyFromMods(ModManager.Mods);
            if (difficulty < game.MinimumDifficultyRating || difficulty > game.MaximumDifficultyRating)
            {
                ShowMultiplayerConstraint("Screen_Multiplayer_DifficultyRange", $"{game.MinimumDifficultyRating:0.00} - {game.MaximumDifficultyRating:0.00}");
                return;
            }

            var length = map.SongLength * ModHelper.GetRateFromMods(ModManager.Mods) / 1000f;
            if (length > game.MaximumSongLength)
            {
                ShowMultiplayerConstraint("Screen_Multiplayer_MaximumSongLength", game.MaximumSongLength.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (!game.AllowedGameModes.Contains((byte) map.Mode))
            {
                ShowMultiplayerConstraint("Screen_Multiplayer_AllowedGameModes", string.Empty);
                return;
            }

            if (map.LNPercentage < game.MinimumLongNotePercentage || map.LNPercentage > game.MaximumLongNotePercentage)
            {
                ShowMultiplayerConstraint("Screen_Multiplayer_LongNotePercentageRange", $"{game.MinimumLongNotePercentage:0} - {game.MaximumLongNotePercentage:0}");
                return;
            }

            Transitioner.FadeIn();
            ThreadScheduler.Run(() =>
            {
                OnlineManager.Client?.ChangeMultiplayerGameMap(map.Md5Checksum, map.MapId, map.MapSetId, map.ToString(), (byte) map.Mode, difficulty, map.GetDifficultyRatings(), map.GetJudgementCount(), map.GetAlternativeMd5());
                OnlineManager.Client?.SetGameCurrentlySelectingMap(false);
                View.Container.AddScheduledUpdate(() => Exit(() => QuaverScreenFactory.CreateMultiplayerGame()));
            });
        }

        private static void ShowMultiplayerConstraint(string localizationKey, string value) =>
            NotificationManager.Show(NotificationLevel.Error,  $"{LocalizationManager.Get(localizationKey)}{(string.IsNullOrEmpty(value) ? string.Empty : $": {value}")}");
        
        /// <summary>
        ///     Handle global selection actions while on Song Select screen
        /// </summary>
        private sealed class SelectionInputToken(SelectionScreen screen) : GlobalInputScopeToken
        {
            public override GlobalInputScope Scope => GlobalInputScope.Selection;

            public override GlobalInputHandleResult Handle(GlobalKeybindActions action,
                bool isKeyPress = true, bool isRelease = false)
            {
                if (!screen.CanHandleInput || screen.IsSkinEditorActive || !isKeyPress || isRelease)
                    return GlobalInputHandleResult.Pass;

                switch (action.BaseWithLayer())
                {
                    case GlobalKeybindActions.Back:
                        screen.HandleBackAction();
                        return GlobalInputHandleResult.Consumed;

                    case GlobalKeybindActions.NavigateSelect:
                        screen.HandleNavigateSelectAction();
                        return GlobalInputHandleResult.Consumed;

                    case GlobalKeybindActions.SelectionToggleModifiers:
                        screen.ToggleLeftPanel(SelectContainerPanel.Modifiers);
                        return GlobalInputHandleResult.Consumed;

                    case GlobalKeybindActions.SelectionSelectRandomMap:
                        if (action.HasFlag(GlobalKeybindActions.Reverse))
                            screen.SelectPreviousRandomMap();
                        else
                            screen.SelectRandomMap();

                        return GlobalInputHandleResult.Consumed;

                    case GlobalKeybindActions.SelectionToggleMapPreview:
                        screen.ToggleMapPreview();
                        return GlobalInputHandleResult.Consumed;

                    case GlobalKeybindActions.SelectionRefresh:
                        screen.HandleRefreshAction();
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
        }

        public override void Destroy()
        {
            Destroyed = true;
            ReleaseSelectionBackground();
            
            MapManager.MapsetDeleted -= OnLibraryChanged;
            MapManager.MapDeleted -= OnLibraryChanged;
            MapManager.MapUpdated -= OnLibraryChanged;
            MapManager.SongRequestPlayed -= OnSongRequestPlayed;
            PlaylistManager.PlaylistCreated -= OnPlaylistCreated;
            PlaylistManager.PlaylistDeleted -= OnPlaylistDeleted;
            PlaylistManager.PlaylistMapsManaged -= OnPlaylistMapsManaged;
            PlaylistManager.Selected.ValueChanged -= OnSelectedPlaylistChanged;
            MapManager.Selected.ValueChanged -= OnSelectedMapChanged;
            ConfigManager.SelectOrderMapsetsBy.ValueChanged -= OnSortChanged;
            ConfigManager.SelectOrderPlaylistsBy.ValueChanged -= OnPlaylistSortChanged;
            ConfigManager.SelectGroupMapsetsBy.ValueChanged -= OnGroupChanged;
            ConfigManager.SelectFilterGameModeBy.ValueChanged -= OnKeymodeChanged;
            SearchQuery.ValueChanged -= OnSearchQueryChanged;
            PlaylistSearchQuery.ValueChanged -= OnPlaylistSearchQueryChanged;
            MinimumDifficulty.ValueChanged -= OnDifficultyRangeChanged;
            MaximumDifficulty.ValueChanged -= OnDifficultyRangeChanged;
            MapOrigin.ValueChanged -= OnMapOriginChanged;

            ScreenExiting -= OnScreenExiting;

            LibraryChanged = null!;
            InputToken.Dispose();
            Jukebox.Destroy();
            ActiveLeftPanel.ValueChanged -= OnActiveLeftPanelChanged;
            ActiveLeftPanel.Dispose();
            IsPlayTestingInPreview.Dispose();
            SearchQuery.Dispose();
            PlaylistSearchQuery.Dispose();
            MinimumDifficulty.Dispose();
            MaximumDifficulty.Dispose();
            UnfilteredGameMode.Dispose();
            SkinManager.StopWatching();

            base.Destroy();
        }
    }
}
