using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Server.Client;
using Quaver.Server.Client.Structures;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble.Audio.Tracks;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Scheduling;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     Shows the Song Select leaderboard rows for a downloadable map.
    ///     Online mapsets have no local Map, so scores are fetched by the selected difficulty's MD5.
    /// </summary>
    internal sealed partial class DownloadingLeaderboardPanel : Container
    {
        private sealed record ScoreQuery(DownloadableMap Map, LeaderboardType Type);

        private const float MapViewButtonSize = 40;
        private const float MapPreviewPlayfieldOffsetY = -20;
        private const float MapPreviewSeekBarOffsetX = -11;
        private const float SvWarningMargin = 10;
        private const float SvWarningPaddingX = 12;
        private const float SvWarningPaddingY = 8;
        private const float SvWarningIconWidth = 24;
        private const float SvWarningIconHeight = 21;
        private const float SvWarningIconGap = 10;
        private const float SvWarningLineGap = 2;
        private const string SvWarningTitle = "Contains Scroll Velocities (SV)";
        private const string SvWarningBody = "Not shown in preview. May contain rapid movements or visual patterns.";

        private SkinV2SelectionLeftPanelConfig PanelConfig { get; }
        private SkinV2SelectionLeaderboardConfig LeaderboardConfig { get; }
        private Func<int, (IAudioTrack? Track, bool Failed)> GetTrackState { get; }
        private Bindable<SelectContainerPanel> ActiveLeftPanel { get; }
        private Container Header { get; }
        private Container Content { get; }
        private SkinV2FillSprite ContentBackground { get; }
        private Container MapViewContent { get; }
        private HorizontalClippingContainer? MapPreviewClip { get; set; }
        private DownloadingMapPreviewContainer? MapPreviewContent { get; set; }
        private Container? SvWarningBanner { get; set; }
        private NineSliceSprite? SvWarningBackground { get; set; }
        private Sprite? SvWarningIcon { get; set; }
        private SpriteTextPlus? SvWarningTitleText { get; set; }
        private SpriteTextPlus? SvWarningBodyText { get; set; }
        internal Drawable HeaderAnchor => Header;
        internal Drawable ContentAnchor => Content;
        internal Drawable LeaderboardAnchor => Scores;
        internal Drawable DifficultyListAnchor => InfoList;
        internal Drawable MapViewAnchor => MapViewContent;
        private RoundedButton InfoTab { get; }
        private RoundedButton LeaderboardTab { get; }
        private RoundedButton MapViewButton { get; }
        internal V2Dropdown<LeaderboardType> TypeDropdown { get; }
        private Bindable<LeaderboardType> SelectedType { get; } = new(LeaderboardType.Global);
        private LeaderboardList Scores { get; }
        private LoadingWheel LoadingWheel { get; }
        private DownloadingDifficultyList InfoList { get; }
        private TaskHandler<ScoreQuery, List<Score>> FetchTask { get; }
        private DownloadableMapset? Mapset { get; set; }
        private DownloadableMap? SelectedMap { get; set; }
        private ScoreQuery? CurrentQuery { get; set; }
        internal bool ShowingLeaderboard { get; set; } = true;
        internal bool ShowingMapPreview { get; private set; }
        private bool PreviousShowingLeaderboard { get; set; } = true;
        private bool IsActive { get; set; }

        internal bool IsMapPreviewSeekBarHovered =>
            ShowingMapPreview &&
            MapPreviewClip?.Visible == true &&
            MapPreviewClip.IsHovered() &&
            MapPreviewContent?.IsSeekBarHovered == true;

        internal DownloadingLeaderboardPanel(SkinStoreV2Lease skin, SkinV2DownloadingConfig config,
            Container overlayHost, Func<int, (IAudioTrack? Track, bool Failed)> getTrackState,
            Bindable<SelectContainerPanel> activeLeftPanel)
        {
            PanelConfig = config.LeftPanel;
            LeaderboardConfig = config.Leaderboard;
            GetTrackState = getTrackState;
            ActiveLeftPanel = activeLeftPanel;
            Size = new ScalableVector2(600, 1);
            Visible = false;

            Header = CreateSurface(SkinV2FillRenderer.Resolve(skin, PanelConfig.Header), out _);
            Content = CreateSurface(SkinV2FillRenderer.Resolve(skin, PanelConfig.Content), out var contentBackground);
            ContentBackground = contentBackground;

            InfoTab = CreateTab("Difficulty List", () => ShowTab(false));
            InfoTab.Visible = false;
            InfoTab.UpdateWhenInvisible = false;
            InfoTab.IsClickable = false;
            InfoTab.IsInteractionEnabled = false;
            LeaderboardTab = CreateTab("Leaderboard", () => ShowTab(true));

            MapViewButton = new RoundedButton((sender, args) => ToggleMapPreview())
            {
                Parent = Header,
                Alignment = Alignment.MidRight,
                X = -PanelConfig.Padding,
                Size = new ScalableVector2(MapViewButtonSize, MapViewButtonSize),
                CornerRadius = PanelConfig.CornerRadius,
                PerformHoverFade = true
            };
            MapViewButton.SetIcon(GlobalIcons.Get(GlobalIcon.ViewMap), new Vector2(MapViewButtonSize, MapViewButtonSize));

            var dropdownStyle = config.LeaderboardDropdown;
            var leaderboardTypes = new[]
            {
                LeaderboardType.Global, LeaderboardType.All, LeaderboardType.Friends,
                LeaderboardType.Country, LeaderboardType.Clan
            };
            TypeDropdown = new V2Dropdown<LeaderboardType>(LeaderboardConfig.TypeDropdownWidth,
                SelectedType, leaderboardTypes.Select(type =>
                    (DropdownEntry<LeaderboardType>) new DropdownOption<LeaderboardType>(type, SelectionLocalization.Get(type.ToString()))).ToList(),
                FontManager.GetWobbleFont(dropdownStyle.Font), dropdownStyle, overlayHost)
            {
                Parent = Header,
                Size = new ScalableVector2(LeaderboardConfig.TypeDropdownWidth, dropdownStyle.Height)
            };

            Scores = new LeaderboardList(skin, LeaderboardConfig, ShowScoreProfile,
                viewScore: ShowScoreProfile, showBeatability: false)
            {
                Parent = Content
            };
            LoadingWheel = new LoadingWheel
            {
                Parent = Content,
                Size = new ScalableVector2(50, 50),
                Alpha = 0
            };
            InfoList = new DownloadingDifficultyList(skin, config.Difficulty, SelectDifficulty)
            {
                Parent = Content,
                Visible = false
            };
            MapViewContent = new Container
            {
                Parent = Content,
                Visible = false,
                UpdateWhenInvisible = false
            };
            FetchTask = new TaskHandler<ScoreQuery, List<Score>>(FetchScores);
            FetchTask.OnCompleted += OnFetchedScores;
            SelectedType.ValueChanged += OnTypeChanged;
            OnlineManager.Status.ValueChanged += OnConnectionStatusChanged;
            SizeChanged += OnSizeChanged;
            ShowTab(true);
        }

        internal void SetMapset(DownloadableMapset? mapset)
        {
            if (ReferenceEquals(Mapset, mapset))
                return;

            var sameMapset = Mapset?.Id == mapset?.Id;
            var previousMapId = SelectedMap?.Id;
            var previousMapMd5 = SelectedMap?.Md5;
            Mapset = mapset;
            SelectedMap = (sameMapset ? mapset?.Maps?.FirstOrDefault(map => map.Id == previousMapId) : null) 
                          ?? mapset?.Maps?.OrderBy(map => map.DifficultyRating).FirstOrDefault();
            
            UpdateDifficultyList();
            if (ShowingMapPreview)
            {
                ShowMapPreview();
                MapPreviewContent?.SetMap(SelectedMap);
            }
            else
            {
                ShowTab(EditorPreview || sameMapset ? ShowingLeaderboard : !InfoTab.Visible);
            }

            if (!sameMapset || previousMapId != SelectedMap?.Id || previousMapMd5 != SelectedMap?.Md5)
                RequestScores();
            else
                LayoutPanel();
        }

        private void UpdateDifficultyList()
        {
            var maps = Mapset?.Maps;
            if (EditorPreview && (maps == null || maps.Count < 2))
                maps = DownloadingScreenView.PreviewMapsets[0].Maps;

            InfoList.SetMaps(maps, SelectedMap);
            InfoTab.Visible = maps?.Count > 1;
            InfoTab.UpdateWhenInvisible = InfoTab.Visible;
            InfoTab.IsClickable = InfoTab.Visible;
            InfoTab.IsInteractionEnabled = InfoTab.Visible;
            if (!InfoTab.Visible)
                InfoTab.ResetInteractionState();
        }

        internal void SetActive(bool active)
        {
            if (IsActive == active)
                return;

            IsActive = active;
            Visible = active;
            UpdateWhenInvisible = active;
            Scores.SetActive(active && ShowingLeaderboard && !ShowingMapPreview);
            InfoList.SetActive(active && !ShowingLeaderboard && !ShowingMapPreview);
            MapPreviewContent?.SetActive(active && ShowingMapPreview);
            ActiveLeftPanel.Value = active && ShowingMapPreview
                ? SelectContainerPanel.MapPreview
                : SelectContainerPanel.Leaderboard;
            if (active)
                RequestScores();
            else
            {
                FetchTask.Cancel();
                TypeDropdown.CloseImmediately();
            }
        }

        private Container CreateSurface(SkinV2Fill fill, out SkinV2FillSprite background)
        {
            var surface = new Container { Parent = this };
            var radius = PanelConfig.CornerRadius;
            var corner = (int) Math.Ceiling(radius);
            background = new SkinV2FillSprite
            {
                Parent = surface,
                UsePreviousSpriteBatchOptions = true
            };
            SkinV2FillRenderer.Bind(background, surface, fill,
                RoundedRectTextureCache.Get(corner * 2 + 2, corner * 2 + 2, radius), corner);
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
            if (SelectedMap?.Id != map.Id)
            {
                SelectedMap = map;
                MapPreviewContent?.SetMap(SelectedMap);
                RequestScores();
            }

            ShowTab(true);
        }

        internal void ToggleMapPreview()
        {
            if (ShowingMapPreview)
                ShowTab(PreviousShowingLeaderboard);
            else
                ShowMapPreview();
        }

        internal void ShowMapPreview()
        {
            if (!ShowingMapPreview)
                PreviousShowingLeaderboard = ShowingLeaderboard;

            ShowingMapPreview = true;
            ActiveLeftPanel.Value = IsActive ? SelectContainerPanel.MapPreview : SelectContainerPanel.Leaderboard;
            EnsureMapPreviewPanel();
            TypeDropdown.CloseImmediately();

            InfoTab.Tint = SkinV2Color.Parse(PanelConfig.UnselectedButtonColor);
            LeaderboardTab.Tint = SkinV2Color.Parse(PanelConfig.UnselectedButtonColor);
            LeaderboardTab.Visible = true;
            LeaderboardTab.UpdateWhenInvisible = true;
            LeaderboardTab.IsClickable = true;
            LeaderboardTab.IsInteractionEnabled = true;

            MapViewButton.Tint = SkinV2Color.Parse(PanelConfig.SelectedButtonColor);

            ContentBackground.Visible = false;
            ContentBackground.UpdateWhenInvisible = false;

            InfoList.Visible = false;
            InfoList.UpdateWhenInvisible = false;
            InfoList.SetActive(false);

            Scores.Visible = false;
            Scores.UpdateWhenInvisible = false;
            Scores.SetActive(false);

            LoadingWheel.Visible = false;
            TypeDropdown.Visible = false;
            TypeDropdown.UpdateWhenInvisible = false;

            MapViewContent.Visible = true;
            MapViewContent.UpdateWhenInvisible = true;
            if (MapPreviewClip != null)
            {
                MapPreviewClip.Visible = true;
                MapPreviewClip.UpdateWhenInvisible = true;
            }
            if (MapPreviewContent != null)
            {
                MapPreviewContent.Visible = true;
                MapPreviewContent.UpdateWhenInvisible = true;
                MapPreviewContent.SetEditorPreview(EditorPreview);
                MapPreviewContent.SetMap(SelectedMap);
                MapPreviewContent.SetActive(IsActive);
            }

            LayoutPanel();
        }

        private void EnsureMapPreviewPanel()
        {
            if (MapPreviewContent != null)
                return;

            MapPreviewClip = new HorizontalClippingContainer
            {
                Parent = MapViewContent,
                Size = Content.Size
            };

            MapPreviewContent = new DownloadingMapPreviewContainer(
                (int) Math.Max(1, Content.Height), GetTrackState,
                MapPreviewPlayfieldOffsetY, MapPreviewSeekBarOffsetX)
            {
                Parent = MapPreviewClip,
                Size = Content.Size,
                X = -49
            };
            MapPreviewContent.PreviewStateChanged += OnMapPreviewStateChanged;

            var radius = PanelConfig.CornerRadius;
            var corner = (int) Math.Ceiling(radius);
            SvWarningBanner = new Container
            {
                Parent = MapViewContent,
                Visible = false,
                UpdateWhenInvisible = false
            };

            SvWarningBackground = new NineSliceSprite
            {
                Parent = SvWarningBanner,
                Image = RoundedRectTextureCache.Get(corner * 2 + 2, corner * 2 + 2, radius),
                Margins = new SliceMargins(corner),
                Tint = ColorHelper.HexToColor("#181E25"),
                Alpha = 0.9f
            };

            SvWarningIcon = new Sprite
            {
                Parent = SvWarningBanner,
                Image = SkinManager.Skin.EpilepsyWarningIcon,
                Size = new ScalableVector2(SvWarningIconWidth, SvWarningIconHeight)
            };

            var font = FontManager.GetWobbleFont(Fonts.InterSemiBold);
            SvWarningTitleText = new SpriteTextPlus(font, SvWarningTitle, 15)
            {
                Parent = SvWarningBanner,
                Tint = new Color(255, 209, 67)
            };

            SvWarningBodyText = new SpriteTextPlus(font, SvWarningBody, 13)
            {
                Parent = SvWarningBanner,
                Tint = ColorHelper.HexToColor("#E2E8F0")
            };
        }

        private void OnMapPreviewStateChanged() => LayoutSvWarning();

        private void LayoutSvWarning()
        {
            if (SvWarningBanner == null || SvWarningBackground == null || SvWarningIcon == null ||
                SvWarningTitleText == null || SvWarningBodyText == null)
                return;

            if (!ShowingMapPreview || MapPreviewContent == null || !MapPreviewContent.HasScrollVelocities)
            {
                SvWarningBanner.Visible = false;
                return;
            }

            SvWarningIcon.Image = SkinManager.Skin.EpilepsyWarningIcon;

            var areaWidth = MapPreviewContent.HasVisibleSeekBar
                ? Math.Min(MapViewContent.Width, MapPreviewContent.SeekBarLeftInParent)
                : MapViewContent.Width;
            var maxBannerWidth = Math.Min(
                Math.Max(1, MapViewContent.Width - SvWarningMargin * 2),
                Math.Max(140, areaWidth - SvWarningMargin * 2));
            var maxTextWidth = Math.Max(80, maxBannerWidth - SvWarningPaddingX * 2 - SvWarningIconWidth - SvWarningIconGap);

            SvWarningTitleText.MaxWidth = maxTextWidth;
            SvWarningBodyText.MaxWidth = maxTextWidth;

            var textWidth = Math.Max(SvWarningTitleText.Width, SvWarningBodyText.Width);
            var bannerWidth = Math.Min(maxBannerWidth, textWidth + SvWarningPaddingX * 2 + SvWarningIconWidth + SvWarningIconGap);
            var textHeight = SvWarningTitleText.Height + SvWarningLineGap + SvWarningBodyText.Height;
            var bannerHeight = Math.Max(SvWarningIconHeight, textHeight) + SvWarningPaddingY * 2;

            var bannerX = Math.Clamp((areaWidth - bannerWidth) / 2f, SvWarningMargin,
                Math.Max(SvWarningMargin, MapViewContent.Width - bannerWidth - SvWarningMargin));
            var bannerY = MapPreviewContent.PreviewScrollDirection == ScrollDirection.Up
                ? Math.Max(SvWarningMargin, MapViewContent.Height - bannerHeight - SvWarningMargin)
                : SvWarningMargin;

            SvWarningBanner.Size = new ScalableVector2(bannerWidth, bannerHeight);
            SvWarningBanner.Position = new ScalableVector2(bannerX, bannerY);
            SvWarningBackground.Size = SvWarningBanner.Size;
            SvWarningIcon.Position = new ScalableVector2(SvWarningPaddingX, (bannerHeight - SvWarningIconHeight) / 2f);

            var textX = SvWarningPaddingX + SvWarningIconWidth + SvWarningIconGap;
            var textStartY = (bannerHeight - textHeight) / 2f;
            SvWarningTitleText.Position = new ScalableVector2(textX, textStartY);
            SvWarningBodyText.Position = new ScalableVector2(textX, textStartY + SvWarningTitleText.Height + SvWarningLineGap);
            SvWarningBanner.Visible = true;
        }

        internal void ShowTab(bool leaderboard)
        {
            if (!EditorPreview && Mapset?.Maps?.Count <= 1)
                leaderboard = true;

            ShowingMapPreview = false;
            ActiveLeftPanel.Value = SelectContainerPanel.Leaderboard;
            ShowingLeaderboard = leaderboard;
            PreviousShowingLeaderboard = leaderboard;

            MapViewButton.Tint = SkinV2Color.Parse(PanelConfig.UnselectedButtonColor);
            ContentBackground.Visible = true;
            ContentBackground.UpdateWhenInvisible = true;

            MapViewContent.Visible = false;
            MapViewContent.UpdateWhenInvisible = false;
            if (MapPreviewClip != null)
            {
                MapPreviewClip.Visible = false;
                MapPreviewClip.UpdateWhenInvisible = false;
            }
            if (MapPreviewContent != null)
            {
                MapPreviewContent.Visible = false;
                MapPreviewContent.UpdateWhenInvisible = false;
                MapPreviewContent.SetActive(false);
            }

            InfoTab.Tint = SkinV2Color.Parse(leaderboard ? PanelConfig.UnselectedButtonColor : PanelConfig.SelectedButtonColor);
            LeaderboardTab.Tint = SkinV2Color.Parse(leaderboard ? PanelConfig.SelectedButtonColor : PanelConfig.UnselectedButtonColor);
            LeaderboardTab.Visible = !leaderboard;
            LeaderboardTab.UpdateWhenInvisible = !leaderboard;
            LeaderboardTab.IsClickable = !leaderboard;
            LeaderboardTab.IsInteractionEnabled = !leaderboard;
            if (leaderboard)
                LeaderboardTab.ResetInteractionState();
            
            InfoList.Visible = !leaderboard;
            InfoList.UpdateWhenInvisible = !leaderboard;
            
            Scores.Visible = leaderboard;
            Scores.UpdateWhenInvisible = leaderboard;
            Scores.SetActive(IsActive && leaderboard);
            
            InfoList.SetActive(IsActive && !leaderboard);
            LoadingWheel.Visible = leaderboard;
            TypeDropdown.Visible = leaderboard;
            TypeDropdown.UpdateWhenInvisible = leaderboard;
            
            if (!leaderboard)
                TypeDropdown.CloseImmediately();

            LayoutPanel();
        }

        private void RequestScores()
        {
            if (EditorPreview)
            {
                FetchTask.Cancel();
                CurrentQuery = null;
                LoadingWheel.Alpha = 0;
                if (Scores.AvailableItems.Count == 0)
                    Scores.SetScores(LeaderboardPanel.CreatePreviewPersonalBestStore().Scores);

                LayoutPanel();
                return;
            }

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
            RequestScores();
        }

        private void OnConnectionStatusChanged(object? sender, BindableValueChangedEventArgs<ConnectionStatus> args)
        {
            if (args.Value == ConnectionStatus.Connected)
                RequestScores();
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

            var gap = ShowingMapPreview ? 0 : PanelConfig.Gap;
            Header.Size = new ScalableVector2(Width, PanelConfig.HeaderHeight);
            Content.Position = new ScalableVector2(0, Header.Height + gap);
            Content.Size = new ScalableVector2(Width,
                Math.Max(1, Height - Content.Y));

            MapViewButton.X = -PanelConfig.Padding;
            InfoTab.Position = new ScalableVector2(PanelConfig.Padding, (Header.Height - InfoTab.Height) / 2f);
            var leaderboardX = InfoTab.Visible ? InfoTab.X + InfoTab.Width + PanelConfig.ButtonGap : PanelConfig.Padding;
            LeaderboardTab.Position = new ScalableVector2(leaderboardX, InfoTab.Y);
            TypeDropdown.Position = new ScalableVector2(leaderboardX,
                (Header.Height - TypeDropdown.Height) / 2f);
            
            var listY = LeaderboardConfig.Padding;
            Scores.Position = new ScalableVector2(LeaderboardConfig.Padding, listY);
            Scores.ApplySize(new ScalableVector2(
                Math.Max(1, Width - LeaderboardConfig.Padding),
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

            MapViewContent.Size = Content.Size;
            if (MapPreviewClip != null)
                MapPreviewClip.Size = Content.Size;
            if (MapPreviewContent != null)
                MapPreviewContent.Size = Content.Size;
            LayoutSvWarning();
        }

        public override void Destroy()
        {
            FetchTask.OnCompleted -= OnFetchedScores;
            FetchTask.Dispose();
            
            SelectedType.ValueChanged -= OnTypeChanged;
            OnlineManager.Status.ValueChanged -= OnConnectionStatusChanged;
            if (MapPreviewContent != null)
            {
                MapPreviewContent.PreviewStateChanged -= OnMapPreviewStateChanged;
                MapPreviewContent.Destroy();
            }
            
            base.Destroy();
        }
    }
}
