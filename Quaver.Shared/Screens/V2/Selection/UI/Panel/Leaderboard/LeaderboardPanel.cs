using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.Server.Client;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Selection.UI.Leaderboard.Rankings;
using Quaver.Shared.Screens.Selection.UI.Leaderboard.Rankings.Quaver.Shared.Screens.Selection.UI.Leaderboard.Rankings;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;
using Wobble.Scheduling;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard
{
    internal enum LeaderboardPreview
    {
        None,
        Rows,
        Empty,
        Outdated,
        PersonalBest,
        EmptyPersonalBest
    }

    /// <summary>
    ///     Leaderboard content section
    /// </summary>
    internal sealed class LeaderboardPanel : Container
    {
        private const float StatusButtonGap = 16;

        private SkinV2SelectionLeaderboardConfig Config { get; }
        internal LeaderboardList Scores { get; }
        internal LeaderboardFooter Footer { get; }
        private LoadingWheel LoadingWheel { get; }
        private Container StatusOverlay { get; }
        private SpriteTextPlus StatusText { get; }
        private RoundedButton UpdateButton { get; }
        private TaskHandler<Map, FetchedScoreStore> FetchScoreTask { get; }
        private FetchedScoreStore LastFetchedScores { get; set; }
        private LeaderboardPreview Preview { get; set; }
        private bool IsPanelActive { get; set; }
        private bool HasLoadedScores { get; set; }
        private bool HasStatusMessage { get; set; }
        private bool ShowUpdateButton { get; set; }
        private Map? UpdatingMap { get; set; }

        internal bool HasPersonalBest { get; private set; }
        internal bool IsScrollAreaHovered => Scores.IsScrollAreaHovered;
        internal Drawable ScrollbarEditorSurface => Scores.Scrollbar.IsHovered() ? Scores.Scrollbar : Scores.ScrollbarBackground;
        internal Drawable EmptyStateEditorSurface => StatusText;
        internal Drawable UpdateButtonEditorSurface => UpdateButton;
        internal Drawable PersonalBestLabelEditorSurface => Footer.LabelEditorSurface;
        internal Drawable PersonalBestPositionEditorSurface => Footer.PositionEditorSurface;
        internal Drawable PersonalBestEmptyEditorSurface => Footer.EmptyEditorSurface;
        internal event Action<bool>? PersonalBestAvailabilityChanged;

        internal LeaderboardPanel(SkinStoreV2Lease skin, SkinV2SelectionLeaderboardConfig config, SkinV2SelectionPersonalBestConfig personalBestConfig,
            Container footerHost, LeaderboardTheaterSelection theaterSelection, Action<Score> showScoreMenu)
        {
            Config = config;
            Footer = new LeaderboardFooter(skin, Config, personalBestConfig, theaterSelection, showScoreMenu)
            {
                Parent = footerHost,
                Size = footerHost.Size
            };
            footerHost.SizeChanged += OnFooterSizeChanged;

            Scores = new LeaderboardList(skin, Config, theaterSelection, showScoreMenu, supportsEmptyMessage: false)
            {
                Parent = this
            };

            LoadingWheel = new LoadingWheel
            {
                Parent = this,
                Size = new ScalableVector2(50, 50),
                Alpha = 0
            };

            StatusOverlay = new Container
            {
                Parent = this,
                Visible = false,
                UpdateWhenInvisible = false
            };

            StatusText = new SpriteTextPlus(FontManager.GetWobbleFont(Config.Font), string.Empty, Config.FontSize)
            {
                Parent = StatusOverlay,
                Tint = SkinV2Color.Parse(Config.TextColor),
                TextAlignment = TextAlignment.Center
            };

            UpdateButton = new RoundedButton(OnUpdateMapClicked)
            {
                Parent = StatusOverlay,
                Size = new ScalableVector2(1, Config.HeaderHeight),
                WidthMode = ButtonSizeMode.Auto,
                AutoSizePadding = new Vector2(Config.Padding * 3, 0),
                CornerRadius = Config.CornerRadius,
                PerformHoverFade = true,
                Visible = false,
                UpdateWhenInvisible = false,
                IsClickable = false,
                IsInteractionEnabled = false
            };
            UpdateButton.SetIcon(GlobalIcons.Get(GlobalIcon.Download), new Vector2(Config.HeaderHeight));
            UpdateButton.SetLabel(FontManager.GetWobbleFont(Config.Font),
                LocalizationManager.Get("Screen_Selection_UpdateToLatestVersion"),
                Config.FontSize, SkinV2Color.Parse(Config.TextColor));
            SkinV2FillRenderer.Bind(UpdateButton, SkinV2FillRenderer.Resolve(skin, Config.UpdateButtonBackground));

            FetchScoreTask = new TaskHandler<Map, FetchedScoreStore>(FetchScores);
            FetchScoreTask.OnCompleted += OnFetchedScores;

            MapManager.Selected.ValueChanged += OnMapChanged;
            MapManager.MapUpdated += OnMapUpdated;
            ConfigManager.LeaderboardSection.ValueChanged += OnLeaderboardSectionChanged;
            ConfigManager.DisplayFailedLocalScores.ValueChanged += OnDisplayFailedLocalScoresChanged;
            ModManager.ModsChanged += OnModsChanged;
            OnlineManager.Status.ValueChanged += OnConnectionStatusChanged;
            ScoreDatabaseCache.ScoreDeleted += OnScoreDeleted;
            ScoreDatabaseCache.LocalMapScoresDeleted += OnMapLocalScoresDeleted;

            SizeChanged += OnSizeChanged;
            RequestScores();
        }

        public override void Update(GameTime gameTime)
        {
            UpdateButtonInteractionState();
            base.Update(gameTime);
        }

        /// <summary>
        ///     Enables leaderboard scrolling only while its tab is displayed
        /// </summary>
        internal void SetActive(bool active)
        {
            IsPanelActive = active;
            Scores.SetActive(active);
            Footer.SetActive(active);
            UpdateStatusVisibility();
        }

        internal void SetPreview(LeaderboardPreview preview)
        {
            if (Preview == preview)
                return;

            Preview = preview;
            RefreshScores();
            UpdateButtonInteractionState();
        }

        private void ScheduleRequestScores() =>
            ScheduleUpdate(() =>
            {
                if (!IsDisposed)
                    RequestScores();
            });

        /// <summary>
        ///     Clears the old rows and starts the delayed score fetch
        /// </summary>
        private void RequestScores()
        {
            var selectedMap = MapManager.Selected.Value;
            LastFetchedScores = default;
            HasLoadedScores = false;
            SetHasPersonalBest(false);
            RefreshScores();

            LoadingWheel.ClearAnimations();
            LoadingWheel.FadeTo(1, Easing.Linear, 250);

            if (selectedMap != null && ReferenceEquals(UpdatingMap, selectedMap))
            {
                FetchScoreTask.Cancel();
                return;
            }

            if (selectedMap != null)
                selectedMap.NeedsOnlineUpdate = false;

            FetchScoreTask.Run(selectedMap!, 400);
        }

        /// <summary>
        ///     Retrieves the selected leaderboard type without coupling score loading to row rendering
        /// </summary>
        private static FetchedScoreStore FetchScores(Map map, CancellationToken token)
        {
            if (map == null || token.IsCancellationRequested)
                return new FetchedScoreStore(new List<Score>());

            FetchedScoreStore scores = ConfigManager.LeaderboardSection.Value switch
            {
                LeaderboardType.Local => new ScoreFetcherLocal().Fetch(map),
                LeaderboardType.Global => new ScoreFetcherGlobal().Fetch(map),
                LeaderboardType.Mods => new ScoreFetcherMods().Fetch(map),
                LeaderboardType.Country => new ScoreFetcherCountry().Fetch(map),
                LeaderboardType.Rate => new ScoreFetcherRate().Fetch(map),
                LeaderboardType.Friends => new ScoreFetcherFriends().Fetch(map),
                LeaderboardType.All => new ScoreFetcherAll().Fetch(map),
                LeaderboardType.Clan => new ScoreFetcherClan().Fetch(map),
                _ => new FetchedScoreStore(new List<Score>())
            };

            if (OnlineManager.CurrentGame == null && !token.IsCancellationRequested)
            {
                map.Scores.Value = scores.Scores;
                ScoresHelper.SetRatingProcessors(map.Scores.Value);
            }

            return scores;
        }

        private void OnFetchedScores(object? sender, TaskCompleteEventArgs<Map, FetchedScoreStore> args) =>
            ScheduleUpdate(() =>
            {
                if (IsDisposed || args.Input != MapManager.Selected.Value)
                    return;

                if (args.Input != null && ReferenceEquals(UpdatingMap, args.Input))
                    return;

                LoadingWheel.ClearAnimations();
                LoadingWheel.FadeTo(0, Easing.Linear, 250);

                LastFetchedScores = args.Result;
                HasLoadedScores = true;
                SetHasPersonalBest(args.Result.PersonalBest != null);
                RefreshScores();
            });

        private void OnUpdateMapClicked(object? sender, EventArgs args)
        {
            if (!IsPanelActive || SkinEditorController.PreviewActive || Preview != LeaderboardPreview.None ||
                V2DropdownRegistry.HasActiveDropdown || UpdatingMap != null)
                return;

            var map = MapManager.Selected.Value;
            if (map == null || !map.NeedsOnlineUpdate || map.MapId <= 0)
                return;

            UpdatingMap = map;
            FetchScoreTask.Cancel();
            HideStatusOverlay();

            LoadingWheel.ClearAnimations();
            LoadingWheel.FadeTo(1, Easing.Linear, 250);

            ThreadScheduler.Run(() => MapManager.UpdateMapToLatestVersion(map));
        }

        private void OnMapUpdated(object? sender, MapUpdatedEventArgs args) =>
            ScheduleUpdate(() =>
            {
                if (IsDisposed)
                    return;

                var wasUpdatingThisMap = ReferenceEquals(UpdatingMap, args.Original);
                if (wasUpdatingThisMap)
                    UpdatingMap = null;

                if (ReferenceEquals(args.Original, args.Updated))
                {
                    if (wasUpdatingThisMap)
                        NotificationManager.Show(NotificationLevel.Error, LocalizationManager.Get("Screen_Selection_FailedToUpdateMap"));

                    if (ReferenceEquals(MapManager.Selected.Value, args.Original))
                    {
                        LoadingWheel.ClearAnimations();
                        LoadingWheel.FadeTo(0, Easing.Linear, 250);
                        RefreshScores();
                    }
                    return;
                }

                if (wasUpdatingThisMap && ReferenceEquals(MapManager.Selected.Value, args.Updated))
                    RequestScores();
            });

        private void UpdateStatusOverlay(Map map, IReadOnlyList<Score> scores)
        {
            if (scores != null && scores.Count > 0)
            {
                HideStatusOverlay();
                return;
            }

            var (message, needsUpdate) = GetEmptyStatus(map);
            ShowStatusOverlay(message, needsUpdate);
        }

        private void ShowStatusOverlay(string message, bool showUpdateButton)
        {
            HasStatusMessage = !string.IsNullOrEmpty(message);
            ShowUpdateButton = HasStatusMessage && showUpdateButton;

            if (!HasStatusMessage)
            {
                HideStatusOverlay();
                return;
            }

            StatusText.Text = message.ToUpper();
            UpdateStatusVisibility();
            LayoutStatusOverlay();
        }

        private void HideStatusOverlay()
        {
            HasStatusMessage = false;
            ShowUpdateButton = false;
            UpdateStatusVisibility();
        }

        private void UpdateStatusVisibility()
        {
            var overlayVisible = IsPanelActive && HasStatusMessage;
            StatusOverlay.Visible = overlayVisible;
            StatusOverlay.UpdateWhenInvisible = overlayVisible;

            var buttonVisible = overlayVisible && ShowUpdateButton;
            UpdateButton.Visible = buttonVisible;
            UpdateButton.UpdateWhenInvisible = buttonVisible;

            UpdateButtonInteractionState();
            if (!buttonVisible)
                UpdateButton.ResetInteractionState();
        }

        private void UpdateButtonInteractionState()
        {
            var interactive = IsPanelActive && !SkinEditorController.PreviewActive && Preview == LeaderboardPreview.None &&
                              StatusOverlay.Visible && ShowUpdateButton && !V2DropdownRegistry.HasActiveDropdown;

            UpdateButton.IsClickable = interactive;
            UpdateButton.IsInteractionEnabled = interactive;
        }

        private void LayoutStatusOverlay()
        {
            StatusOverlay.Position = new ScalableVector2(Config.Padding, Config.Padding);
            StatusOverlay.Size = new ScalableVector2(
                Math.Max(1, Width - Config.Padding * 2),
                Math.Max(1, Height - Config.Padding * 2));

            var contentWidth = Math.Max(1, StatusOverlay.Width - Config.Padding * 2);
            StatusText.MaxWidth = contentWidth;

            if (ShowUpdateButton)
            {
                var totalHeight = StatusText.Height + StatusButtonGap + UpdateButton.Height;
                var startY = (StatusOverlay.Height - totalHeight) / 2f;

                StatusText.Position = new ScalableVector2(
                    (StatusOverlay.Width - StatusText.Width) / 2f,
                    startY);

                UpdateButton.Position = new ScalableVector2(
                    (StatusOverlay.Width - UpdateButton.Width) / 2f,
                    startY + StatusText.Height + StatusButtonGap);
                return;
            }

            StatusText.Position = new ScalableVector2(
                (StatusOverlay.Width - StatusText.Width) / 2f,
                (StatusOverlay.Height - StatusText.Height) / 2f);
        }

        private static (string Message, bool NeedsUpdate) GetEmptyStatus(Map map)
        {
            if (map == null)
                return (SelectionLocalization.Get("There is currently no map selected!"), false);

            var requiresOnline = RequiresOnline();
            if (requiresOnline && !OnlineManager.Connected)
                return (SelectionLocalization.Get("You must be online to access this leaderboard!"), false);

            if (requiresOnline && map.NeedsOnlineUpdate)
                return (SelectionLocalization.Get("Your map is outdated. Please update it!"), true);

            if (requiresOnline && RequiresDonator() && !OnlineManager.IsDonator)
                return (SelectionLocalization.Get("You must be a donator to access this leaderboard!"), false);

            if (requiresOnline && map.RankedStatus != RankedStatus.Ranked && OnlineManager.IsDonator)
                return (SelectionLocalization.Get("Scores on this map will be unranked!"), false);

            if (requiresOnline)
            {
                return map.RankedStatus switch
                {
                    RankedStatus.NotSubmitted => (SelectionLocalization.Get("This map is not submitted online!"), false),
                    RankedStatus.Unranked => (SelectionLocalization.Get("This map is not ranked!"), false),
                    RankedStatus.Ranked => (SelectionLocalization.Get("No scores available. Be the first!"), false),
                    RankedStatus.DanCourse => (SelectionLocalization.Get("No scores available. Be the first!"), false),
                    _ => (SelectionLocalization.Get("No scores available. Be the first!"), false)
                };
            }

            return (SelectionLocalization.Get("No scores available. Be the first!"), false);
        }

        private static bool RequiresOnline() => ConfigManager.LeaderboardSection.Value != LeaderboardType.Local;

        private static bool RequiresDonator() =>
            ConfigManager.LeaderboardSection.Value is LeaderboardType.Country or LeaderboardType.Friends;

        private void RefreshScores()
        {
            LoadingWheel.Visible = Preview is not (LeaderboardPreview.Empty or LeaderboardPreview.Outdated or LeaderboardPreview.Rows);

            var scores = LastFetchedScores;
            if (Preview is LeaderboardPreview.Empty or LeaderboardPreview.Outdated)
                scores = default;
            else if (Preview == LeaderboardPreview.Rows && !(scores.Scores?.Count > 0))
                scores = CreatePreviewPersonalBestStore();

            Scores.SetScores(scores.Scores, false);
            Footer.SetScores(Preview switch
            {
                LeaderboardPreview.EmptyPersonalBest => default,
                LeaderboardPreview.PersonalBest => CreatePreviewPersonalBestStore(),
                _ => LastFetchedScores
            });

            switch (Preview)
            {
                case LeaderboardPreview.Empty:
                    ShowStatusOverlay(SelectionLocalization.Get("No scores available. Be the first!"), false);
                    break;
                case LeaderboardPreview.Outdated:
                    ShowStatusOverlay(SelectionLocalization.Get("Your map is outdated. Please update it!"), true);
                    break;
                case LeaderboardPreview.Rows:
                    HideStatusOverlay();
                    break;
                default:
                    if (HasLoadedScores && (MapManager.Selected.Value == null || !ReferenceEquals(UpdatingMap, MapManager.Selected.Value)))
                        UpdateStatusOverlay(MapManager.Selected.Value!, scores.Scores);
                    else
                        HideStatusOverlay();
                    break;
            }
        }

        internal static FetchedScoreStore CreatePreviewPersonalBestStore()
        {
            var aheadScore = new Score
            {
                Id = -1,
                IsOnline = true,
                Name = "Top Player",
                Grade = Grade.SS,
                Accuracy = 99.42,
                RankedAccuracy = 99.42,
                PerformanceRating = 24.85,
                MaxCombo = 1240,
                TotalScore = 994200,
                DateTime = DateTime.Now.AddDays(-3).ToString(CultureInfo.InvariantCulture)
            };

            var personalBest = new Score
            {
                Id = -2,
                IsOnline = true,
                Name = OnlineManager.Self?.OnlineUser?.Username ?? "Player",
                Grade = Grade.S,
                Accuracy = 98.15,
                RankedAccuracy = 98.15,
                PerformanceRating = 21.40,
                MaxCombo = 980,
                TotalScore = 981500,
                DateTime = DateTime.Now.AddHours(-2).ToString(CultureInfo.InvariantCulture)
            };

            return new FetchedScoreStore(new List<Score> { aheadScore, personalBest }, personalBest);
        }

        private void SetHasPersonalBest(bool hasPersonalBest)
        {
            if (HasPersonalBest == hasPersonalBest)
                return;

            HasPersonalBest = hasPersonalBest;
            PersonalBestAvailabilityChanged?.Invoke(hasPersonalBest);
        }

        private void OnMapChanged(object? sender, BindableValueChangedEventArgs<Map> args) => ScheduleRequestScores();

        private void OnLeaderboardSectionChanged(object? sender, BindableValueChangedEventArgs<LeaderboardType> args) => ScheduleRequestScores();

        private void OnDisplayFailedLocalScoresChanged(object? sender, BindableValueChangedEventArgs<bool> args)
        {
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Local)
                ScheduleRequestScores();
        }

        private void OnModsChanged(object? sender, ModsChangedEventArgs args)
        {
            if (ConfigManager.LeaderboardSection.Value is LeaderboardType.Mods or LeaderboardType.Rate)
                ScheduleRequestScores();
        }

        private void OnConnectionStatusChanged(object? sender, BindableValueChangedEventArgs<ConnectionStatus> args)
        {
            if (args.Value == ConnectionStatus.Connected && ConfigManager.LeaderboardSection.Value != LeaderboardType.Local)
                ScheduleRequestScores();
        }

        private void OnScoreDeleted(object? sender, ScoreDeletedEventArgs args)
        {
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Local)
                ScheduleRequestScores();
        }

        private void OnMapLocalScoresDeleted(object? sender, LocalScoresDeletedEventArgs args)
        {
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Local)
                ScheduleRequestScores();
        }

        private void OnFooterSizeChanged(object? sender, ScalableVector2 size) => Footer.Size = size;

        /// <summary>
        ///     Updates score rows after the content panel changes size
        /// </summary>
        private void OnSizeChanged(object? sender, ScalableVector2 size)
        {
            var scoresY = Config.Padding;
            Scores.Position = new ScalableVector2(Config.Padding, scoresY);

            var scoresWidth = Math.Max(1, Width - Config.Padding);
            var scoresHeight = Math.Max(1, Height - scoresY - Config.Padding);
            Scores.ApplySize(new ScalableVector2(scoresWidth, scoresHeight));

            LoadingWheel.Position = new ScalableVector2(
                Scores.X + (Scores.Width - LoadingWheel.Width) / 2f,
                Scores.Y + (Scores.Height - LoadingWheel.Height) / 2f);

            LayoutStatusOverlay();
        }

        public override void Destroy()
        {
            FetchScoreTask.OnCompleted -= OnFetchedScores;
            FetchScoreTask.Dispose();

            MapManager.Selected.ValueChanged -= OnMapChanged;
            MapManager.MapUpdated -= OnMapUpdated;
            ModManager.ModsChanged -= OnModsChanged;

            ConfigManager.LeaderboardSection.ValueChanged -= OnLeaderboardSectionChanged;
            ConfigManager.DisplayFailedLocalScores.ValueChanged -= OnDisplayFailedLocalScoresChanged;

            OnlineManager.Status.ValueChanged -= OnConnectionStatusChanged;

            ScoreDatabaseCache.ScoreDeleted -= OnScoreDeleted;
            ScoreDatabaseCache.LocalMapScoresDeleted -= OnMapLocalScoresDeleted;

            if (Footer.Parent != null)
                Footer.Parent.SizeChanged -= OnFooterSizeChanged;

            PersonalBestAvailabilityChanged = null!;
            base.Destroy();
        }
    }
}
