using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Skinning.V2;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     Multiplayer lobby listing row styled after the V2 Download mapset row,
    ///     displaying only the fields actually available on a lobby <see cref="MultiplayerGame"/>.
    /// </summary>
    internal sealed class MultiplayerGameRow : PoolableSprite<MultiplayerGame>
    {
        private MultiplayerGameList List { get; }
        private SkinV2MultiplayerLobbyGameRowConfig Config => List.RowConfig;
        private SkinV2StateFill ModeFill { get; }
        private MapsetRowSurface Surface { get; }
        private Sprite PartialBanner { get; }
        private RowHitButton RowButton { get; }

        internal MarqueeSpriteText Title { get; }
        internal MarqueeSpriteText MapName { get; }
        internal MarqueeSpriteText DifficultyName { get; }

        private FlexContainer MetadataLayout { get; }
        private FlexContainer TopPills { get; }
        private FlexContainer BottomPills { get; }
        private Container HiddenPills { get; }

        internal RoundedButton InProgressPill { get; }
        internal RoundedButton ModePill { get; }
        internal RoundedButton RulesetPill { get; }
        internal RoundedButton LockPill { get; }
        internal RoundedButton DifficultyPill { get; }
        private Sprite DifficultyIcon { get; }
        private SpriteTextPlus DifficultyText { get; }
        internal RoundedButton PlayersPill { get; }

        private WobbleFontStore RowFont { get; }
        private Texture2D Banner { get; set; }
        private Texture2D BoundPartialBanner { get; set; } = null!;
        private string RequestedBannerKey { get; set; } = null!;
        private bool HasBannerSpace { get; set; }
        private bool ShowInProgress { get; set; }
        private bool ShowLock { get; set; }

        internal bool HasInProgressPill => ShowInProgress;
        internal bool HasLockPill => ShowLock;

        public override int HEIGHT => Config.Height + List.RowGap;

        internal MultiplayerGameRow(MultiplayerGameList list, MultiplayerGame item, int index)
            : base(list, item, index)
        {
            List = list;
            RowFont = FontManager.GetWobbleFont(Config.Font);
            Banner = UserInterface.DefaultBanner;
            Size = new ScalableVector2(Config.Width, Config.Height);
            SetChildrenAlpha = true;

            Surface = new MapsetRowSurface(list.SurfaceCache, this) { Size = Size };
            PartialBanner = new Sprite
            {
                Parent = this,
                Size = new ScalableVector2(Config.PartialBannerWidth, Config.PartialBannerHeight),
                Visible = false,
                UsePreviousSpriteBatchOptions = true
            };

            RowButton = new RowHitButton
            {
                Parent = this,
                Size = Size,
                UsePreviousSpriteBatchOptions = true
            };
            RowButton.Clicked += OnRowClicked;
            RowButton.RightClicked += OnRowRightClicked;

            Title = CreateText(Config.TitleFont, Config.TitleFontSize, Config.TextColor);
            MapName = CreateText(Config.Font, Config.ArtistFontSize, Config.SecondaryTextColor);
            DifficultyName = CreateText(Config.Font, Config.CreatorFontSize, Config.CreatorTextColor);

            MetadataLayout = new FlexContainer
            {
                Parent = this,
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.FlexEnd,
                RowGap = Config.PillGap
            };
            TopPills = new FlexContainer
            {
                Parent = MetadataLayout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.PillGap
            };
            BottomPills = new FlexContainer
            {
                Parent = MetadataLayout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.PillGap
            };
            HiddenPills = new Container
            {
                Parent = this,
                Visible = false,
                UpdateWhenInvisible = false
            };

            InProgressPill = CreatePill(TopPills, Config.PillHeight);
            InProgressPill.Visible = false;
            ModePill = CreatePill(TopPills, Config.PillHeight);
            ModeFill = new SkinV2StateFill(ModePill);
            RulesetPill = CreatePill(TopPills, Config.PillHeight);

            LockPill = CreatePill(BottomPills, Config.BannerStatPillHeight);
            LockPill.Visible = false;
            DifficultyPill = CreatePill(BottomPills, Config.BannerStatPillHeight);
            var difficultyIconSize = CapsuleIcons.GetDisplaySize(CapsuleIcon.BarChart, Config.BannerStatIconSize);
            DifficultyIcon = new Sprite
            {
                Parent = DifficultyPill,
                Region = CapsuleIcons.Get(CapsuleIcon.BarChart),
                Size = new ScalableVector2(difficultyIconSize.X, difficultyIconSize.Y),
                Tint = SkinV2Color.Parse(Config.DifficultyStatColor),
                UsePreviousSpriteBatchOptions = true
            };
            DifficultyText = new SpriteTextPlus(RowFont, string.Empty, Config.BannerStatFontSize, cache: false)
            {
                Parent = DifficultyPill,
                Tint = SkinV2Color.Parse(Config.PillTextColor),
                UsePreviousSpriteBatchOptions = true
            };

            PlayersPill = CreatePill(BottomPills, Config.BannerStatPillHeight);
            PlayersPill.SetIcon(
                CapsuleIcons.Get(CapsuleIcon.Users),
                CapsuleIcons.GetDisplaySize(CapsuleIcon.Users, Config.BannerStatIconSize));
            PlayersPill.Icon.Tint = SkinV2Color.Parse(Config.DifficultyStatColor);

            SkinV2FillRenderer.Bind(InProgressPill, list.InProgressPill);
            SkinV2FillRenderer.Bind(RulesetPill, list.RulesetPill);
            SkinV2FillRenderer.Bind(LockPill, list.LockPill);
            SkinV2FillRenderer.Bind(DifficultyPill, list.DifficultyPill);
            SkinV2FillRenderer.Bind(PlayersPill, list.PlayersPill);

            SizeChanged += OnSizeChanged;
            BackgroundHelper.BannerLoaded += OnLocalBannerLoaded;
        }

        public override void UpdateContent(MultiplayerGame item, int index)
        {
            var bannerKey = GetBannerKey(item);
            var bannerChanged = RequestedBannerKey != bannerKey;
            var idChanged = Item?.Id != item?.Id;

            Item = item!;
            Index = index;

            if (idChanged)
                RowButton.ResetInteractionState();

            if (bannerChanged)
            {
                Banner = UserInterface.DefaultBanner;
                RequestedBannerKey = null!;
                List.PartialBannerCache.Unbind(PartialBanner);
                BoundPartialBanner = null!;
            }

            if (item == null)
                return;

            var mapText = (item.GetMapName() ?? string.Empty).Trim();
            var diffText = (item.GetDifficultyName() ?? string.Empty).Trim();

            MapName.Visible = !string.IsNullOrEmpty(mapText);
            DifficultyName.Visible = !string.IsNullOrEmpty(diffText);
            DifficultyName.TextSprite.Tint = ColorHelper.DifficultyToColor((float) item.DifficultyRating);

            UpdatePills();
            ResizeToList();
            Surface.Set(null!, RowButton.IsHovered, List.IsSelected(Item));
            UpdatePartialBanner();
        }

        public override void Update(GameTime gameTime)
        {
            if (!Visible || Item == null)
                return;

            var canInteract = List.CanInteractWithPointer;
            RowButton.IsInteractionEnabled = canInteract;

            var bannerKey = GetBannerKey(Item);
            if (RequestedBannerKey != bannerKey &&
                Y + Height >= -List.ContentContainer.Y &&
                Y <= -List.ContentContainer.Y + List.Height)
                RequestBanner(Item, bannerKey);

            Surface.Set(null!, RowButton.IsHovered && canInteract, List.IsSelected(Item));
            UpdatePartialBanner();
            base.Update(gameTime);
        }

        private void UpdatePills()
        {
            if (Item == null)
                return;

            ShowInProgress = Item.InProgress;
            InProgressPill.Visible = ShowInProgress;
            SetPill(InProgressPill,
                MultiplayerLobbyLocalization.Get("InProgress").ToUpperInvariant(),
                Config.PillFontSize,
                List.StatusPillWidth,
                Config.PillHorizontalPadding);

            var gameMode = (GameMode) Item.GameMode;
            var modeText = ModeHelper.ToShortHand(gameMode);
            ModeFill.Apply(List.Pills.ForMode(gameMode));
            SetPill(ModePill, modeText, Config.PillFontSize,
                Config.PillMinimumWidth, Config.PillHorizontalPadding);

            SetPill(RulesetPill, GetRulesetLabel(Item.Ruleset).ToUpperInvariant(),
                Config.PillFontSize,
                Config.PillMinimumWidth, Config.PillHorizontalPadding);

            ShowLock = Item.HasPassword;
            LockPill.Visible = ShowLock;
            SetPill(LockPill,
                MultiplayerLobbyLocalization.Get("Locked").ToUpperInvariant(),
                Config.PillFontSize,
                List.StatusPillWidth,
                Config.PillHorizontalPadding);

            var difficultyColor = ColorHelper.DifficultyToColor((float) Item.DifficultyRating);
            DifficultyText.Text = Item.DifficultyRating.ToString("0.00");
            DifficultyText.Tint = difficultyColor;
            DifficultyIcon.Tint = difficultyColor;
            LayoutDifficultyPill();

            var playerCount = Item.PlayerIds?.Count ?? 0;
            SetPill(PlayersPill, $"{playerCount}/{Item.MaxPlayers}",
                Config.BannerStatFontSize,
                Config.PillMinimumWidth, Config.BannerStatPillPadding);

            LayoutMetadata();
        }

        private void LayoutMetadata()
        {
            if (Item == null)
                return;

            var showRuleset = Width >= 920;

            var statusWidth = Math.Max(List.StatusPillWidth, Math.Max(InProgressPill.Width, LockPill.Width));
            InProgressPill.Width = statusWidth;
            LockPill.Width = statusWidth;

            InProgressPill.Parent = TopPills;
            ModePill.Parent = TopPills;
            RulesetPill.Parent = showRuleset ? TopPills : HiddenPills;

            var topWidth = InProgressPill.Width + Config.PillGap + ModePill.Width +
                           (showRuleset ? RulesetPill.Width + Config.PillGap : 0);
            TopPills.Size = new ScalableVector2(topWidth, Config.PillHeight);
            TopPills.SetItemOptions(InProgressPill, new FlexItemOptions { Basis = InProgressPill.Width, Shrink = 0, Order = 0 });
            TopPills.SetItemOptions(ModePill, new FlexItemOptions { Basis = ModePill.Width, Shrink = 0, Order = 1 });
            if (showRuleset)
                TopPills.SetItemOptions(RulesetPill, new FlexItemOptions { Basis = RulesetPill.Width, Shrink = 0, Order = 2 });
            TopPills.RefreshLayout();

            LockPill.Parent = BottomPills;
            DifficultyPill.Parent = BottomPills;
            PlayersPill.Parent = BottomPills;

            var bottomWidth = LockPill.Width + DifficultyPill.Width + PlayersPill.Width + Config.PillGap * 2;
            BottomPills.Size = new ScalableVector2(bottomWidth, Config.BannerStatPillHeight);
            BottomPills.SetItemOptions(LockPill, new FlexItemOptions { Basis = LockPill.Width, Shrink = 0, Order = 0 });
            BottomPills.SetItemOptions(DifficultyPill, new FlexItemOptions { Basis = DifficultyPill.Width, Shrink = 0, Order = 1 });
            BottomPills.SetItemOptions(PlayersPill, new FlexItemOptions { Basis = PlayersPill.Width, Shrink = 0, Order = 2 });
            BottomPills.RefreshLayout();

            var width = Math.Max(TopPills.Width, BottomPills.Width);
            var height = TopPills.Height + Config.PillGap + BottomPills.Height;
            MetadataLayout.Size = new ScalableVector2(width, height);
            MetadataLayout.SetItemOptions(TopPills, new FlexItemOptions { Basis = TopPills.Height, Shrink = 0, Order = 0 });
            MetadataLayout.SetItemOptions(BottomPills, new FlexItemOptions { Basis = BottomPills.Height, Shrink = 0, Order = 1 });
            MetadataLayout.RefreshLayout();

            LayoutContent();
        }

        private void LayoutDifficultyPill()
        {
            const float iconGap = 8;
            var contentWidth = DifficultyIcon.Width + iconGap + DifficultyText.Width;
            DifficultyPill.Width = Math.Max(Config.PillMinimumWidth, contentWidth + Config.BannerStatPillPadding);
            var x = (DifficultyPill.Width - contentWidth) / 2f;
            DifficultyIcon.Position = new ScalableVector2(x, (DifficultyPill.Height - DifficultyIcon.Height) / 2f);
            DifficultyText.Position = new ScalableVector2(x + DifficultyIcon.Width + iconGap,
                (DifficultyPill.Height - DifficultyText.Height) / 2f);
        }

        private void ResizeToList()
        {
            var width = Math.Max(1, (int) List.ContentWidth);
            X = 0;
            if (Math.Abs(Width - width) > 0.5f || Height != Config.Height)
                Size = new ScalableVector2(width, Config.Height);
            else
                LayoutContent();
        }

        private void OnSizeChanged(object? sender, ScalableVector2 size)
        {
            Surface.Size = size;
            RowButton.Size = size;
            LayoutMetadata();
        }

        private void LayoutContent()
        {
            if (Title == null)
                return;

            RowButton.Size = Size;
            var leftPadding = Math.Min(Config.LeftBorderWidth + Config.ContentStripGap, Width / 4f);
            var bannerWidth = Math.Min(Config.PartialBannerWidth,
                Math.Max(0, Width - Config.PartialBannerRightInset - MetadataLayout.Width - leftPadding - Config.PillGap * 2 - 80));
            HasBannerSpace = bannerWidth >= Math.Min(64, Config.PartialBannerWidth);
            PartialBanner.Size = new ScalableVector2(
                Math.Max(1, bannerWidth),
                Math.Min(Config.PartialBannerHeight, Math.Max(1, Height - 2)));
            PartialBanner.Position = new ScalableVector2(
                Width - Config.PartialBannerRightInset - bannerWidth,
                (Height - PartialBanner.Height) / 2f);

            if (!HasBannerSpace && BoundPartialBanner != null)
            {
                List.PartialBannerCache.Unbind(PartialBanner);
                BoundPartialBanner = null!;
            }
            if (!HasBannerSpace)
                PartialBanner.Visible = false;

            var rightEdge = HasBannerSpace ? PartialBanner.X - Config.PillGap : Width - Config.Padding;
            MetadataLayout.Position = new ScalableVector2(
                Math.Max(0, rightEdge - MetadataLayout.Width),
                Math.Max(0, (Height - MetadataLayout.Height) / 2f));

            var textWidth = (int) Math.Max(1, MetadataLayout.X - Config.PillGap - leftPadding);
            SetText(Title, Item?.Name ?? string.Empty, textWidth);
            SetText(MapName, (Item?.GetMapName() ?? string.Empty).Trim(), textWidth);
            SetText(DifficultyName, (Item?.GetDifficultyName() ?? string.Empty).Trim(), textWidth);

            const float textGap = 10;
            var textHeight = Title.TextSprite.CapHeight +
                             (MapName.Visible ? MapName.TextSprite.CapHeight + textGap : 0) +
                             (DifficultyName.Visible ? DifficultyName.TextSprite.CapHeight + textGap : 0);

            var y = Math.Max(0, (Height - textHeight) / 2f);
            Title.Position = new ScalableVector2(leftPadding, y - Title.TextSprite.CapTopOffset);
            y += Title.TextSprite.CapHeight;
            if (MapName.Visible)
            {
                y += textGap;
                MapName.Position = new ScalableVector2(leftPadding, y - MapName.TextSprite.CapTopOffset);
                y += MapName.TextSprite.CapHeight;
            }
            if (DifficultyName.Visible)
                DifficultyName.Position = new ScalableVector2(leftPadding, y + textGap - DifficultyName.TextSprite.CapTopOffset);
        }

        private void RequestBanner(MultiplayerGame game, string bannerKey)
        {
            RequestedBannerKey = bannerKey;

            var localMap = FindLocalMap(game);
            if (localMap?.Mapset != null)
            {
                if (BackgroundHelper.MapsetBanners.TryGetValue(localMap.Mapset.Directory, out var cached) &&
                    cached != null && !cached.IsDisposed)
                {
                    Banner = cached;
                    UpdatePartialBanner();
                    return;
                }

                BackgroundHelper.LoadMapsetBanner(localMap.Mapset);
                return;
            }

            if (game.MapsetId <= 0)
            {
                Banner = UserInterface.DefaultBanner;
                UpdatePartialBanner();
                return;
            }

            var mapsetId = game.MapsetId;
            _ = ImageDownloader.DownloadMapsetBanner(mapsetId).ContinueWith(task =>
            {
                if (!task.IsCompletedSuccessfully)
                    return;

                ScheduleUpdate(() =>
                {
                    if (IsDisposed || Item?.MapsetId != mapsetId)
                        return;

                    Banner = task.Result ?? UserInterface.DefaultBanner;
                    UpdatePartialBanner();
                });
            });
        }

        private void OnLocalBannerLoaded(object? sender, BannerLoadedEventArgs args)
        {
            if (IsDisposed || Item == null || args?.Mapset == null)
                return;

            var localMap = FindLocalMap(Item);
            if (localMap?.Mapset != args.Mapset)
                return;

            ScheduleUpdate(() =>
            {
                if (IsDisposed || Item == null)
                    return;

                var currentMap = FindLocalMap(Item);
                if (currentMap?.Mapset != args.Mapset)
                    return;

                Banner = args.Banner ?? UserInterface.DefaultBanner;
                UpdatePartialBanner();
            });
        }

        private void UpdatePartialBanner()
        {
            if (!HasBannerSpace || Banner == null || Banner.IsDisposed)
            {
                if (BoundPartialBanner != null)
                {
                    List.PartialBannerCache.Unbind(PartialBanner);
                    BoundPartialBanner = null!;
                }
                return;
            }

            if (ReferenceEquals(BoundPartialBanner, Banner))
                return;

            List.PartialBannerCache.Unbind(PartialBanner);
            List.PartialBannerCache.Bind(PartialBanner, Banner);
            BoundPartialBanner = Banner;
        }

        private static Map FindLocalMap(MultiplayerGame game)
        {
            if (game == null)
                return null!;

            return ((!string.IsNullOrEmpty(game.MapMd5) ? MapManager.FindMapFromMd5(game.MapMd5) : null) ??
                   (!string.IsNullOrEmpty(game.AlternativeMd5) ? MapManager.FindMapFromMd5(game.AlternativeMd5) : null))!;
        }

        private static string GetBannerKey(MultiplayerGame game) =>
            game == null ? null! : $"{game.MapsetId}:{game.MapMd5}:{game.AlternativeMd5}";

        internal static string GetRulesetLabel(MultiplayerGameRuleset ruleset) => ruleset switch
        {
            MultiplayerGameRuleset.Free_For_All => MultiplayerLobbyLocalization.Get("FreeForAll"),
            MultiplayerGameRuleset.Team => MultiplayerLobbyLocalization.Get("Team"),
            MultiplayerGameRuleset.Battle_Royale => MultiplayerLobbyLocalization.Get("BattleRoyale"),
            _ => ruleset.ToString()
        };

        private void OnRowClicked(object? sender, EventArgs args) => List.HandleRowClick(Item);

        private void OnRowRightClicked(object? sender, EventArgs args) => List.HandleRowRightClick(Item);

        private RoundedButton CreatePill(Drawable parent, float height) => new RoundedButton
        {
            Parent = parent,
            Size = new ScalableVector2(Config.PillMinimumWidth, height),
            CornerRadius = height / 2f,
            IsClickable = false,
            IsInteractionEnabled = false,
            CacheLabel = false,
            PerformHoverFade = false,
            UsePreviousSpriteBatchOptions = true
        };

        private void SetPill(RoundedButton pill, string text, int fontSize,
            float minimumWidth, float horizontalPadding)
        {
            pill.SetLabel(RowFont, text, fontSize, SkinV2Color.Parse(Config.PillTextColor));
            pill.Width = Math.Max(minimumWidth, GetPillContentWidth(pill, horizontalPadding));
        }

        private static float GetPillContentWidth(RoundedButton pill, float horizontalPadding) =>
            (pill.Label?.Width ?? 0) + (pill.Icon?.Width ?? 0) + (pill.Icon == null ? 0 : 8) + horizontalPadding;

        private MarqueeSpriteText CreateText(string font, int size, string color)
        {
            var text = new MarqueeSpriteText(FontManager.GetWobbleFont(font), string.Empty, size, 1, cacheText: false)
            {
                Parent = this,
                IsActive = true,
                UsePreviousSpriteBatchOptions = true
            };
            text.TextSprite.Tint = SkinV2Color.Parse(color);
            return text;
        }

        private static void SetText(MarqueeSpriteText text, string value, int width)
        {
            var changed = text.TextSprite.Text != value || text.Width != width;
            text.TextSprite.Text = value;
            text.Size = new ScalableVector2(width, text.TextSprite.Height);
            if (changed)
                text.ResetPosition();
        }

        public override void DrawToSpriteBatch()
        {
        }

        public override void Destroy()
        {
            SizeChanged -= OnSizeChanged;
            RowButton.Clicked -= OnRowClicked;
            RowButton.RightClicked -= OnRowRightClicked;
            BackgroundHelper.BannerLoaded -= OnLocalBannerLoaded;
            List.PartialBannerCache.Unbind(PartialBanner);
            Surface.Dispose();
            base.Destroy();
        }

        private sealed class RowHitButton : ImageButton
        {
            internal RowHitButton() : base(WobbleAssets.WhiteBox)
            {
            }

            public override void DrawToSpriteBatch()
            {
            }
        }
    }
}
