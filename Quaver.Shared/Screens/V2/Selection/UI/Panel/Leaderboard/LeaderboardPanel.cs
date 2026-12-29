using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Quaver.API.Enums;
using Quaver.Server.Client;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Selection.UI.Leaderboard.Rankings;
using Quaver.Shared.Screens.Selection.UI.Leaderboard.Rankings.Quaver.Shared.Screens.Selection.UI.Leaderboard.Rankings;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Scheduling;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard
{
    internal enum LeaderboardPreview
    {
        None,
        Rows,
        Empty,
        PersonalBest,
        EmptyPersonalBest
    }

    /// <summary>
    ///     Leaderboard content section
    /// </summary>
    internal sealed class LeaderboardPanel : Container
    {
        private SkinV2SelectionLeaderboardConfig Config { get; }
        internal LeaderboardList Scores { get; }
        internal LeaderboardFooter Footer { get; }
        private LoadingWheel LoadingWheel { get; }
        private TaskHandler<Map, FetchedScoreStore> FetchScoreTask { get; }
        private FetchedScoreStore LastFetchedScores { get; set; }
        private LeaderboardPreview Preview { get; set; }

        internal bool HasPersonalBest { get; private set; }
        internal bool IsScrollAreaHovered => Scores.IsScrollAreaHovered;
        internal Drawable ScrollbarEditorSurface => Scores.Scrollbar.IsHovered() ? Scores.Scrollbar : Scores.ScrollbarBackground;
        internal Drawable EmptyStateEditorSurface => Scores.EmptyStateEditorSurface;
        internal Drawable PersonalBestLabelEditorSurface => Footer.LabelEditorSurface;
        internal Drawable PersonalBestPositionEditorSurface => Footer.PositionEditorSurface;
        internal Drawable PersonalBestEmptyEditorSurface => Footer.EmptyEditorSurface;
        internal event Action<bool> PersonalBestAvailabilityChanged;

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

            Scores = new LeaderboardList(skin, Config, theaterSelection, showScoreMenu)
            {
                Parent = this
            };

            LoadingWheel = new LoadingWheel
            {
                Parent = this,
                Size = new ScalableVector2(50, 50),
                Alpha = 0
            };

            FetchScoreTask = new TaskHandler<Map, FetchedScoreStore>(FetchScores);
            FetchScoreTask.OnCompleted += OnFetchedScores;

            MapManager.Selected.ValueChanged += OnMapChanged;
            ConfigManager.LeaderboardSection.ValueChanged += OnLeaderboardSectionChanged;
            ConfigManager.DisplayFailedLocalScores.ValueChanged += OnDisplayFailedLocalScoresChanged;
            ModManager.ModsChanged += OnModsChanged;
            OnlineManager.Status.ValueChanged += OnConnectionStatusChanged;
            ScoreDatabaseCache.ScoreDeleted += OnScoreDeleted;
            ScoreDatabaseCache.LocalMapScoresDeleted += OnMapLocalScoresDeleted;

            SizeChanged += OnSizeChanged;
            RequestScores();
        }

        /// <summary>
        ///     Enables leaderboard scrolling only while its tab is displayed
        /// </summary>
        internal void SetActive(bool active)
        {
            Scores.SetActive(active);
            Footer.SetActive(active);
        }

        internal void SetPreview(LeaderboardPreview preview)
        {
            if (Preview == preview)
                return;

            Preview = preview;
            RefreshScores();
        }

        /// <summary>
        ///     Clears the old rows and starts the delayed score fetch
        /// </summary>
        private void RequestScores()
        {
            LastFetchedScores = default;
            SetHasPersonalBest(false);
            RefreshScores(false);

            LoadingWheel.ClearAnimations();
            LoadingWheel.FadeTo(1, Easing.Linear, 250);

            FetchScoreTask.Run(MapManager.Selected.Value, 400);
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

        private void OnFetchedScores(object sender, TaskCompleteEventArgs<Map, FetchedScoreStore> args) =>
            ScheduleUpdate(() =>
            {
                if (IsDisposed || args.Input != MapManager.Selected.Value)
                    return;

                LoadingWheel.ClearAnimations();
                LoadingWheel.FadeTo(0, Easing.Linear, 250);

                LastFetchedScores = args.Result;
                SetHasPersonalBest(args.Result.PersonalBest != null);
                RefreshScores();
            });

        private void RefreshScores(bool loaded = true)
        {
            var scores = LastFetchedScores;
            if (Preview == LeaderboardPreview.Empty)
                scores = default;
            else if (Preview == LeaderboardPreview.Rows && !(scores.Scores?.Count > 0))
                scores = CreatePreviewPersonalBestStore();

            Scores.SetScores(scores.Scores, loaded || Preview == LeaderboardPreview.Empty);
            Footer.SetScores(Preview switch
            {
                LeaderboardPreview.EmptyPersonalBest => default,
                LeaderboardPreview.PersonalBest => CreatePreviewPersonalBestStore(),
                _ => LastFetchedScores
            });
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

        private void OnMapChanged(object sender, BindableValueChangedEventArgs<Map> args) => RequestScores();

        private void OnLeaderboardSectionChanged(object sender, BindableValueChangedEventArgs<LeaderboardType> args) => RequestScores();

        private void OnDisplayFailedLocalScoresChanged(object sender, BindableValueChangedEventArgs<bool> args)
        {
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Local)
                RequestScores();
        }

        private void OnModsChanged(object sender, ModsChangedEventArgs args)
        {
            if (ConfigManager.LeaderboardSection.Value is LeaderboardType.Mods or LeaderboardType.Rate)
                RequestScores();
        }

        private void OnConnectionStatusChanged(object sender, BindableValueChangedEventArgs<ConnectionStatus> args)
        {
            if (args.Value == ConnectionStatus.Connected && ConfigManager.LeaderboardSection.Value != LeaderboardType.Local)
                RequestScores();
        }

        private void OnScoreDeleted(object sender, ScoreDeletedEventArgs args)
        {
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Local)
                RequestScores();
        }

        private void OnMapLocalScoresDeleted(object sender, LocalScoresDeletedEventArgs args)
        {
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Local)
                RequestScores();
        }

        private void OnFooterSizeChanged(object sender, ScalableVector2 size) => Footer.Size = size;

        /// <summary>
        ///     Updates score rows after the content panel changes size
        /// </summary>
        private void OnSizeChanged(object sender, ScalableVector2 size)
        {
            var scoresY = Config.Padding;
            Scores.Position = new ScalableVector2(Config.Padding, scoresY);

            var scoresWidth = Math.Max(1, Width - Config.Padding);
            var scoresHeight = Math.Max(1, Height - scoresY - Config.Padding);
            Scores.ApplySize(new ScalableVector2(scoresWidth, scoresHeight));

            LoadingWheel.Position = new ScalableVector2(
                Scores.X + (Scores.Width - LoadingWheel.Width) / 2f,
                Scores.Y + (Scores.Height - LoadingWheel.Height) / 2f);
        }

        public override void Destroy()
        {
            FetchScoreTask.OnCompleted -= OnFetchedScores;
            FetchScoreTask.Dispose();

            MapManager.Selected.ValueChanged -= OnMapChanged;
            ModManager.ModsChanged -= OnModsChanged;

            ConfigManager.LeaderboardSection.ValueChanged -= OnLeaderboardSectionChanged;
            ConfigManager.DisplayFailedLocalScores.ValueChanged -= OnDisplayFailedLocalScoresChanged;


            OnlineManager.Status.ValueChanged -= OnConnectionStatusChanged;

            ScoreDatabaseCache.ScoreDeleted -= OnScoreDeleted;
            ScoreDatabaseCache.LocalMapScoresDeleted -= OnMapLocalScoresDeleted;

            if (Footer.Parent != null)
                Footer.Parent.SizeChanged -= OnFooterSizeChanged;

            PersonalBestAvailabilityChanged = null;
            base.Destroy();
        }
    }
}
