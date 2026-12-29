using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Helpers;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    /// <summary>
    ///     Displays one mapset with its banner background, metadata and source
    /// </summary>
    internal sealed class MapsetRow : SelectionListRow
    {
        private const float TextGap = 12;
        private const int BannerLoadDelayMilliseconds = 200;
        private const int SongLengthToleranceMilliseconds = 1000;

        private static readonly Color Mode4K7KColor = SkinV2Color.Parse("#5969E2FF");
        private static readonly Color ModeMixedColor = SkinV2Color.Parse("#808080FF");
        private static readonly Color StatusVariousColor = SkinV2Color.Parse("#0FBAE5FF");
        private static readonly Color StatusOsuColor = SkinV2Color.Parse("#EE5FACFF");
        private static readonly Color StatusEtternaColor = SkinV2Color.Parse("#60407FFF");
        private static readonly Color StatusRankedColor = SkinV2Color.Parse("#27B06EFF");
        private static readonly Color StatusUnrankedColor = SkinV2Color.Parse("#F9645DFF");
        private static readonly Color StatusUnsubmittedColor = SkinV2Color.Parse("#808080FF");

        private Color TextColor { get; }
        private Color CreatorTextColor { get; }
        private Color PillTextColor { get; }
        private Color SingleDifficultyBackgroundColor { get; }
        private Color SingleDifficultyTextColor { get; }
        private Color SingleDifficultyCreatorTextColor { get; }
        private Color SingleDifficultyPillTextColor { get; }
        private Color DifficultyStatColor { get; }
        protected override Color NormalBackgroundColor => List.UsesSingleDifficultyRows ? SingleDifficultyBackgroundColor : base.NormalBackgroundColor;
        private WobbleFontStore RowFont { get; }
        private bool BannerStatsDirty { get; set; } = true;

        private MarqueeSpriteText Title { get; }
        private MarqueeSpriteText Artist { get; }
        private MarqueeSpriteText Creator { get; }
        private FlexContainer SingleDifficultyHeaderLayout { get; }
        private FlexContainer SingleDifficultyTextLayout { get; }
        private Container SingleDifficultyTitleHost { get; }
        private Container SingleDifficultyCreatorHost { get; }
        private FlexContainer PillLayout { get; }
        private FlexContainer TopPillLayout { get; }
        private FlexContainer BottomPillLayout { get; }
        private RoundedButton ModePill { get; }
        private RoundedButton StatusPill { get; }
        private RoundedButton BannerDurationPill { get; }
        private RoundedButton BannerBpmPill { get; }
        private float StatusPillWidth { get; }
        private MapsetRowSurface Surface { get; }
        private Sprite PartialBanner { get; }
        private Container PartialBannerStatsHost { get; }
        private SingleDifficultyRowContent SingleDifficultyContent { get; }
        private Texture2D BannerSource { get; set; }
        private double TimeSinceBannerBound { get; set; }
        private bool BannerRequested { get; set; }
        private bool BannerEnabled { get; set; }
        private bool BoundSingleDifficultyLayout { get; set; }
        private Texture2D BoundPartialBannerSource { get; set; }
        private bool ShowsBanner => List.Config.ShowBanners && !List.HasCustomMapsetImage;
        private bool ShowsPartialBanner => ShowsBanner && List.UsesPartialBannerRows;

        internal Drawable TitleEditorSurface => Title;
        internal Drawable ArtistEditorSurface => Artist;
        internal Drawable CreatorEditorSurface => Creator;
        internal Drawable ModePillEditorSurface => ModePill;
        internal Drawable StatusPillEditorSurface => StatusPill;
        internal Drawable BannerDurationEditorSurface => BannerDurationPill;
        internal Drawable BannerBpmEditorSurface => BannerBpmPill;
        internal Drawable PartialBannerEditorSurface => PartialBanner;
        internal Drawable SingleDifficultyContentEditorSurface => SingleDifficultyContent;
        internal Drawable SingleDifficultyBackgroundEditorSurface => SingleDifficultyContent.BackgroundEditorSurface;
        internal Drawable SingleDifficultyPillEditorSurface => SingleDifficultyContent.DifficultyPillEditorSurface;
        internal Drawable SingleDifficultyStatsEditorSurface => SingleDifficultyContent.StatsEditorSurface;
        protected override bool DrawsCustomBackground => Surface.Visible;
        protected override bool UsesInteractionOverlay => true;
        protected override int RowHeight => List.MapsetRowHeight;

        internal MapsetRow(MapsetList list, SelectionListEntry item, int index) : base(list, item, index, list.MapsetConfig)
        {
            TextColor = SkinV2Color.Parse(Config.TextColor);
            CreatorTextColor = SkinV2Color.Parse(Config.CreatorTextColor);
            PillTextColor = SkinV2Color.Parse(Config.PillTextColor);
            SingleDifficultyBackgroundColor = SkinV2Color.Parse(list.SingleDifficultyConfig.Background.Color);
            SingleDifficultyTextColor = SkinV2Color.Parse(list.SingleDifficultyConfig.TextColor);
            SingleDifficultyCreatorTextColor = SkinV2Color.Parse(list.SingleDifficultyConfig.CreatorTextColor);
            SingleDifficultyPillTextColor = SkinV2Color.Parse(list.SingleDifficultyConfig.PillTextColor);
            DifficultyStatColor = SkinV2Color.Parse(Config.DifficultyStatColor);
            RowFont = FontManager.GetWobbleFont(Config.Font);

            Surface = new MapsetRowSurface(list.MapsetSurfaceCache, this) { Size = Size };
            SizeChanged += OnMapsetSizeChanged;

            PartialBanner = new Sprite
            {
                Parent = this,
                Size = new ScalableVector2(list.MapsetConfig.PartialBannerWidth,
                    list.MapsetConfig.PartialBannerHeight),
                UsePreviousSpriteBatchOptions = true,
                Visible = false
            };

            PartialBannerStatsHost = new Container
            {
                Parent = this,
                Visible = false
            };

            Title = CreateText(Config.TitleFont, Config.TitleFontSize, Config.TextColor);
            Artist = CreateText(Config.Font, Config.ArtistFontSize, Config.SecondaryTextColor);
            Creator = CreateText(Config.Font, Config.CreatorFontSize, Config.CreatorTextColor);

            SingleDifficultyHeaderLayout = new FlexContainer
            {
                Parent = this,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                JustifyContent = FlexJustifyContent.FlexStart,
                ColumnGap = Config.PillGap,
                Visible = false
            };

            SingleDifficultyTextLayout = new FlexContainer
            {
                Parent = SingleDifficultyHeaderLayout,
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.FlexStart,
                JustifyContent = FlexJustifyContent.SpaceBetween
            };

            SingleDifficultyTitleHost = new Container
            {
                Parent = SingleDifficultyTextLayout
            };

            SingleDifficultyCreatorHost = new Container
            {
                Parent = SingleDifficultyTextLayout
            };

            PillLayout = new FlexContainer
            {
                Parent = this,
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.FlexEnd,
                RowGap = Config.PillGap
            };

            TopPillLayout = new FlexContainer
            {
                Parent = PillLayout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.PillGap
            };
            BottomPillLayout = new FlexContainer
            {
                Parent = PillLayout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.PillGap
            };

            ModePill = CreateMetadataPill(TopPillLayout);
            StatusPill = CreateMetadataPill(TopPillLayout);
            StatusPillWidth = MeasureStatusPillWidth();
            BannerDurationPill = CreateBannerStatPill(BottomPillLayout, CapsuleIcons.Get(CapsuleIcon.Time));
            BannerBpmPill = CreateBannerStatPill(BottomPillLayout, UserInterface.SelectionBpm);

            SingleDifficultyContent = new SingleDifficultyRowContent(list)
            {
                Parent = this,
                Visible = false
            };
        }

        protected override void UpdateRowContent(bool sameItem)
        {
            var layoutChanged = BoundSingleDifficultyLayout != List.UsesSingleDifficultyRows;
            BoundSingleDifficultyLayout = List.UsesSingleDifficultyRows;
            UpdateLayoutParents();
            UpdatePillContent();

            if (layoutChanged)
                Surface.SetCache(List.UsesSingleDifficultyRows
                    ? List.SingleDifficultyMapsetSurfaceCache
                    : List.MapsetSurfaceCache);

            if (!sameItem)
            {
                Surface.Reset();
                ClearPartialBannerBinding();
            }

            if (!sameItem || layoutChanged)
                UpdateBannerContent();

            SingleDifficultyContent.Visible = List.UsesSingleDifficultyRows;

            BannerStatsDirty = true;
            UpdateTimingPillVisibility(reLayoutOnStatsUpdate: false);
            UpdatePillLayout();
        }

        protected override void UpdateRowLayout(float rowWidth)
        {
            if (List.UsesSingleDifficultyRows)
            {
                UpdateSingleDifficultyRowLayout(rowWidth);
                return;
            }

            var leftPadding = Math.Min(List.MapsetContentLeftInset, rowWidth / 4f);
            var rightPadding = Math.Min(Config.Padding, rowWidth / 4f);

            var pillSpace = PillLayout.Visible ? PillLayout.Width + Config.PillGap : 0;
            var partialBannerSpace = ShowsPartialBanner
                ? List.MapsetConfig.PartialBannerRightInset + List.MapsetConfig.PartialBannerWidth + Config.PillGap
                : rightPadding;

            var width = (int) Math.Max(1, rowWidth - leftPadding - partialBannerSpace - pillSpace);

            SetText(Title, Item.Mapset.Title ?? "", width);

            SetText(Artist, Item.Mapset.Artist ?? "", width);
            Artist.Visible = !string.IsNullOrEmpty(Artist.TextSprite.Text);

            var creator = Item.Mapset.Creator;
            SetText(Creator, creator ?? "", width);
            Creator.Visible = !string.IsNullOrEmpty(Creator.TextSprite.Text);

            var textHeight = Title.TextSprite.CapHeight +
                (Artist.Visible ? Artist.TextSprite.CapHeight + TextGap : 0) + 
                (Creator.Visible ? Creator.TextSprite.CapHeight + TextGap : 0);

            var y = Math.Max(0, (Height - textHeight) / 2f);
            Title.Position = new ScalableVector2(leftPadding, y - Title.TextSprite.CapTopOffset);

            y += Title.TextSprite.CapHeight;
            if (Artist.Visible)
            {
                y += TextGap;
                Artist.Position = new ScalableVector2(leftPadding, y - Artist.TextSprite.CapTopOffset);
                y += Artist.TextSprite.CapHeight;
            }

            if (Creator.Visible)
                Creator.Position = new ScalableVector2(leftPadding, y + TextGap - Creator.TextSprite.CapTopOffset);

            UpdatePillLayout();
            UpdatePartialBannerLayout(rowWidth);
        }

        private void UpdateSingleDifficultyRowLayout(float rowWidth)
        {
            var leftPadding = Math.Min(List.MapsetContentLeftInset, rowWidth / 4f);
            var rightPadding = Math.Min(Config.Padding, rowWidth / 4f);
            var headerWidth = Math.Max(1, rowWidth - leftPadding - rightPadding);

            var pillWidth = PillLayout.Visible ? PillLayout.Width : 0;
            var pillGap = PillLayout.Visible ? Config.PillGap : 0;
            var textWidth = (int) Math.Max(1, headerWidth - pillWidth - pillGap);

            var artist = Item.Mapset.Artist;
            var title = Item.Mapset.Title;
            var heading = string.IsNullOrEmpty(artist) ? title ?? "" : string.IsNullOrEmpty(title) ? artist : $"{artist} - {title}";

            SetText(Title, heading, textWidth);
            Artist.Visible = false;

            var creator = Item.Mapset.Creator;
            SetText(Creator, creator ?? "", textWidth);
            Creator.Visible = !string.IsNullOrEmpty(Creator.TextSprite.Text);

            var headerHeight = List.SingleDifficultyHeaderHeight;
            SingleDifficultyTitleHost.Size = new ScalableVector2(textWidth,
                Title.TextSprite.CapHeight);
            SingleDifficultyCreatorHost.Size = new ScalableVector2(textWidth,
                Creator.Visible ? Creator.TextSprite.CapHeight : 0);
            SingleDifficultyCreatorHost.Visible = Creator.Visible;

            Title.Position = new ScalableVector2(0, -Title.TextSprite.CapTopOffset);
            Title.Size = new ScalableVector2(textWidth, Title.TextSprite.Height);
            Creator.Position = new ScalableVector2(0, -Creator.TextSprite.CapTopOffset);
            Creator.Size = new ScalableVector2(textWidth, Creator.TextSprite.Height);

            SingleDifficultyTextLayout.Size = new ScalableVector2(textWidth, headerHeight);
            SingleDifficultyTextLayout.SetItemOptions(SingleDifficultyTitleHost, new FlexItemOptions { Basis = Title.TextSprite.CapHeight, Shrink = 0 });
            SingleDifficultyTextLayout.SetItemOptions(SingleDifficultyCreatorHost, new FlexItemOptions { Basis = Creator.Visible ? Creator.TextSprite.CapHeight : 0, Shrink = 0 });

            SingleDifficultyHeaderLayout.ColumnGap = pillGap;
            SingleDifficultyHeaderLayout.Position = new ScalableVector2(leftPadding, List.Config.SingleDifficultyTopInset);
            SingleDifficultyHeaderLayout.Size = new ScalableVector2(headerWidth, headerHeight);
            SingleDifficultyHeaderLayout.SetItemOptions(SingleDifficultyTextLayout, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1 });
            SingleDifficultyHeaderLayout.SetItemOptions(PillLayout, new FlexItemOptions { Basis = pillWidth, Shrink = 0 });
            
            SingleDifficultyHeaderLayout.RefreshLayout();
            SingleDifficultyTextLayout.RefreshLayout();

            SingleDifficultyContent.Position = new ScalableVector2(
                List.SingleDifficultyRowLeftInset,
                List.Config.SingleDifficultyTopInset + headerHeight + List.Config.SingleDifficultyHeaderGap);

            if (Item.Mapset.Maps.Count > 0)
                SingleDifficultyContent.SetMap(Item.Mapset.Maps[0], GetSingleDifficultyContentWidth(rowWidth));
        }

        private void UpdateLayoutParents()
        {
            SingleDifficultyHeaderLayout.Visible = List.UsesSingleDifficultyRows;
            Title.TextSprite.Tint = List.UsesSingleDifficultyRows ? SingleDifficultyTextColor : TextColor;
            Creator.TextSprite.Tint = List.UsesSingleDifficultyRows ? SingleDifficultyCreatorTextColor : CreatorTextColor;

            if (List.UsesSingleDifficultyRows)
            {
                if (Title.Parent != SingleDifficultyTitleHost)
                    Title.Parent = SingleDifficultyTitleHost;

                if (Creator.Parent != SingleDifficultyCreatorHost)
                    Creator.Parent = SingleDifficultyCreatorHost;

                if (PillLayout.Parent != SingleDifficultyHeaderLayout)
                    PillLayout.Parent = SingleDifficultyHeaderLayout;

                return;
            }

            if (Title.Parent != this)
                Title.Parent = this;

            if (Creator.Parent != this)
                Creator.Parent = this;

            if (PillLayout.Parent != this)
                PillLayout.Parent = this;
        }

        protected override void SyncVisualState()
        {
            var selected = List.IsSelected(Item);
            Surface.Set(ShowsBanner && List.UsesFullBackgroundRows ? BannerSource : null, IsHovered, selected);
            UpdatePartialBanner();
        }

        protected override void UpdateRow(GameTime gameTime)
        {
            if (ShowsBanner != BannerEnabled)
            {
                UpdateBannerContent();
                UpdateTimingPillVisibility();
                UpdateRowLayout(Width);
            }

            if (ShowsBanner && !BannerRequested)
            {
                TimeSinceBannerBound += gameTime.ElapsedGameTime.TotalMilliseconds;
                if (TimeSinceBannerBound >= BannerLoadDelayMilliseconds)
                {
                    BannerRequested = true;
                    var banner = List.RequestBanner(Item.Mapset);
                    if (banner != null)
                        SetBanner(Item.Mapset.Directory, List.MapsetImageWidth, List.MapsetImageHeight, List.PrefersMapsetBanner, banner);
                }
            }

            SyncVisualState();
            UpdateTimingPillVisibility();
        }

        internal override void RefreshDynamicContent()
        {
            BannerStatsDirty = true;
            if (BottomPillLayout.Visible)
                EnsureBannerStatsUpdated();

            if (List.UsesSingleDifficultyRows && Item.Mapset.Maps.Count > 0)
                SingleDifficultyContent.SetMap(Item.Mapset.Maps[0], GetSingleDifficultyContentWidth(Width));

            UpdatePillLayout();
        }

        private float GetSingleDifficultyContentWidth(float rowWidth) => 
            Math.Max(1, rowWidth - List.SingleDifficultyRowLeftInset - List.Config.SingleDifficultyContentInset);

        private RoundedButton CreateMetadataPill(Container parent) => new()
        {
            Parent = parent,
            CornerRadius = 15,
            WidthMode = ButtonSizeMode.Fixed,
            AutoSizePadding = new Vector2(Config.PillHorizontalPadding, 0),
            Height = 30,
            CacheLabel = false,
            IsClickable = false,
            IsInteractionEnabled = false,
            PerformHoverFade = false,
            UsePreviousSpriteBatchOptions = true
        };

        private void UpdatePillContent()
        {
            PillLayout.Visible = Item.Mapset?.Maps?.Count > 0;
            if (!PillLayout.Visible)
                return;

            var pillTextColor = List.UsesSingleDifficultyRows ? SingleDifficultyPillTextColor : PillTextColor;
            ModePill.Height = StatusPill.Height = Config.PillHeight;
            ModePill.AutoSizePadding = StatusPill.AutoSizePadding = new Vector2(Config.PillHorizontalPadding, 0);
            ModePill.CornerRadius = StatusPill.CornerRadius = Config.PillHeight / 2f;
            ModePill.SetLabel(RowFont, GetModeText(), Config.PillFontSize, pillTextColor);
            ModePill.Width = Math.Max(Config.PillMinimumWidth, ModePill.Label.Width + Config.PillHorizontalPadding);
            ModePill.Tint = GetModePillColor();

            StatusPill.SetLabel(RowFont, GetStatusText(), Config.PillFontSize, pillTextColor);
            StatusPill.Width = StatusPillWidth;
            StatusPill.Tint = GetStatusPillColor();
        }

        private float MeasureStatusPillWidth()
        {
            var font = FontManager.GetWobbleFont(Config.Font);
            var previousSize = font.FontSize;
            font.FontSize = Config.PillFontSize;
            try
            {
                return Math.Max(Config.PillMinimumWidth, font.Store.MeasureString("UNSUBMITTED").X + Config.PillHorizontalPadding);
            }
            finally
            {
                font.FontSize = previousSize;
            }
        }

        private void UpdatePillLayout()
        {
            if (!PillLayout.Visible)
                return;

            TopPillLayout.Direction = ShowsPartialBanner  ? FlexDirection.Column   : FlexDirection.Row;
            TopPillLayout.AlignItems = ShowsPartialBanner ? FlexAlignItems.FlexEnd : FlexAlignItems.Center;
            TopPillLayout.RowGap = ShowsPartialBanner     ? Config.PillGap         : 0;
            TopPillLayout.ColumnGap = ShowsPartialBanner  ? 0                      : Config.PillGap;
            TopPillLayout.Size = ShowsPartialBanner       ? new ScalableVector2(Math.Max(ModePill.Width, StatusPill.Width), ModePill.Height + Config.PillGap + StatusPill.Height)
                                                                                   : new ScalableVector2(ModePill.Width + Config.PillGap + StatusPill.Width, Math.Max(ModePill.Height, StatusPill.Height));

            TopPillLayout.SetItemOptions(ModePill, new FlexItemOptions
            {
                Basis = ShowsPartialBanner ? ModePill.Height : ModePill.Width,
                Shrink = 0
            });
            TopPillLayout.SetItemOptions(StatusPill, new FlexItemOptions
            {
                Basis = ShowsPartialBanner ? StatusPill.Height : StatusPill.Width,
                Shrink = 0
            });
            TopPillLayout.RefreshLayout();

            var statPillHeight = ShowsPartialBanner ? List.MapsetConfig.PartialBannerStatPillHeight : Config.BannerStatPillHeight;
            if (BottomPillLayout.Visible)
            {
                BannerDurationPill.Height = BannerBpmPill.Height = statPillHeight;
                BannerDurationPill.CornerRadius = BannerBpmPill.CornerRadius = statPillHeight / 2f;

                BottomPillLayout.ColumnGap = Config.PillGap;
                BottomPillLayout.Size = new ScalableVector2(
                    BannerDurationPill.Width + Config.PillGap + BannerBpmPill.Width,
                    Math.Max(BannerDurationPill.Height, BannerBpmPill.Height));

                BottomPillLayout.SetItemOptions(BannerDurationPill, new FlexItemOptions { Basis = BannerDurationPill.Width, Shrink = 0 });
                BottomPillLayout.SetItemOptions(BannerBpmPill, new FlexItemOptions { Basis = BannerBpmPill.Width, Shrink = 0 });
                BottomPillLayout.RefreshLayout();
            }

            var includesBottomPills = !List.UsesSingleDifficultyRows && !ShowsPartialBanner;
            var bottomBlockHeight = BottomPillLayout.Visible ? BottomPillLayout.Height : statPillHeight;
            var bottomBlockWidth = BottomPillLayout.Visible ? BottomPillLayout.Width : 0f;
            var blockHeight = TopPillLayout.Height + (includesBottomPills ? Config.PillGap + bottomBlockHeight : 0);
            PillLayout.RowGap = Config.PillGap;
            PillLayout.Size = new ScalableVector2(
                includesBottomPills ? Math.Max(TopPillLayout.Width, bottomBlockWidth) : TopPillLayout.Width,
                blockHeight);
            PillLayout.SetItemOptions(TopPillLayout, new FlexItemOptions { Basis = TopPillLayout.Height, Shrink = 0 });

            if (includesBottomPills)
                PillLayout.SetItemOptions(BottomPillLayout, new FlexItemOptions { Basis = bottomBlockHeight, Shrink = 0 });
            
            if (!List.UsesSingleDifficultyRows)
            {
                var y = (Height - blockHeight) / 2f;
                var right = ShowsPartialBanner
                    ? Width - List.MapsetConfig.PartialBannerRightInset - List.MapsetConfig.PartialBannerWidth - Config.PillGap
                    : Width - Config.Padding;
                PillLayout.Position = new ScalableVector2(
                    right - PillLayout.Width,
                    Math.Max(0, y));
            }
            PillLayout.RefreshLayout();
        }

        private void UpdateTimingPillVisibility(bool reLayoutOnStatsUpdate = true)
        {
            Drawable parent;
            bool visible;
            bool partialBannerHostVisible;

            if (List.UsesSingleDifficultyRows)
            {
                parent = this;
                visible = false;
                partialBannerHostVisible = false;
            }
            else if (ShowsPartialBanner)
            {
                parent = PartialBannerStatsHost;
                visible = List.IsSelected(Item) || IsHovered;
                partialBannerHostVisible = true;
            }
            else
            {
                parent = PillLayout;
                visible = List.IsSelected(Item) || IsHovered;
                partialBannerHostVisible = false;
            }

            var layoutChanged = false;
            if (!ReferenceEquals(BottomPillLayout.Parent, parent))
            {
                BottomPillLayout.Parent = parent;
                layoutChanged = true;
            }

            var visibilityChanged = BottomPillLayout.Visible != visible;
            if (visibilityChanged)
                BottomPillLayout.Visible = visible;

            if (PartialBannerStatsHost.Visible != partialBannerHostVisible)
                PartialBannerStatsHost.Visible = partialBannerHostVisible;

            var statsUpdated = visible && EnsureBannerStatsUpdated();

            if (reLayoutOnStatsUpdate && (statsUpdated || visibilityChanged))
            {
                var previousPillWidth = PillLayout.Width;
                UpdatePillLayout();

                if (partialBannerHostVisible)
                    UpdatePartialBannerLayout(Width);
                else if (Math.Abs(PillLayout.Width - previousPillWidth) > 0.01f)
                    UpdateRowLayout(Width);
            }
            else if (layoutChanged && partialBannerHostVisible)
            {
                UpdatePartialBannerLayout(Width);
            }
        }

        private bool EnsureBannerStatsUpdated()
        {
            if (!BannerStatsDirty)
                return false;

            BannerStatsDirty = false;
            UpdateBannerStatsContent();
            return true;
        }

        private void UpdatePartialBanner()
        {
            var source = ShowsPartialBanner && BannerSource != null && !BannerSource.IsDisposed
                ? BannerSource : null;

            if (ReferenceEquals(BoundPartialBannerSource, source))
                return;

            ClearPartialBannerBinding();
            if (source == null)
                return;

            List.PartialBannerCache.Bind(PartialBanner, source);
            BoundPartialBannerSource = source;
        }

        private void ClearPartialBannerBinding()
        {
            if (BoundPartialBannerSource == null)
            {
                PartialBanner.Visible = false;
                return;
            }

            List.PartialBannerCache.Unbind(PartialBanner);
            BoundPartialBannerSource = null;
        }

        private void UpdatePartialBannerLayout(float rowWidth)
        {
            if (!ShowsPartialBanner)
                return;

            var bannerX = rowWidth - List.MapsetConfig.PartialBannerRightInset - List.MapsetConfig.PartialBannerWidth;
            var bannerY = (Height - List.MapsetConfig.PartialBannerHeight) / 2f;

            PartialBanner.Size = new ScalableVector2(
                List.MapsetConfig.PartialBannerWidth,
                List.MapsetConfig.PartialBannerHeight);

            PartialBanner.Position = new ScalableVector2(bannerX, bannerY);

            PartialBannerStatsHost.Size = BottomPillLayout.Size;
            PartialBannerStatsHost.Position = new ScalableVector2(
                bannerX + List.MapsetConfig.PartialBannerWidth - Config.BannerStatInset - BottomPillLayout.Width,
                bannerY + List.MapsetConfig.PartialBannerHeight - Config.BannerStatInset - BottomPillLayout.Height);
            
            BottomPillLayout.Position = new ScalableVector2(0, 0);
        }

        private string GetModeText()
        {
            var maps = Item.Mapset.Maps;
            var firstMode = maps[0].Mode;
            var hasSecondMode = false;

            for (var i = 1; i < maps.Count; i++)
            {
                if (maps[i].Mode != firstMode)
                {
                    hasSecondMode = true;
                    break;
                }
            }

            if (!hasSecondMode)
                return ModeHelper.ToShortHand(firstMode);

            return string.Join("/", maps.Select(map => ModeHelper.ToShortHand(map.Mode)).Distinct());
        }

        private Color GetModePillColor()
        {
            var maps = Item.Mapset.Maps;
            var firstMode = maps[0].Mode;
            GameMode? secondMode = null;
            var moreThanTwo = false;

            for (var i = 1; i < maps.Count; i++)
            {
                var mode = maps[i].Mode;
                if (mode == firstMode)
                    continue;

                if (secondMode == null)
                    secondMode = mode;
                else if (secondMode.Value != mode)
                {
                    moreThanTwo = true;
                    break;
                }
            }

            if (secondMode == null)
                return GameModeHelper.GetColor(firstMode);

            if (!moreThanTwo &&
                ((firstMode == GameMode.Keys4 && secondMode.Value == GameMode.Keys7) ||
                 (firstMode == GameMode.Keys7 && secondMode.Value == GameMode.Keys4)))
                return Mode4K7KColor;

            return ModeMixedColor;
        }

        private string GetStatusText()
        {
            var maps = Item.Mapset.Maps;
            var firstGame = maps[0].Game;
            var highestStatus = maps[0].RankedStatus;

            for (var i = 1; i < maps.Count; i++)
            {
                if (maps[i].Game != firstGame)
                    return "VARIOUS";

                if (maps[i].RankedStatus > highestStatus)
                    highestStatus = maps[i].RankedStatus;
            }

            if (firstGame == MapGame.Osu)
                return "OSU!";

            if (firstGame == MapGame.Etterna)
                return "ETTERNA";

            return highestStatus switch
            {
                RankedStatus.Ranked => "RANKED",
                RankedStatus.Unranked => "UNRANKED",
                RankedStatus.DanCourse => "DAN COURSE",
                _ => "UNSUBMITTED"
            };
        }

        private Color GetStatusPillColor()
        {
            var maps = Item.Mapset.Maps;
            var firstGame = maps[0].Game;
            var highestStatus = maps[0].RankedStatus;

            for (var i = 1; i < maps.Count; i++)
            {
                if (maps[i].Game != firstGame)
                    return StatusVariousColor;

                if (maps[i].RankedStatus > highestStatus)
                    highestStatus = maps[i].RankedStatus;
            }

            if (firstGame == MapGame.Osu)
                return StatusOsuColor;

            if (firstGame == MapGame.Etterna)
                return StatusEtternaColor;

            return highestStatus switch
            {
                RankedStatus.Ranked => StatusRankedColor,
                RankedStatus.Unranked => StatusUnrankedColor,
                _ => StatusUnsubmittedColor
            };
        }

        private RoundedButton CreateBannerStatPill(Container parent, TextureRegion icon)
        {
            var pill = new RoundedButton
            {
                Parent = parent,
                WidthMode = ButtonSizeMode.Fixed,
                Height = Config.BannerStatPillHeight,
                CornerRadius = Config.BannerStatPillHeight / 2f,
                CacheLabel = false,
                IsClickable = false,
                IsInteractionEnabled = false,
                PerformHoverFade = false,
                UsePreviousSpriteBatchOptions = true
            };
            SkinV2FillRenderer.Bind(pill, List.BannerStatPill);
            pill.SetIcon(icon, new Vector2(Config.BannerStatIconSize));
            pill.Icon.Tint = DifficultyStatColor;

            return pill;
        }

        private void UpdateBannerStatsContent()
        {
            if (Item.Mapset?.Maps?.Count == 0)
                return;

            var maps = Item.Mapset.Maps;
            var hasVariousDurations = HasVariousSongLengths(maps);
            var firstBpm = DifficultyRow.GetBpmStatText(maps[0]);
            var hasVariousBpms = false;

            for (var i = 1; i < maps.Count; i++)
            {
                if (DifficultyRow.GetBpmStatText(maps[i]) != firstBpm)
                {
                    hasVariousBpms = true;
                    break;
                }
            }

            var duration = hasVariousDurations ? "VARIOUS" : DifficultyRow.GetDurationStatText(maps[0]);
            SetBannerStatLabel(BannerDurationPill, duration);

            var bpm = hasVariousBpms ? "VARIOUS" : $"{firstBpm} BPM";
            SetBannerStatLabel(BannerBpmPill, bpm);
        }

        /// <summary>
        ///     Difficulties with ~1 second length variation shouldn't use the "Various" display
        /// </summary>
        internal static bool HasVariousSongLengths(IEnumerable<Map> maps)
        {
            var min = int.MaxValue;
            var max = int.MinValue;
            var any = false;

            foreach (var map in maps)
            {
                any = true;
                if (map.SongLength < min)
                    min = map.SongLength;
                if (map.SongLength > max)
                    max = map.SongLength;
            }

            return any && max - min > SongLengthToleranceMilliseconds;
        }

        private void SetBannerStatLabel(RoundedButton pill, string text)
        {
            pill.SetLabel(RowFont, text, Config.BannerStatFontSize, DifficultyStatColor);
            pill.Width = pill.Icon.Width + 8 + pill.Label.Width + Config.BannerStatPillPadding;
        }

        private void UpdateBannerContent()
        {
            TimeSinceBannerBound = 0;
            BannerRequested = false;

            BannerEnabled = ShowsBanner;
            if (!BannerEnabled)
            {
                BannerSource = null;
                return;
            }

            var image = List.GetCachedBanner(Item.Mapset);
            BannerSource = image ?? UserInterface.DefaultBanner;
            BannerRequested = image != null;
        }

        internal void SetBanner(string directory, int width, int height, bool preferMapsetBanner, Texture2D image)
        {
            if (IsDisposed || !ShowsBanner || Item.Mapset.Directory != directory ||
                width != List.MapsetImageWidth || height != List.MapsetImageHeight ||
                preferMapsetBanner != List.PrefersMapsetBanner || image == null || image.IsDisposed)
                return;

            BannerSource = image;
            BannerRequested = true;
        }

        internal bool UsesBanner(Texture2D banner) => ReferenceEquals(BannerSource, banner);

        private void OnMapsetSizeChanged(object sender, ScalableVector2 size)
        {
            Surface.Size = size;
            UpdatePartialBannerLayout(Width);
        }

        public override void Destroy()
        {
            SizeChanged -= OnMapsetSizeChanged;

            ClearPartialBannerBinding();
            
            Surface.Dispose();

            base.Destroy();
        }
    }
}
