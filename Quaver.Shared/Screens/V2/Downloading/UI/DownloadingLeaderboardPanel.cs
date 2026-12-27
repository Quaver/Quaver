using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xna.Framework;
using Quaver.Server.Client;
using Quaver.Server.Client.Events.Scores;
using Quaver.Server.Client.Structures;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Tournament;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Scheduling;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     Shows the Song Select leaderboard rows for a downloadable map.
    ///     Online mapsets have no local Map, so scores are fetched by the selected difficulty's MD5.
    /// </summary>
    internal sealed class DownloadingLeaderboardPanel : Container
    {
        private sealed record ScoreQuery(DownloadableMap Map, LeaderboardType Type);

        private SkinV2SelectionLeftPanelConfig PanelConfig { get; }
        private SkinV2SelectionLeaderboardConfig LeaderboardConfig { get; }
        private Container Header { get; }
        private Container Content { get; }
        private RoundedButton InfoTab { get; }
        private RoundedButton LeaderboardTab { get; }
        private RoundedButton TheaterButton { get; }
        private RoundedButton WatchButton { get; }
        private V2Dropdown<LeaderboardType> TypeDropdown { get; }
        private Bindable<LeaderboardType> SelectedType { get; } = new(LeaderboardType.Global);
        private LeaderboardTheaterSelection TheaterSelection { get; } = new();
        private LeaderboardList Scores { get; }
        private LoadingWheel LoadingWheel { get; }
        private DownloadingDifficultyList InfoList { get; }
        private TaskHandler<ScoreQuery, List<Score>> FetchTask { get; }
        private DownloadableMapset? Mapset { get; set; }
        private DownloadableMap? SelectedMap { get; set; }
        private ScoreQuery? CurrentQuery { get; set; }
        private bool ShowingLeaderboard { get; set; } = true;
        private bool IsActive { get; set; }
        private bool IsLoadingReplays { get; set; }

        internal DownloadingLeaderboardPanel(SkinV2SelectionLeftPanelConfig panelConfig, SkinV2SelectionLeaderboardConfig leaderboardConfig,
            SkinV2SelectionListConfig listConfig,
            SkinV2SelectionRowConfig difficultyConfig, SkinV2SelectionSingleDifficultyConfig singleDifficultyConfig, Container overlayHost)
        {
            PanelConfig = panelConfig;
            LeaderboardConfig = leaderboardConfig;
            Size = new ScalableVector2(725, 1);
            Visible = false;

            Header = CreateSurface(panelConfig.HeaderColor);
            Content = CreateSurface(panelConfig.ContentColor);

            InfoTab = CreateTab("Difficulty List", () => ShowTab(false));
            LeaderboardTab = CreateTab("Leaderboard", () => ShowTab(true));
            TheaterButton = new RoundedButton((sender, args) => TheaterSelection.SetEnabled(!TheaterSelection.Enabled))
            {
                Parent = Header,
                Size = new ScalableVector2(leaderboardConfig.HeaderHeight, leaderboardConfig.HeaderHeight),
                CornerRadius = panelConfig.CornerRadius,
                PerformHoverFade = true
            };
            TheaterButton.SetIcon(GlobalIcons.Get(GlobalIcon.Theatre), new Vector2(leaderboardConfig.HeaderHeight));
            WatchButton = new RoundedButton((sender, args) => WatchSelectedReplays())
            {
                Parent = Header,
                Size = new ScalableVector2(1, leaderboardConfig.HeaderHeight),
                CornerRadii = new RoundedRectCornerRadii(0, panelConfig.CornerRadius, panelConfig.CornerRadius, 0),
                Tint = SkinV2Color.Parse(leaderboardConfig.WatchButtonBackgroundColor),
                Visible = false,
                PerformHoverFade = true
            };

            var dropdownStyle = new SkinV2DropdownConfig
            {
                Height = leaderboardConfig.HeaderHeight,
                ItemHeight = leaderboardConfig.HeaderHeight,
                HorizontalPadding = panelConfig.Padding,
                CornerRadius = panelConfig.CornerRadius,
                IconSize = 30,
                Font = SkinV2FontWeightsConfig.Bold,
                FontSize = panelConfig.FontSize,
                TriggerColor = panelConfig.SelectedButtonColor,
                ItemColor = SkinV2DropdownConfig.DefaultItemColor,
                HoverColor = leaderboardConfig.HoverColor,
                SelectedItemColor = panelConfig.SelectedButtonColor,
                TextColor = leaderboardConfig.TextColor,
                SelectedTextColor = leaderboardConfig.TextColor,
                IconColor = leaderboardConfig.TextColor
            };
            var leaderboardTypes = new[]
            {
                LeaderboardType.Global, LeaderboardType.All, LeaderboardType.Friends,
                LeaderboardType.Country, LeaderboardType.Clan
            };
            TypeDropdown = new V2Dropdown<LeaderboardType>(leaderboardConfig.TypeDropdownWidth,
                SelectedType, leaderboardTypes.Select(type =>
                    (DropdownEntry<LeaderboardType>) new DropdownOption<LeaderboardType>(type, SelectionLocalization.Get(type.ToString()))).ToList(),
                FontManager.GetWobbleFont(dropdownStyle.Font), dropdownStyle, overlayHost)
            {
                Parent = Header,
                Size = new ScalableVector2(leaderboardConfig.TypeDropdownWidth, leaderboardConfig.HeaderHeight)
            };

            Scores = new LeaderboardList(leaderboardConfig, TheaterSelection, ShowScoreProfile, viewScore: ShowScoreProfile)
            {
                Parent = Content
            };
            LoadingWheel = new LoadingWheel
            {
                Parent = Content,
                Size = new ScalableVector2(50, 50),
                Alpha = 0
            };
            InfoList = new DownloadingDifficultyList(listConfig, difficultyConfig, singleDifficultyConfig, SelectDifficulty)
            {
                Parent = Content,
                Visible = false
            };
            FetchTask = new TaskHandler<ScoreQuery, List<Score>>(FetchScores);
            FetchTask.OnCompleted += OnFetchedScores;
            SelectedType.ValueChanged += OnTypeChanged;
            TheaterSelection.Changed += OnTheaterSelectionChanged;
            OnlineManager.Status.ValueChanged += OnConnectionStatusChanged;
            SizeChanged += OnSizeChanged;
            OnTheaterSelectionChanged();
            ShowTab(true);
        }

        internal void SetMapset(DownloadableMapset? mapset)
        {
            if (Mapset?.Id == mapset?.Id)
                return;

            Mapset = mapset;
            SelectedMap = mapset?.Maps?.OrderBy(map => map.DifficultyRating).FirstOrDefault();
            TheaterSelection.Clear();
            InfoList.SetMaps(mapset?.Maps, SelectedMap);
            InfoTab.Visible = mapset?.Maps?.Count > 1;
            InfoTab.UpdateWhenInvisible = InfoTab.Visible;
            ShowTab(!InfoTab.Visible);
            RequestScores();
        }

        internal void SetActive(bool active)
        {
            if (IsActive == active)
                return;

            IsActive = active;
            Visible = active;
            UpdateWhenInvisible = active;
            Scores.SetActive(active && ShowingLeaderboard);
            InfoList.SetActive(active && !ShowingLeaderboard);
            if (active)
                RequestScores();
            else
            {
                FetchTask.Cancel();
                TypeDropdown.CloseImmediately();
            }
            OnTheaterSelectionChanged();
        }

        private Container CreateSurface(string color)
        {
            var surface = new Container { Parent = this };
            var radius = PanelConfig.CornerRadius;
            var corner = (int) Math.Ceiling(radius);
            var background = new NineSliceSprite
            {
                Parent = surface,
                Image = RoundedRectTextureCache.Get(corner * 2 + 2, corner * 2 + 2, radius),
                Margins = new SliceMargins(corner),
                Tint = SkinV2Color.Parse(color),
                UsePreviousSpriteBatchOptions = true
            };
            surface.SizeChanged += (sender, size) => background.Size = size;
            return surface;
        }

        private RoundedButton CreateTab(string label, Action selected)
        {
            var button = new RoundedButton((sender, args) => selected())
            {
                Parent = Header,
                Size = new ScalableVector2(1, PanelConfig.ButtonHeight),
                WidthMode = ButtonSizeMode.Auto,
                AutoSizePadding = new Vector2(PanelConfig.ButtonHorizontalPadding * 2, 0),
                CornerRadius = PanelConfig.CornerRadius,
                PerformHoverFade = true
            };
            button.SetLabel(FontManager.GetWobbleFont(PanelConfig.Font), label,
                PanelConfig.FontSize, SkinV2Color.Parse(PanelConfig.TextColor));
            return button;
        }

        private void SelectDifficulty(DownloadableMap map)
        {
            if (SelectedMap?.Id == map.Id)
                return;

            SelectedMap = map;
            TheaterSelection.Clear();
            RequestScores();
        }

        private void ShowTab(bool leaderboard)
        {
            if (Mapset?.Maps?.Count <= 1)
                leaderboard = true;

            ShowingLeaderboard = leaderboard;
            InfoTab.Tint = SkinV2Color.Parse(leaderboard ? PanelConfig.UnselectedButtonColor : PanelConfig.SelectedButtonColor);
            LeaderboardTab.Tint = SkinV2Color.Parse(leaderboard ? PanelConfig.SelectedButtonColor : PanelConfig.UnselectedButtonColor);
            LeaderboardTab.Visible = !leaderboard;
            LeaderboardTab.UpdateWhenInvisible = !leaderboard;
            
            InfoList.Visible = !leaderboard;
            InfoList.UpdateWhenInvisible = !leaderboard;
            
            Scores.Visible = leaderboard;
            Scores.UpdateWhenInvisible = leaderboard;
            Scores.SetActive(IsActive && leaderboard);
            
            InfoList.SetActive(IsActive && !leaderboard);
            LoadingWheel.Visible = leaderboard;
            TheaterButton.Visible = leaderboard;
            WatchButton.Visible = leaderboard && TheaterSelection.Enabled;
            
            TypeDropdown.Visible = leaderboard;
            TypeDropdown.UpdateWhenInvisible = leaderboard;
            
            if (!leaderboard)
                TypeDropdown.CloseImmediately();
            
            OnTheaterSelectionChanged();
        }

        private void RequestScores()
        {
            CurrentQuery = SelectedMap == null ? null : new ScoreQuery(SelectedMap, SelectedType.Value);
            Scores.SetScores(new List<Score>(), false);
            LayoutPanel();
            if (!IsActive || CurrentQuery == null)
            {
                FetchTask.Cancel();
                LoadingWheel.Alpha = 0;
                return;
            }

            LoadingWheel.Alpha = 1;
            FetchTask.Run(CurrentQuery, 250);
        }

        private static List<Score> FetchScores(ScoreQuery query, CancellationToken token)
        {
            try
            {
                if (token.IsCancellationRequested || !OnlineManager.Connected ||
                    string.IsNullOrEmpty(query.Map.Md5))
                    return new List<Score>();

                var client = OnlineManager.Client;
                Scoreboard? response;
                if (query.Type == LeaderboardType.Clan)
                    response = client?.GetClanScoreboard(query.Map.Md5);
                else
                {
                    var scoreboard = query.Type switch
                    {
                        LeaderboardType.All => OnlineScoreboard.All,
                        LeaderboardType.Friends => OnlineScoreboard.Friends,
                        LeaderboardType.Country => OnlineScoreboard.Country,
                        _ => OnlineScoreboard.Global
                    };
                    if (scoreboard == OnlineScoreboard.Country &&
                        (!OnlineManager.IsDonator || OnlineManager.Self?.OnlineUser == null))
                        return new List<Score>();

                    var country = scoreboard == OnlineScoreboard.Country
                        ? OnlineManager.Self.OnlineUser.CountryFlag?.ToUpperInvariant() : null;
                    response = client?.RetrieveScoreboard(query.Map.Id, query.Map.Md5,
                        scoreboard, 0, country);
                }

                if (token.IsCancellationRequested)
                    return new List<Score>();

                return response?.Scores?.Select(Score.FromOnlineScoreboardScore).ToList()
                    ?? new List<Score>();
            }
            catch (Exception exception)
            {
                Logger.Error(exception, LogType.Network);
                return new List<Score>();
            }
        }

        private void OnFetchedScores(object? sender, TaskCompleteEventArgs<ScoreQuery, List<Score>> args) =>
            ScheduleUpdate(() =>
            {
                if (IsDisposed || !IsActive || !ReferenceEquals(args.Input, CurrentQuery))
                    return;

                Scores.SetScores(args.Result ?? new List<Score>());
                LoadingWheel.Alpha = 0;
                LayoutPanel();
            });

        private void OnTypeChanged(object? sender, BindableValueChangedEventArgs<LeaderboardType> args)
        {
            if (args.Value == LeaderboardType.Clan)
                TheaterSelection.SetEnabled(false);
            else
                TheaterSelection.Clear();
            OnTheaterSelectionChanged();
            RequestScores();
        }

        private void OnConnectionStatusChanged(object? sender, BindableValueChangedEventArgs<ConnectionStatus> args)
        {
            if (args.Value == ConnectionStatus.Connected)
                RequestScores();
        }

        private void OnTheaterSelectionChanged()
        {
            TheaterButton.Tint = SkinV2Color.Parse(TheaterSelection.Enabled ? PanelConfig.SelectedButtonColor : PanelConfig.UnselectedButtonColor);
            TheaterButton.CornerRadii = TheaterSelection.Enabled ? 
                new RoundedRectCornerRadii(PanelConfig.CornerRadius, 0, 0, PanelConfig.CornerRadius) : RoundedRectCornerRadii.All(PanelConfig.CornerRadius);
            TheaterButton.IsClickable = IsActive && ShowingLeaderboard && SelectedType.Value != LeaderboardType.Clan;
            TheaterButton.IsInteractionEnabled = TheaterButton.IsClickable;
            WatchButton.Visible = ShowingLeaderboard && TheaterSelection.Enabled;
            WatchButton.SetLabel(FontManager.GetWobbleFont(PanelConfig.Font), $"Watch ({TheaterSelection.SelectedScores.Count})", PanelConfig.FontSize, SkinV2Color.Parse(PanelConfig.TextColor));
            WatchButton.Width = WatchButton.Label.Width + PanelConfig.ButtonHorizontalPadding * 2;
            WatchButton.IsClickable = IsActive && ShowingLeaderboard && TheaterSelection.SelectedScores.Count >= 2;
            WatchButton.IsInteractionEnabled = WatchButton.IsClickable;
            
            LayoutPanel();
        }

        private void WatchSelectedReplays()
        {
            if (IsLoadingReplays || TheaterSelection.SelectedScores.Count < 2)
            {
                NotificationManager.Show(NotificationLevel.Warning, "Select at least 2 scores to watch.");
                return;
            }

            var localMap = SelectedMap == null ? null : MapManager.FindMapFromMd5(SelectedMap.Md5);
            if (localMap == null)
            {
                NotificationManager.Show(NotificationLevel.Warning, "Download this mapset before watching replays.");
                return;
            }

            var selected = TheaterSelection.SelectedScores.ToList();
            var mapId = SelectedMap?.Id;
            var game = (QuaverGame) GameBase.Game;
            var screen = game.CurrentScreen;
            IsLoadingReplays = true;
            DialogManager.Show(new LoadingDialog("Loading Replays", "Loading selected replays. Please wait...", () =>
                {
                    if (!Quaver.Shared.Screens.V2.Selection.UI.Panel.Panel.TryLoadReplays(
                            selected, out var replays, out var error))
                    {
                        NotificationManager.Show(NotificationLevel.Error, error);
                        AddScheduledUpdate(() => IsLoadingReplays = false);
                        return;
                    }

                    AddScheduledUpdate(() =>
                    {
                        IsLoadingReplays = false;
                        if (IsDisposed || !ReferenceEquals(game.CurrentScreen, screen) ||
                            SelectedMap?.Id != mapId)
                            return;
                        MapManager.Selected.Value = localMap;
                        screen.Exit(() => new TournamentScreen(replays));
                    });
                }));
        }

        private static void ShowScoreProfile(Score score)
        {
            if (score?.PlayerId > 0)
                BrowserHelper.OpenURL($"https://quavergame.com/users/{score.PlayerId}");
        }

        private void OnSizeChanged(object? sender, ScalableVector2 size) => LayoutPanel();

        private void LayoutPanel()
        {
            if (Header == null || Content == null || Scores == null)
                return;

            var gap = PanelConfig.Gap;
            Header.Size = new ScalableVector2(Width, PanelConfig.HeaderHeight);
            Content.Position = new ScalableVector2(0, Header.Height + gap);
            Content.Size = new ScalableVector2(Width,
                Math.Max(1, Height - Content.Y));

            InfoTab.Position = new ScalableVector2(PanelConfig.Padding, (Header.Height - InfoTab.Height) / 2f);
            var leaderboardX = InfoTab.Visible ? InfoTab.X + InfoTab.Width + PanelConfig.ButtonGap : PanelConfig.Padding;
            LeaderboardTab.Position = new ScalableVector2(leaderboardX, InfoTab.Y);
            TypeDropdown.Position = new ScalableVector2(leaderboardX, (Header.Height - TypeDropdown.Height) / 2f);
            
            var theaterWidth = TheaterButton.Width + (TheaterSelection.Enabled ? WatchButton.Width : 0);
            TheaterButton.Position = new ScalableVector2(Math.Max(leaderboardX + TypeDropdown.Width + PanelConfig.ButtonGap, Width - PanelConfig.Padding - theaterWidth),
                (Header.Height - TheaterButton.Height) / 2f);
            
            WatchButton.Position = new ScalableVector2(TheaterButton.X + TheaterButton.Width,
                TheaterButton.Y);
            
            var listY = LeaderboardConfig.Padding;
            Scores.Position = new ScalableVector2(LeaderboardConfig.Padding, listY);
            Scores.ApplySize(new ScalableVector2(
                Math.Max(1, Width - LeaderboardConfig.Padding * 2),
                Math.Max(1, Content.Height - listY - LeaderboardConfig.Padding)));
            
            LoadingWheel.Position = new ScalableVector2(
                Scores.X + (Scores.Width - LoadingWheel.Width) / 2f,
                Scores.Y + (Scores.Height - LoadingWheel.Height) / 2f);
            
            InfoList.Position = new ScalableVector2(
                LeaderboardConfig.Padding,
                LeaderboardConfig.Padding);
            
            InfoList.ApplySize(new ScalableVector2(
                Math.Max(1, Width - LeaderboardConfig.Padding * 2),
                Math.Max(1, Content.Height - LeaderboardConfig.Padding * 2)));
        }

        public override void Destroy()
        {
            FetchTask.OnCompleted -= OnFetchedScores;
            FetchTask.Dispose();
            
            SelectedType.ValueChanged -= OnTypeChanged;
            TheaterSelection.Changed -= OnTheaterSelectionChanged;
            OnlineManager.Status.ValueChanged -= OnConnectionStatusChanged;
            
            base.Destroy();
        }
    }
}
