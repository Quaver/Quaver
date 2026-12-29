using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     Uses the Song Select mapset surface and default row typography for an online mapset.
    /// </summary>
    internal sealed class DownloadingMapsetRow : PoolableSprite<DownloadableMapset>
    {
        private static readonly Color RankedColor = SkinV2Color.Parse("#27B06EFF");
        private static readonly Color UnrankedColor = SkinV2Color.Parse("#F9645DFF");
        private static readonly Color UnsubmittedColor = SkinV2Color.Parse("#808080FF");
        private static readonly Color MixedModeColor = SkinV2Color.Parse("#808080FF");

        private DownloadingMapsetList List { get; }
        private SkinV2SelectionMapsetRowConfig Config => List.RowConfig;
        private MapsetRowSurface Surface { get; }
        private Sprite PartialBanner { get; }
        private NineSliceSprite ProgressFill { get; }
        private NineSliceSprite OwnedOverlay { get; }
        private RowHitButton RowButton { get; }
        private MarqueeSpriteText Title { get; }
        private MarqueeSpriteText Artist { get; }
        private MarqueeSpriteText Creator { get; }
        private FlexContainer MetadataLayout { get; }
        private FlexContainer TopPills { get; }
        private FlexContainer BottomPills { get; }
        private Container BannerStatsHost { get; }
        private FlexContainer BannerPills { get; }
        private Container HiddenPills { get; }
        private RoundedButton ModePill { get; }
        private RoundedButton StatusPill { get; }
        private RoundedButton CountPill { get; }
        private RoundedButton DifficultyPill { get; }
        private Sprite DifficultyIcon { get; }
        private SpriteTextPlus MinimumDifficulty { get; }
        private SpriteTextPlus DifficultySeparator { get; }
        private SpriteTextPlus MaximumDifficulty { get; }
        private RoundedButton LongNotePill { get; }
        private RoundedButton DurationPill { get; }
        private RoundedButton BpmPill { get; }
        private WobbleFontStore RowFont { get; }
        private Texture2D Banner { get; set; }
        private Texture2D BoundPartialBanner { get; set; }
        private int RequestedBannerId { get; set; }
        private bool HasMetadata { get; set; }
        private bool HasBannerSpace { get; set; }

        public override int HEIGHT => Config.Height + List.RowGap;

        internal DownloadingMapsetRow(DownloadingMapsetList list, DownloadableMapset item, int index) : base(list, item, index)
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
            var progressCorner = (int) Math.Ceiling(Config.CornerRadius);
            var progressTextureSize = Math.Max(2, progressCorner * 2 + 2);
            ProgressFill = new NineSliceSprite
            {
                Parent = this,
                Image = RoundedRectTextureCache.Get(progressTextureSize,
                    progressTextureSize, Config.CornerRadius),
                Margins = new SliceMargins(progressCorner),
                Position = new ScalableVector2(2, 2),
                Size = new ScalableVector2(1, Math.Max(1, Height - 4)),
                Tint = list.ProgressColor,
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

            Title = CreateText(Config.TitleFont, Config.TitleFontSize, Config.TextColor);
            Artist = CreateText(Config.Font, Config.ArtistFontSize, Config.SecondaryTextColor);
            Creator = CreateText(Config.Font, Config.CreatorFontSize, Config.CreatorTextColor);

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
                ColumnGap = Config.PillGap,
                Visible = true
            };
            HiddenPills = new Container
            {
                Parent = this,
                Visible = false,
                UpdateWhenInvisible = false
            };
            BannerStatsHost = new Container
            {
                Parent = this,
                Visible = false
            };
            BannerPills = new FlexContainer
            {
                Parent = BannerStatsHost,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.PillGap
            };
            ModePill = CreatePill(TopPills, Config.PillHeight);
            StatusPill = CreatePill(TopPills, Config.PillHeight);
            CountPill = CreatePill(TopPills, Config.PillHeight);
            DifficultyPill = CreatePill(BottomPills, Config.BannerStatPillHeight);
            LongNotePill = CreatePill(BannerPills, Config.BannerStatPillHeight);
            DurationPill = CreatePill(BottomPills, Config.BannerStatPillHeight);
            BpmPill = CreatePill(BannerPills, Config.BannerStatPillHeight);
            SetPillIcon(CountPill, CapsuleIcon.Music);
            var difficultyIconSize = CapsuleIcons.GetDisplaySize(CapsuleIcon.BarChart, Config.BannerStatIconSize);
            DifficultyIcon = new Sprite
            {
                Parent = DifficultyPill,
                Region = CapsuleIcons.Get(CapsuleIcon.BarChart),
                Size = new ScalableVector2(difficultyIconSize.X, difficultyIconSize.Y),
                Tint = SkinV2Color.Parse(Config.DifficultyStatColor),
                UsePreviousSpriteBatchOptions = true
            };
            MinimumDifficulty = CreateDifficultyText();
            DifficultySeparator = CreateDifficultyText();
            DifficultySeparator.Text = "–";
            MaximumDifficulty = CreateDifficultyText();
            LongNotePill.SetIcon(UserInterface.SelectionLongNotePercentage, new Vector2(Config.BannerStatIconSize));
            LongNotePill.Icon.Tint = SkinV2Color.Parse(Config.DifficultyStatColor);
            SetPillIcon(DurationPill, CapsuleIcon.Time);
            BpmPill.SetIcon(UserInterface.SelectionBpm, new Vector2(Config.BannerStatIconSize));
            BpmPill.Icon.Tint = SkinV2Color.Parse(Config.DifficultyStatColor);

            OwnedOverlay = new NineSliceSprite
            {
                Parent = this,
                Image = RoundedRectTextureCache.Get(progressTextureSize, progressTextureSize, Config.CornerRadius),
                Margins = new SliceMargins(progressCorner),
                Size = Size,
                Tint = list.OwnedOverlayColor,
                Visible = item?.IsOwned == true,
                UsePreviousSpriteBatchOptions = true
            };

            SizeChanged += OnSizeChanged;
        }

        public override void UpdateContent(DownloadableMapset item, int index)
        {
            var changed = Item?.Id != item?.Id;
            Item = item;
            Index = index;
            if (changed)
            {
                Banner = UserInterface.DefaultBanner;
                RequestedBannerId = 0;
                List.PartialBannerCache.Unbind(PartialBanner);
                BoundPartialBanner = null;
                RowButton.ResetInteractionState();
                ProgressFill.Visible = false;
                BannerStatsHost.Visible = false;
            }

            SetText(Title, item?.Title ?? string.Empty, 1);
            SetText(Artist, item?.Artist ?? string.Empty, 1);
            SetText(Creator, item?.CreatorUsername ?? string.Empty, 1);
            Artist.Visible = !string.IsNullOrEmpty(item?.Artist);
            Creator.Visible = !string.IsNullOrEmpty(item?.CreatorUsername);

            UpdatePills();
            ResizeToList();
            Surface.Set(null, RowButton.IsHovered, List.IsSelected(Item));
            UpdatePartialBanner();
        }

        public override void Update(GameTime gameTime)
        {
            if (!Visible || Item == null)
                return;

            var canInteract = List.CanInteractWithPointer;
            RowButton.IsInteractionEnabled = canInteract;
            OwnedOverlay.Visible = Item.IsOwned;
            UpdateProgress();

            if (RequestedBannerId != Item.Id &&
                Y + Height >= -List.ContentContainer.Y &&
                Y <= -List.ContentContainer.Y + List.Height)
                RequestBanner(Item.Id);

            Surface.Set(null, RowButton.IsHovered, List.IsSelected(Item));
            UpdatePartialBanner();
            BannerStatsHost.Visible = HasMetadata && HasBannerSpace && PartialBanner.Visible &&
                                     PartialBanner.Width >= BannerPills.Width + Config.BannerStatInset * 2 &&
                                     (List.IsSelected(Item) || (canInteract && RowButton.IsHovered));
            base.Update(gameTime);
        }

        internal void SetInputEnabled(bool enabled)
        {
            if (!enabled)
                RowButton.ResetInteractionState();
            RowButton.IsInteractionEnabled = enabled;
        }

        private void UpdatePills()
        {
            var maps = Item?.Maps;
            var visible = maps != null && maps.Count > 0;
            HasMetadata = visible;
            MetadataLayout.Visible = visible;
            MetadataLayout.UpdateWhenInvisible = visible;
            if (!visible)
                return;

            var modes = maps.Select(map => map.GameMode).Distinct().ToList();
            var modeText = string.Join("/", modes.Select(mode => ModeHelper.ToShortHand(mode)));
            SetPill(ModePill, modeText, Config.PillFontSize,
                modes.Count == 1 ? GameModeHelper.GetColor(modes[0]) : MixedModeColor,
                Config.PillMinimumWidth, Config.PillHorizontalPadding);

            var status = maps.Max(map => map.RankedStatus);
            var clanRanked = maps.Any(map => map.IsClanRanked);
            var statusKey = clanRanked ? "Screen_Download_Ranked" : status switch
            {
                RankedStatus.Ranked => "Screen_Download_Ranked",
                RankedStatus.Unranked => "Screen_Download_Unranked",
                RankedStatus.DanCourse => "Screen_Download_DanCourse",
                _ => "Screen_Download_Unsubmitted"
            };
            SetPill(StatusPill, LocalizationManager.Get(statusKey).ToUpperInvariant(), Config.PillFontSize,
                status == RankedStatus.Ranked || clanRanked ? RankedColor :
                status == RankedStatus.Unranked ? UnrankedColor : UnsubmittedColor,
                Config.PillMinimumWidth, Config.PillHorizontalPadding);

            SetPill(CountPill, maps.Count.ToString("N0"),
                Config.PillFontSize, SkinV2Color.Parse(Config.BannerStatPill.Color),
                Config.PillMinimumWidth, Config.PillHorizontalPadding);

            var minimumDifficulty = maps.Min(map => map.DifficultyRating);
            var maximumDifficulty = maps.Max(map => map.DifficultyRating);
            MinimumDifficulty.Text = minimumDifficulty.ToString("0.00");
            MaximumDifficulty.Text = maximumDifficulty.ToString("0.00");
            MinimumDifficulty.Tint = ColorHelper.DifficultyToColor((float) minimumDifficulty);
            MaximumDifficulty.Tint = ColorHelper.DifficultyToColor((float) maximumDifficulty);
            DifficultySeparator.Visible = MaximumDifficulty.Visible = minimumDifficulty != maximumDifficulty;
            DifficultyPill.Tint = SkinV2Color.Parse(Config.BannerStatPill.Color);
            LayoutDifficultyPill();

            var minimumLongNotes = maps.Min(map => map.LongNotePercentage);
            var maximumLongNotes = maps.Max(map => map.LongNotePercentage);
            var longNotes = minimumLongNotes == maximumLongNotes
                ? $"{minimumLongNotes:0.#}%"
                : $"{minimumLongNotes:0.#}–{maximumLongNotes:0.#}%";
            SetPill(LongNotePill, longNotes, Config.BannerStatFontSize,
                SkinV2Color.Parse(Config.BannerStatPill.Color),
                Config.PillMinimumWidth, Config.BannerStatPillPadding);

            var length = maps.Max(map => map.Length);
            SetPill(DurationPill, TimeSpan.FromMilliseconds(Math.Max(0, length)).ToString(@"m\:ss"),
                Config.BannerStatFontSize, SkinV2Color.Parse(Config.BannerStatPill.Color),
                Config.PillMinimumWidth, Config.BannerStatPillPadding);
            SetPill(BpmPill, $"{maps.Max(map => map.Bpm):0.#} {LocalizationManager.Get("Screen_Download_BPM")}",
                Config.BannerStatFontSize, SkinV2Color.Parse(Config.BannerStatPill.Color),
                Config.PillMinimumWidth, Config.BannerStatPillPadding);
            LayoutMetadata();
        }

        private void LayoutMetadata()
        {
            if (!HasMetadata)
                return;

            var showOptional = Width >= 1100;
            ModePill.Parent = showOptional ? TopPills : HiddenPills;
            StatusPill.Parent = showOptional ? TopPills : HiddenPills;
            DurationPill.Parent = showOptional ? BottomPills : HiddenPills;

            TopPills.Size = new ScalableVector2(
                CountPill.Width + (showOptional ? ModePill.Width + StatusPill.Width + Config.PillGap * 2 : 0),
                Config.PillHeight);
            
            if (showOptional)
            {
                TopPills.SetItemOptions(ModePill, new FlexItemOptions { Basis = ModePill.Width, Shrink = 0, Order = 0 });
                TopPills.SetItemOptions(StatusPill, new FlexItemOptions { Basis = StatusPill.Width, Shrink = 0, Order = 1 });
            }
            TopPills.SetItemOptions(CountPill, new FlexItemOptions { Basis = CountPill.Width, Shrink = 0, Order = 2 });
            TopPills.RefreshLayout();

            BottomPills.Size = new ScalableVector2(
                DifficultyPill.Width + (showOptional ? DurationPill.Width + Config.PillGap : 0),
                Config.BannerStatPillHeight);
            
            BottomPills.SetItemOptions(DifficultyPill, new FlexItemOptions { Basis = DifficultyPill.Width, Shrink = 0, Order = 0 });
            
            if (showOptional)
                BottomPills.SetItemOptions(DurationPill, new FlexItemOptions { Basis = DurationPill.Width, Shrink = 0, Order = 1 });
            
            BottomPills.RefreshLayout();

            BannerPills.Size = new ScalableVector2(
                LongNotePill.Width + BpmPill.Width + Config.PillGap,
                Config.BannerStatPillHeight);
            
            BannerPills.SetItemOptions(LongNotePill, new FlexItemOptions { Basis = LongNotePill.Width, Shrink = 0, Order = 0 });
            BannerPills.SetItemOptions(BpmPill, new FlexItemOptions { Basis = BpmPill.Width, Shrink = 0, Order = 1 });
            BannerPills.RefreshLayout();
            
            BannerStatsHost.Size = BannerPills.Size;

            var width = Math.Max(TopPills.Width, BottomPills.Width);
            var height = TopPills.Height + Config.PillGap + BottomPills.Height;
            MetadataLayout.Size = new ScalableVector2(width, height);
            MetadataLayout.SetItemOptions(TopPills, new FlexItemOptions { Basis = TopPills.Height, Shrink = 0 });
            MetadataLayout.SetItemOptions(BottomPills, new FlexItemOptions { Basis = BottomPills.Height, Shrink = 0 });
            MetadataLayout.RefreshLayout();
            
            LayoutContent();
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

        private void OnSizeChanged(object sender, ScalableVector2 size)
        {
            Surface.Size = size;
            RowButton.Size = size;
            OwnedOverlay.Size = size;
            ProgressFill.Height = Math.Max(1, Height - 4);
            LayoutMetadata();
        }

        private void UpdateProgress()
        {
            if (!List.TryGetDownloadProgress(Item.Id, out var progress) || progress <= 0)
            {
                ProgressFill.Visible = false;
                return;
            }

            ProgressFill.Visible = true;
            var fillWidth = Math.Max(1, (Width - 4) * Microsoft.Xna.Framework.MathHelper.Clamp(progress, 0, 1));
            if (Math.Abs(ProgressFill.Width - fillWidth) >= 0.5f)
                ProgressFill.Width = fillWidth;
        }

        private void UpdatePartialBanner()
        {
            if (!HasBannerSpace || Banner == null || Banner.IsDisposed)
            {
                if (BoundPartialBanner != null)
                {
                    List.PartialBannerCache.Unbind(PartialBanner);
                    BoundPartialBanner = null;
                }
                return;
            }

            if (ReferenceEquals(BoundPartialBanner, Banner))
                return;

            List.PartialBannerCache.Unbind(PartialBanner);
            List.PartialBannerCache.Bind(PartialBanner, Banner);
            BoundPartialBanner = Banner;
        }

        private SpriteTextPlus CreateDifficultyText() => new(RowFont, string.Empty,
            Config.BannerStatFontSize, cache: false)
        {
            Parent = DifficultyPill,
            Tint = SkinV2Color.Parse(Config.PillTextColor),
            UsePreviousSpriteBatchOptions = true
        };

        private void LayoutDifficultyPill()
        {
            const float iconGap = 8;
            const float valueGap = 6;
            var showRange = MaximumDifficulty.Visible;
            var contentWidth = DifficultyIcon.Width + iconGap + MinimumDifficulty.Width + (showRange ? valueGap + DifficultySeparator.Width + valueGap + MaximumDifficulty.Width : 0);
            DifficultyPill.Width = Math.Max(Config.PillMinimumWidth, contentWidth + Config.BannerStatPillPadding);
            var x = (DifficultyPill.Width - contentWidth) / 2f;
            DifficultyIcon.Position = new ScalableVector2(x,
                (DifficultyPill.Height - DifficultyIcon.Height) / 2f);
            
            x += DifficultyIcon.Width + iconGap;
            MinimumDifficulty.Position = new ScalableVector2(x,
                (DifficultyPill.Height - MinimumDifficulty.Height) / 2f);
            
            if (!showRange)
                return;

            x += MinimumDifficulty.Width + valueGap;
            DifficultySeparator.Position = new ScalableVector2(x,
                (DifficultyPill.Height - DifficultySeparator.Height) / 2f);
            
            x += DifficultySeparator.Width + valueGap;
            MaximumDifficulty.Position = new ScalableVector2(x,
                (DifficultyPill.Height - MaximumDifficulty.Height) / 2f);
        }

        private void OnRowClicked(object sender, EventArgs args) => List.HandleRowClick(Item);

        private void LayoutContent()
        {
            if (Title == null)
                return;

            RowButton.Size = Size;
            var leftPadding = Math.Min(Config.LeftBorderWidth + Config.ContentStripGap, Width / 4f);
            var bannerWidth = Math.Min(Config.PartialBannerWidth, Math.Max(0, Width - Config.PartialBannerRightInset - MetadataLayout.Width - leftPadding - Config.PillGap * 2 - 80));
            HasBannerSpace = bannerWidth >= Math.Min(64, Config.PartialBannerWidth);
            PartialBanner.Size = new ScalableVector2(Math.Max(1, bannerWidth),
                Math.Min(Config.PartialBannerHeight, Math.Max(1, Height - 2)));
            
            PartialBanner.Position = new ScalableVector2(
                Width - Config.PartialBannerRightInset - bannerWidth,
                (Height - PartialBanner.Height) / 2f);
            
            BannerStatsHost.Position = new ScalableVector2(
                PartialBanner.X + PartialBanner.Width - Config.BannerStatInset - BannerPills.Width,
                PartialBanner.Y + PartialBanner.Height - Config.BannerStatInset - BannerPills.Height);
            
            if (!HasBannerSpace && BoundPartialBanner != null)
            {
                List.PartialBannerCache.Unbind(PartialBanner);
                BoundPartialBanner = null;
            }
            if (!HasBannerSpace)
            {
                PartialBanner.Visible = false;
                BannerStatsHost.Visible = false;
            }

            var metadataVisible = HasMetadata;
            MetadataLayout.Visible = metadataVisible;
            MetadataLayout.UpdateWhenInvisible = metadataVisible;
            var rightEdge = HasBannerSpace ? PartialBanner.X - Config.PillGap : Width - Config.Padding;
            if (metadataVisible)
                MetadataLayout.Position = new ScalableVector2(
                    Math.Max(0, rightEdge - MetadataLayout.Width),
                    Math.Max(0, (Height - MetadataLayout.Height) / 2f));

            var textRightEdge = metadataVisible ? MetadataLayout.X : rightEdge;
            var textWidth = (int) Math.Max(1, textRightEdge - Config.PillGap - leftPadding);
            SetText(Title, Item?.Title ?? string.Empty, textWidth);
            SetText(Artist, Item?.Artist ?? string.Empty, textWidth);
            SetText(Creator, Item?.CreatorUsername ?? string.Empty, textWidth);

            const float textGap = 12;
            var textHeight = Title.TextSprite.CapHeight +
                (Artist.Visible ? Artist.TextSprite.CapHeight + textGap : 0) +
                (Creator.Visible ? Creator.TextSprite.CapHeight + textGap : 0);
            
            var y = Math.Max(0, (Height - textHeight) / 2f);
            Title.Position = new ScalableVector2(leftPadding, y - Title.TextSprite.CapTopOffset);
            y += Title.TextSprite.CapHeight;
            if (Artist.Visible)
            {
                y += textGap;
                Artist.Position = new ScalableVector2(leftPadding, y - Artist.TextSprite.CapTopOffset);
                y += Artist.TextSprite.CapHeight;
            }
            if (Creator.Visible)
                Creator.Position = new ScalableVector2(leftPadding, y + textGap - Creator.TextSprite.CapTopOffset);
        }

        private void RequestBanner(int mapsetId)
        {
            RequestedBannerId = mapsetId;
            _ = ImageDownloader.DownloadMapsetBanner(mapsetId).ContinueWith(task =>
            {
                if (!task.IsCompletedSuccessfully)
                    return;

                ScheduleUpdate(() =>
                {
                    if (IsDisposed || Item?.Id != mapsetId)
                        return;

                    Banner = task.Result ?? UserInterface.DefaultBanner;
                    Surface.Set(null, RowButton.IsHovered, List.IsSelected(Item));
                    UpdatePartialBanner();
                });
            });
        }

        private RoundedButton CreatePill(Drawable parent, float height) => new()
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

        private void SetPillIcon(RoundedButton pill, CapsuleIcon icon)
        {
            pill.SetIcon(CapsuleIcons.Get(icon), CapsuleIcons.GetDisplaySize(icon, Config.BannerStatIconSize));
            pill.Icon.Tint = SkinV2Color.Parse(Config.DifficultyStatColor);
        }

        private void SetPill(RoundedButton pill, string text, int fontSize, Color color, float minimumWidth, float horizontalPadding)
        {
            pill.Tint = color;
            pill.SetLabel(RowFont, text, fontSize, SkinV2Color.Parse(Config.PillTextColor));
            pill.Width = Math.Max(minimumWidth, pill.Label.Width + (pill.Icon?.Width ?? 0) + (pill.Icon == null ? 0 : 8) + horizontalPadding);
        }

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
