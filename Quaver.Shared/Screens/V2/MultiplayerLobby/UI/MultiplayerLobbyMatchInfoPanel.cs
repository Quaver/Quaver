using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     Left panel showing detailed match info, map banner, and join/spectate/history actions
    ///     for the currently selected multiplayer lobby.
    /// </summary>
    internal sealed partial class MultiplayerLobbyMatchInfoPanel : Container
    {
        private const int DetailRowCount = 11;

        private SkinV2MultiplayerLobbyMatchInfoConfig Config { get; }
        private SkinV2MultiplayerLobbyGameRowConfig RowConfig { get; }
        private MapsetPillFills Pills { get; }
        private Action<MultiplayerGame> OnJoinGame { get; }
        private Action<MultiplayerGame> OnSpectateGame { get; }
        private Action<MultiplayerGame> OnViewHistory { get; }
        private Func<bool> CanHandleInput { get; }

        private WobbleFontStore Font { get; }

        private Container Header { get; }
        private SpriteTextPlus HeaderTitle { get; }
        private RoundedButton HeaderInProgressPill { get; }
        private RoundedButton HeaderLockPill { get; }

        private Container Content { get; }
        private SpriteTextPlus EmptyText { get; }
        private Container MatchContent { get; }

        private Container BannerHost { get; }
        private Sprite BannerImage { get; }
        private RoundedButton BannerModePill { get; }
        private SkinV2StateFill BannerModeFill { get; }
        private RoundedButton BannerRulesetPill { get; }

        private ScrollContainer DetailsScroll { get; }
        private List<DetailRow> DetailRows { get; } = new List<DetailRow>();

        private Container Footer { get; }
        private RoundedButton JoinButton { get; }
        private RoundedButton SpectateButton { get; }
        private RoundedButton HistoryButton { get; }
        private IDisposable HistoryTooltip { get; }

        private RoundedTextureCache BannerCache { get; set; } = null!;
        private int BannerCacheWidth { get; set; }
        private Texture2D CurrentBanner { get; set; }
        private Texture2D BoundBanner { get; set; } = null!;
        private string RequestedBannerKey { get; set; } = null!;

        private MultiplayerGame Game { get; set; } = null!;
        private bool IsActive { get; set; } = true;
        private bool ShowingPreviewEmpty { get; set; }

        internal Drawable HeaderAnchor => Header;
        internal Drawable ContentAnchor => Content;
        internal Drawable FooterAnchor => Footer;

        internal bool IsScrollAreaHovered =>
            Visible && !ShowingPreviewEmpty && Game != null && DetailsScroll.IsHovered();

        internal MultiplayerLobbyMatchInfoPanel(
            SkinStoreV2Lease skin,
            SkinV2MultiplayerLobbyMatchInfoConfig config,
            SkinV2MultiplayerLobbyGameRowConfig rowConfig,
            Action<MultiplayerGame> onJoinGame,
            Action<MultiplayerGame> onSpectateGame,
            Action<MultiplayerGame> onViewHistory,
            Func<bool> canHandleInput)
        {
            Config = config;
            RowConfig = rowConfig;
            Pills = new MapsetPillFills(skin, rowConfig);
            OnJoinGame = onJoinGame;
            OnSpectateGame = onSpectateGame;
            OnViewHistory = onViewHistory;
            CanHandleInput = canHandleInput;
            Font = FontManager.GetWobbleFont(config.Font);
            CurrentBanner = UserInterface.DefaultBanner;

            Size = new ScalableVector2(600, 1);

            Header = CreateSurface(SkinV2FillRenderer.Resolve(skin, config.Header));
            Content = CreateSurface(SkinV2FillRenderer.Resolve(skin, config.Content));
            Footer = CreateSurface(SkinV2FillRenderer.Resolve(skin, config.Footer));
            Footer.Visible = false;
            Footer.UpdateWhenInvisible = false;

            HeaderTitle = new SpriteTextPlus(Font, MultiplayerLobbyLocalization.Get("MatchDetails"), config.TitleFontSize)
            {
                Parent = Header,
                Tint = SkinV2Color.Parse(config.TextColor)
            };

            HeaderInProgressPill = CreateBadge(Header, 28);
            SkinV2FillRenderer.Bind(HeaderInProgressPill, SkinV2FillRenderer.Resolve(skin, rowConfig.InProgressPill));
            HeaderInProgressPill.SetLabel(Font, MultiplayerLobbyLocalization.Get("InProgress").ToUpperInvariant(),
                SkinV2FontSizesConfig.TextSm, SkinV2Color.Parse(rowConfig.PillTextColor));
            HeaderInProgressPill.Width = HeaderInProgressPill.Label.Width + 20;
            HeaderInProgressPill.Visible = false;

            HeaderLockPill = CreateBadge(Header, 28);
            SkinV2FillRenderer.Bind(HeaderLockPill, SkinV2FillRenderer.Resolve(skin, rowConfig.LockPill));
            HeaderLockPill.SetLabel(Font, MultiplayerLobbyLocalization.Get("Locked").ToUpperInvariant(),
                SkinV2FontSizesConfig.TextSm, SkinV2Color.Parse(rowConfig.PillTextColor));
            HeaderLockPill.Width = HeaderLockPill.Label.Width + 20;
            HeaderLockPill.Visible = false;

            EmptyText = new SpriteTextPlus(Font, MultiplayerLobbyLocalization.Get("NoMatchSelected"), config.FontSize)
            {
                Parent = Content,
                Alignment = Alignment.MidCenter,
                TextAlignment = TextAlignment.Center,
                Tint = SkinV2Color.Parse(config.LabelColor)
            };

            MatchContent = new Container
            {
                Parent = Content,
                Visible = false,
                UpdateWhenInvisible = false
            };

            BannerHost = new Container
            {
                Parent = MatchContent
            };
            BannerImage = new Sprite
            {
                Parent = BannerHost,
                Visible = false,
                UsePreviousSpriteBatchOptions = true
            };

            BannerModePill = CreateBadge(BannerHost, rowConfig.PillHeight);
            BannerModeFill = new SkinV2StateFill(BannerModePill);
            BannerRulesetPill = CreateBadge(BannerHost, rowConfig.PillHeight);
            SkinV2FillRenderer.Bind(BannerRulesetPill, SkinV2FillRenderer.Resolve(skin, rowConfig.RulesetPill));

            DetailsScroll = new ScrollContainer(new ScalableVector2(1, 1), new ScalableVector2(1, 1))
            {
                Parent = MatchContent,
                Tint = Color.Transparent,
                CapturesMouseWheelInput = true,
                ScrollSpeed = 160,
                TimeToCompleteScroll = 800,
                EasingType = Easing.OutQuint
            };
            V2Scrollbar.Apply(DetailsScroll, config.ScrollbarWidth,
                SkinV2Color.Parse(config.ScrollbarColor),
                SkinV2Color.Parse(config.ScrollbarTrackColor),
                config.ScrollbarWidth / 2f);
            DetailsScroll.ShowScrollbarBackgroundWhenContentFits = false;
            DetailsScroll.Scrollbar.X = 0;
            DetailsScroll.ScrollbarBackground.X = 0;

            var rowFill = SkinV2FillRenderer.Resolve(skin, config.RowBackground);
            var alternateRowFill = SkinV2FillRenderer.Resolve(skin, config.AlternateRowBackground);
            for (var i = 0; i < DetailRowCount; i++)
            {
                var row = new DetailRow(Font, config, i % 2 == 1 ? alternateRowFill : rowFill);
                DetailsScroll.AddContainedDrawable(row);
                DetailRows.Add(row);
            }

            JoinButton = new RoundedButton((sender, args) =>
            {
                if (Game != null && CanInteractWithButtons() && !SkinEditorController.PreviewActive)
                    OnJoinGame(Game);
            })
            {
                Parent = Footer,
                Height = config.ActionButtonHeight,
                CornerRadius = config.CornerRadius,
                PerformHoverFade = true
            };
            SkinV2FillRenderer.Bind(JoinButton, SkinV2FillRenderer.Resolve(skin, config.JoinButton));
            var actionIconSize = new Vector2(config.ActionButtonHeight, config.ActionButtonHeight);
            JoinButton.SetIcon(GlobalIcons.Get(GlobalIcon.Play), actionIconSize);
            JoinButton.SetLabel(Font, MultiplayerLobbyLocalization.Get("JoinGame"), config.FontSize,
                SkinV2Color.Parse(config.TextColor));

            SpectateButton = new RoundedButton((sender, args) =>
            {
                if (Game != null && CanInteractWithButtons() && !SkinEditorController.PreviewActive)
                    OnSpectateGame(Game);
            })
            {
                Parent = Footer,
                Height = config.ActionButtonHeight,
                CornerRadius = config.CornerRadius,
                PerformHoverFade = true
            };
            SkinV2FillRenderer.Bind(SpectateButton, SkinV2FillRenderer.Resolve(skin, config.SpectateButton));
            SpectateButton.SetIcon(GlobalIcons.Get(GlobalIcon.Theatre), actionIconSize);
            SpectateButton.SetLabel(Font, MultiplayerLobbyLocalization.Get("SpectateGame"), config.FontSize,
                SkinV2Color.Parse(config.TextColor));
            SpectateButton.Width = SpectateButton.Label.Width + SpectateButton.Icon.Width + 28;

            HistoryButton = new RoundedButton((sender, args) =>
            {
                if (Game != null && CanInteractWithButtons() && !SkinEditorController.PreviewActive)
                    OnViewHistory(Game);
            })
            {
                Parent = Footer,
                Size = new ScalableVector2(config.ActionButtonHeight, config.ActionButtonHeight),
                CornerRadius = config.CornerRadius,
                PerformHoverFade = true
            };
            SkinV2FillRenderer.Bind(HistoryButton, SkinV2FillRenderer.Resolve(skin, config.HistoryButton));
            HistoryButton.SetIcon(GlobalIcons.Get(GlobalIcon.History), actionIconSize);
            HistoryTooltip = HistoryButton.AddTooltip(new TooltipOptions(
                MultiplayerLobbyLocalization.Get("ViewMatchHistory"))
            {
                Anchor = TooltipAnchor.BottomCenter,
                MaximumWidth = 240
            });

            BackgroundHelper.BannerLoaded += OnLocalBannerLoaded;
            SizeChanged += OnSizeChanged;
            LayoutPanel();
        }

        internal void SetGame(MultiplayerGame game)
        {
            var previousId = Game?.Id;
            var previousBannerKey = GetBannerKey(Game!);
            Game = game;

            var hasGame = game != null;
            UpdateEmptyVisibility();

            if (!hasGame)
            {
                HeaderInProgressPill.Visible = false;
                HeaderLockPill.Visible = false;
                RequestedBannerKey = null!;
                CurrentBanner = UserInterface.DefaultBanner;
                UnbindBanner();
                LayoutPanel();
                return;
            }

            if (previousId != game!.Id)
            {
                DetailsScroll.ContentContainer.Animations.Clear();
                DetailsScroll.ContentContainer.Y = DetailsScroll.TargetY = DetailsScroll.PreviousTargetY = 0;
            }

            UpdateHeaderBadges(game);
            UpdateBannerContent(game);
            UpdateDetailRows(game);

            var bannerKey = GetBannerKey(game);
            if (bannerKey != previousBannerKey || RequestedBannerKey != bannerKey)
                RequestBanner(game, bannerKey);

            LayoutPanel();
        }

        internal void PreviewEmptyState(bool visible)
        {
            if (ShowingPreviewEmpty == visible)
                return;

            ShowingPreviewEmpty = visible;
            UpdateEmptyVisibility();
            LayoutPanel();
        }

        private void UpdateEmptyVisibility()
        {
            var showMatch = Game != null && !ShowingPreviewEmpty;
            EmptyText.Visible = !showMatch;
            MatchContent.Visible = showMatch;
            MatchContent.UpdateWhenInvisible = showMatch;
            Footer.Visible = showMatch;
            Footer.UpdateWhenInvisible = showMatch;
            HeaderInProgressPill.Visible = showMatch && Game!.InProgress;
            HeaderLockPill.Visible = showMatch && Game!.HasPassword;
        }

        internal void SetActive(bool active)
        {
            if (IsActive == active)
                return;

            IsActive = active;
            Visible = active;
            UpdateWhenInvisible = active;
            DetailsScroll.InputEnabled = active && Game != null;
        }

        public override void Update(GameTime gameTime)
        {
            var canInteract = CanInteractWithButtons();
            DetailsScroll.InputEnabled = canInteract && Game != null && !ShowingPreviewEmpty && DetailsScroll.IsHovered();
            JoinButton.IsInteractionEnabled = canInteract && Footer.Visible;
            SpectateButton.IsInteractionEnabled = canInteract && Footer.Visible;
            HistoryButton.IsInteractionEnabled = canInteract && Footer.Visible;
            base.Update(gameTime);
        }

        public override void Destroy()
        {
            BackgroundHelper.BannerLoaded -= OnLocalBannerLoaded;
            SizeChanged -= OnSizeChanged;
            HistoryTooltip?.Dispose();
            UnbindBanner();
            BannerCache?.Dispose();
            base.Destroy();
        }

        private bool CanInteractWithButtons() =>
            IsActive && Visible && CanHandleInput() && !V2DropdownRegistry.HasActiveDropdown;

        private void UpdateHeaderBadges(MultiplayerGame game)
        {
            HeaderInProgressPill.Visible = !ShowingPreviewEmpty && game.InProgress;
            HeaderLockPill.Visible = !ShowingPreviewEmpty && game.HasPassword;
        }

        private void UpdateBannerContent(MultiplayerGame game)
        {
            var gameMode = (GameMode) game.GameMode;
            var pillTextColor = SkinV2Color.Parse(RowConfig.PillTextColor);
            BannerModeFill.Apply(Pills.ForMode(gameMode));
            BannerModePill.SetLabel(Font, ModeHelper.ToShortHand(gameMode),
                RowConfig.PillFontSize, pillTextColor);
            BannerModePill.Width = Math.Max(RowConfig.PillMinimumWidth,
                BannerModePill.Label.Width + RowConfig.PillHorizontalPadding);

            BannerRulesetPill.SetLabel(Font, MultiplayerGameRow.GetRulesetLabel(game.Ruleset).ToUpperInvariant(),
                RowConfig.PillFontSize, pillTextColor);
            BannerRulesetPill.Width = Math.Max(RowConfig.PillMinimumWidth,
                BannerRulesetPill.Label.Width + RowConfig.PillHorizontalPadding);
        }

        private void UpdateDetailRows(MultiplayerGame game)
        {
            var yes = MultiplayerLobbyLocalization.Get("Yes");
            var no = MultiplayerLobbyLocalization.Get("No");
            var textColor = SkinV2Color.Parse(Config.TextColor);
            var mutedColor = SkinV2Color.Parse(Config.LabelColor);
            var enabledColor = SkinV2Color.Parse(Config.EnabledValueColor);

            var localMap = FindLocalMap(game);
            var rating = localMap != null
                ? localMap.DifficultyFromMods(ModManager.Mods)
                : game.DifficultyRating;
            var mapName = (game.GetMapName() ?? string.Empty).Trim();
            var diffName = (game.GetDifficultyName() ?? string.Empty).Trim();
            var songAndDifficulty = string.IsNullOrEmpty(diffName)
                ? mapName
                : string.IsNullOrEmpty(mapName) ? diffName : $"{mapName} [{diffName}]";
            var difficultyColor = ColorHelper.DifficultyToColor((float) rating);

            var playerCount = game.PlayerIds?.Count ?? 0;
            var freeMod = game.FreeModType.HasFlag(MultiplayerFreeModType.Regular);
            var freeRate = game.FreeModType.HasFlag(MultiplayerFreeModType.Rate);

            var rows = new (string? Label, string Value, Color ValueColor)[]
            {
                (null, game.Name ?? string.Empty, textColor),
                (null, songAndDifficulty, difficultyColor),
                (MultiplayerLobbyLocalization.Get("Players"), $"{playerCount}/{game.MaxPlayers}", textColor),
                (MultiplayerLobbyLocalization.Get("FreeMod"), freeMod ? yes : no, freeMod ? enabledColor : mutedColor),
                (MultiplayerLobbyLocalization.Get("FreeRate"), freeRate ? yes : no, freeRate ? enabledColor : mutedColor),
                (MultiplayerLobbyLocalization.Get("AutoHost"), game.IsAutoHost ? yes : no, game.IsAutoHost ? enabledColor : mutedColor),
                (MultiplayerLobbyLocalization.Get("HostRotation"), game.HostRotation ? yes : no, game.HostRotation ? enabledColor : mutedColor),
                (MultiplayerLobbyLocalization.Get("EnablePreview"), game.EnablePreview ? yes : no, game.EnablePreview ? enabledColor : mutedColor),
                (MultiplayerLobbyLocalization.Get("MaximumSongLength"), FormatMaxSongLength(game.MaximumSongLength), textColor),
                (MultiplayerLobbyLocalization.Get("DifficultyRange"), FormatDifficultyRange(game.MinimumDifficultyRating, game.MaximumDifficultyRating), textColor),
                (MultiplayerLobbyLocalization.Get("LongNotePercentageRange"), FormatLongNoteRange(game.MinimumLongNotePercentage, game.MaximumLongNotePercentage), textColor)
            };

            for (var i = 0; i < DetailRows.Count && i < rows.Length; i++)
                DetailRows[i].Set(rows[i].Label!, rows[i].Value, rows[i].ValueColor);
        }

        private void RequestBanner(MultiplayerGame game, string bannerKey)
        {
            RequestedBannerKey = bannerKey;
            CurrentBanner = UserInterface.DefaultBanner;

            var localMap = FindLocalMap(game);
            if (localMap?.Mapset != null)
            {
                if (BackgroundHelper.MapsetBanners.TryGetValue(localMap.Mapset.Directory, out var cached) &&
                    cached != null && !cached.IsDisposed)
                {
                    CurrentBanner = cached;
                    BindBanner();
                    return;
                }

                BindBanner();
                BackgroundHelper.LoadMapsetBanner(localMap.Mapset);
                return;
            }

            BindBanner();
            if (game.MapsetId <= 0)
                return;

            var mapsetId = game.MapsetId;
            _ = ImageDownloader.DownloadMapsetBanner(mapsetId).ContinueWith(task =>
            {
                if (!task.IsCompletedSuccessfully)
                    return;

                ScheduleUpdate(() =>
                {
                    if (IsDisposed || Game?.MapsetId != mapsetId)
                        return;

                    CurrentBanner = task.Result ?? UserInterface.DefaultBanner;
                    BindBanner();
                });
            });
        }

        private void OnLocalBannerLoaded(object? sender, BannerLoadedEventArgs args)
        {
            if (IsDisposed || Game == null || args?.Mapset == null)
                return;

            var localMap = FindLocalMap(Game);
            if (localMap?.Mapset != args.Mapset)
                return;

            ScheduleUpdate(() =>
            {
                if (IsDisposed || Game == null)
                    return;

                var currentMap = FindLocalMap(Game);
                if (currentMap?.Mapset != args.Mapset)
                    return;

                CurrentBanner = args.Banner ?? UserInterface.DefaultBanner;
                BindBanner();
            });
        }

        private void BindBanner()
        {
            var bannerWidth = Math.Max(1, (int) Math.Round(BannerHost.Width));
            var bannerHeight = Math.Max(1, (int) Math.Round(Config.BannerHeight));
            if (bannerWidth <= 1 || CurrentBanner == null || CurrentBanner.IsDisposed)
                return;

            if (BannerCache == null || BannerCacheWidth != bannerWidth)
            {
                UnbindBanner();
                BannerCache?.Dispose();
                BannerCacheWidth = bannerWidth;
                BannerCache = new RoundedTextureCache(bannerWidth, bannerHeight, Config.CornerRadius, true);
            }

            if (ReferenceEquals(BoundBanner, CurrentBanner))
                return;

            BannerCache.Unbind(BannerImage);
            BannerCache.Bind(BannerImage, CurrentBanner);
            BoundBanner = CurrentBanner;
        }

        private void UnbindBanner()
        {
            if (BannerCache != null)
                BannerCache.Unbind(BannerImage);
            BoundBanner = null!;
            BannerImage.Visible = false;
        }

        private void OnSizeChanged(object? sender, ScalableVector2 size) => LayoutPanel();

        private void LayoutPanel()
        {
            if (Header == null || Content == null || Footer == null)
                return;

            var padding = Config.Padding;
            var gap = Config.Gap;
            var showFooter = Game != null && !ShowingPreviewEmpty;

            Header.Position = new ScalableVector2(0, 0);
            Header.Size = new ScalableVector2(Width, Config.HeaderHeight);

            HeaderTitle.Position = new ScalableVector2(padding + 6, (Header.Height - HeaderTitle.Height) / 2f);

            var badgeRight = Header.Width - padding;
            if (HeaderLockPill.Visible)
            {
                badgeRight -= HeaderLockPill.Width;
                HeaderLockPill.Position = new ScalableVector2(badgeRight, (Header.Height - HeaderLockPill.Height) / 2f);
                badgeRight -= 8;
            }
            if (HeaderInProgressPill.Visible)
            {
                badgeRight -= HeaderInProgressPill.Width;
                HeaderInProgressPill.Position = new ScalableVector2(badgeRight, (Header.Height - HeaderInProgressPill.Height) / 2f);
            }

            var actionBarY = Header.Height + gap;
            Footer.Position = new ScalableVector2(0, actionBarY);
            Footer.Size = new ScalableVector2(Width, Config.FooterHeight);
            if (showFooter)
            {
                var buttonY = (Footer.Height - Config.ActionButtonHeight) / 2f;
                const float buttonGap = 10;
                HistoryButton.Position = new ScalableVector2(Footer.Width - padding - HistoryButton.Width, buttonY);
                SpectateButton.Position = new ScalableVector2(HistoryButton.X - buttonGap - SpectateButton.Width, buttonY);

                var joinWidth = Math.Max(1, SpectateButton.X - buttonGap - padding);
                JoinButton.Position = new ScalableVector2(padding, buttonY);
                JoinButton.Size = new ScalableVector2(joinWidth, Config.ActionButtonHeight);
            }

            var contentY = showFooter ? Footer.Y + Footer.Height + gap : actionBarY;
            var contentHeight = Math.Max(1, Height - contentY);

            Content.Position = new ScalableVector2(0, contentY);
            Content.Size = new ScalableVector2(Width, contentHeight);
            EmptyText.MaxWidth = Math.Max(120, Content.Width - padding * 4);

            MatchContent.Position = new ScalableVector2(0, 0);
            MatchContent.Size = Content.Size;

            var innerWidth = Math.Max(1, Content.Width - padding * 2);
            BannerHost.Position = new ScalableVector2(padding, padding);
            BannerHost.Size = new ScalableVector2(innerWidth, Config.BannerHeight);
            BannerImage.Size = BannerHost.Size;

            var pillRight = BannerHost.Width - 12;
            BannerRulesetPill.Position = new ScalableVector2(pillRight - BannerRulesetPill.Width, 12);
            BannerModePill.Position = new ScalableVector2(BannerRulesetPill.X - RowConfig.PillGap - BannerModePill.Width, 12);

            if (Game != null)
                BindBanner();

            var scrollY = BannerHost.Y + BannerHost.Height + padding;
            var scrollHeight = Math.Max(1, Content.Height - scrollY - padding);
            DetailsScroll.Position = new ScalableVector2(padding, scrollY);
            DetailsScroll.Size = new ScalableVector2(innerWidth, scrollHeight);

            var totalRowsHeight = DetailRows.Count * Config.RowHeight +
                                  Math.Max(0, DetailRows.Count - 1) * Config.RowGap;
            var needsScroll = totalRowsHeight > scrollHeight + 0.5f;
            DetailsScroll.ShowScrollbarBackground = needsScroll;
            DetailsScroll.Scrollbar.Visible = needsScroll;

            var rowWidth = needsScroll
                ? Math.Max(1, innerWidth - Config.ScrollbarWidth - padding)
                : innerWidth;
            var y = 0f;
            for (var i = 0; i < DetailRows.Count; i++)
            {
                var row = DetailRows[i];
                row.Position = new ScalableVector2(0, y);
                row.Resize(rowWidth, Config.RowHeight);
                y += Config.RowHeight + (i + 1 < DetailRows.Count ? Config.RowGap : 0);
            }

            DetailsScroll.ContentContainer.Width = rowWidth;
            DetailsScroll.ContentContainer.Height = Math.Max(scrollHeight, y);
            DetailsScroll.ContentContainer.Y = DetailsScroll.TargetY = DetailsScroll.PreviousTargetY =
                Microsoft.Xna.Framework.MathHelper.Clamp(DetailsScroll.ContentContainer.Y,
                    Math.Min(0, scrollHeight - DetailsScroll.ContentContainer.Height), 0);
        }

        private Container CreateSurface(SkinV2Fill fill)
        {
            var surface = new Container { Parent = this };
            var radius = Config.CornerRadius;
            var corner = (int) Math.Ceiling(radius);
            var background = new SkinV2FillSprite
            {
                Parent = surface,
                UsePreviousSpriteBatchOptions = true
            };
            SkinV2FillRenderer.Bind(background, surface, fill,
                RoundedRectTextureCache.Get(corner * 2 + 2, corner * 2 + 2, radius), corner);
            return surface;
        }

        private static RoundedButton CreateBadge(Drawable parent, float height) => new RoundedButton
        {
            Parent = parent,
            Size = new ScalableVector2(height, height),
            CornerRadius = height / 2f,
            IsClickable = false,
            IsInteractionEnabled = false,
            CacheLabel = false,
            PerformHoverFade = false,
            UsePreviousSpriteBatchOptions = true
        };

        private static Map FindLocalMap(MultiplayerGame game)
        {
            if (game == null)
                return null!;

            return ((!string.IsNullOrEmpty(game.MapMd5) ? MapManager.FindMapFromMd5(game.MapMd5) : null) ??
                   (!string.IsNullOrEmpty(game.AlternativeMd5) ? MapManager.FindMapFromMd5(game.AlternativeMd5) : null))!;
        }

        private static string GetBannerKey(MultiplayerGame game) =>
            (game == null ? null : $"{game.MapsetId}:{game.MapMd5}:{game.AlternativeMd5}")!;

        private static string FormatMaxSongLength(int maxSeconds)
        {
            if (maxSeconds == 999999999 || maxSeconds <= 0)
                return MultiplayerLobbyLocalization.Get("AnyMaximumSongLength");

            var t = TimeSpan.FromSeconds(maxSeconds);
            return $"{(int) t.TotalMinutes}:{t.Seconds:00}";
        }

        private static string FormatDifficultyRange(double min, double max)
        {
            // ReSharper disable CompareOfFloatsByEqualityOperator
            if (min == 0 && (max == 9999 || max <= 0))
                return MultiplayerLobbyLocalization.Get("AnyDifficultyRange");
            // ReSharper restore CompareOfFloatsByEqualityOperator

            return $"{StringHelper.RatingToString(min)} - {StringHelper.RatingToString(max)}";
        }

        private static string FormatLongNoteRange(byte min, byte max)
        {
            if (min == 0 && max == 100)
                return MultiplayerLobbyLocalization.Get("AnyLongNotePercentageRange");

            return $"{min}-{max}%";
        }

        private sealed class DetailRow : Container
        {
            private const float HorizontalPadding = 14;
            private const float LabelValueGap = 16;

            private SkinV2FillSprite Background { get; }
            private SpriteTextPlus Label { get; }
            private MarqueeSpriteText Value { get; }

            internal DetailRow(WobbleFontStore font, SkinV2MultiplayerLobbyMatchInfoConfig config, SkinV2Fill fill)
            {
                var corner = (int) Math.Ceiling(config.CornerRadius);
                Background = new SkinV2FillSprite
                {
                    Parent = this,
                    UsePreviousSpriteBatchOptions = true
                };
                SkinV2FillRenderer.Bind(Background, this, fill,
                    RoundedRectTextureCache.Get(corner * 2 + 2, corner * 2 + 2, config.CornerRadius), corner);
                Label = new SpriteTextPlus(font, string.Empty, config.FontSize, cache: false)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = HorizontalPadding,
                    Tint = SkinV2Color.Parse(config.LabelColor),
                    UsePreviousSpriteBatchOptions = true
                };
                Value = new MarqueeSpriteText(font, string.Empty, config.FontSize, 1, cacheText: false)
                {
                    Parent = this,
                    IsActive = true,
                    UsePreviousSpriteBatchOptions = true
                };
                Value.TextSprite.Tint = SkinV2Color.Parse(config.TextColor);
            }

            internal void Set(string label, string value, Color valueColor)
            {
                var hasLabel = !string.IsNullOrEmpty(label);
                Label.Visible = hasLabel;
                Label.Text = label ?? string.Empty;

                var text = value ?? string.Empty;
                var textChanged = Value.TextSprite.Text != text;
                Value.TextSprite.Text = text;
                Value.TextSprite.Tint = valueColor;
                LayoutText(textChanged);
            }

            internal void Resize(float width, float height)
            {
                var sizeChanged = Math.Abs(Width - width) >= 0.5f || Math.Abs(Height - height) >= 0.5f;
                Size = new ScalableVector2(width, height);
                LayoutText(sizeChanged);
            }

            private void LayoutText(bool resetMarquee)
            {
                if (Width <= 0 || Height <= 0)
                    return;

                if (!Label.Visible)
                {
                    var fullWidth = Math.Max(1, Width - HorizontalPadding * 2);
                    Value.Size = new ScalableVector2(fullWidth, Height);
                    Value.Position = new ScalableVector2(HorizontalPadding, 0);
                }
                else
                {
                    var maxValueWidth = Math.Max(1, Width - HorizontalPadding - (Label.X + Label.Width + LabelValueGap));
                    var displayWidth = Math.Min(maxValueWidth, Math.Max(1, Value.TextSprite.Width));
                    Value.Size = new ScalableVector2(displayWidth, Height);
                    Value.Position = new ScalableVector2(Width - HorizontalPadding - displayWidth, 0);
                }

                if (resetMarquee)
                    Value.ResetPosition();
            }
        }
    }
}
