using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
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
        private float StatusPillMinimumWidth { get; }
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
        private bool ShowsBanner => ConfigManager.DisplaySongSelectBanners?.Value ?? true;
        private bool ShowsPartialBanner => ShowsBanner && List.UsesPartialBannerRows;
        protected override bool DrawsCustomBackground => Surface.Visible;
        protected override bool UsesInteractionOverlay => true;
        protected override bool ChangesWidthWhenSelected => false;
        protected override int RowHeight => List.MapsetRowHeight;

        internal MapsetRow(MapsetList list, SelectionListEntry item, int index) : base(list, item, index, list.MapsetConfig)
        {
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
            StatusPillMinimumWidth = MeasureStatusPillMinimumWidth();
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
            Title.TextSprite.Font = FontManager.GetWobbleFont(Config.TitleFont);
            Title.TextSprite.FontSize = Config.TitleFontSize;
            Title.TextSprite.Tint = SkinV2Color.Parse(Config.TextColor);

            Artist.TextSprite.Font = Creator.TextSprite.Font = FontManager.GetWobbleFont(Config.Font);
            Artist.TextSprite.FontSize = Config.ArtistFontSize;
            Artist.TextSprite.Tint = SkinV2Color.Parse(Config.SecondaryTextColor);

            Creator.TextSprite.FontSize = Config.CreatorFontSize;
            Creator.TextSprite.Tint = SkinV2Color.Parse(Config.CreatorTextColor);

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
            if (List.UsesSingleDifficultyRows && Item.Mapset.Maps.Count > 0)
            {
                SingleDifficultyContent.SetMap(Item.Mapset.Maps[0], GetSingleDifficultyContentWidth(Width));
            }

            UpdateBannerStatsContent();
            UpdateTimingPillVisibility();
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

            SingleDifficultyContent.SetMap(Item.Mapset.Maps[0], GetSingleDifficultyContentWidth(rowWidth));
        }

        private void UpdateLayoutParents()
        {
            SingleDifficultyHeaderLayout.Visible = List.UsesSingleDifficultyRows;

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

            var selected = List.IsSelected(Item);
            Surface.Set(ShowsBanner && List.UsesFullBackgroundRows ? BannerSource : null, IsHovered, selected);
            UpdatePartialBanner();

            UpdateTimingPillVisibility();
        }

        internal override void RefreshDynamicContent()
        {
            UpdateBannerStatsContent();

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

            ModePill.Height = StatusPill.Height = Config.PillHeight;
            ModePill.AutoSizePadding = StatusPill.AutoSizePadding = new Vector2(Config.PillHorizontalPadding, 0);
            ModePill.CornerRadius = StatusPill.CornerRadius = Config.PillHeight / 2f;
            ModePill.SetLabel(FontManager.GetWobbleFont(Config.Font), GetModeText(), Config.PillFontSize, SkinV2Color.Parse(Config.PillTextColor));
            ModePill.Width = Math.Max(Config.PillMinimumWidth, ModePill.Label.Width + Config.PillHorizontalPadding);
            ModePill.Tint = GetModePillColor();
            
            StatusPill.SetLabel(FontManager.GetWobbleFont(Config.Font), GetStatusText(), Config.PillFontSize, SkinV2Color.Parse(Config.PillTextColor));
            StatusPill.Width = Math.Max(StatusPillMinimumWidth, StatusPill.Label.Width + Config.PillHorizontalPadding);
            StatusPill.Tint = GetStatusPillColor();
        }

        private float MeasureStatusPillMinimumWidth()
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
            BannerDurationPill.Height = BannerBpmPill.Height = statPillHeight;
            BannerDurationPill.CornerRadius = BannerBpmPill.CornerRadius = statPillHeight / 2f;

            BottomPillLayout.ColumnGap = Config.PillGap;
            BottomPillLayout.Size = new ScalableVector2(
                BannerDurationPill.Width + Config.PillGap + BannerBpmPill.Width,
                Math.Max(BannerDurationPill.Height, BannerBpmPill.Height));

            BottomPillLayout.SetItemOptions(BannerDurationPill, new FlexItemOptions { Basis = BannerDurationPill.Width, Shrink = 0 });
            BottomPillLayout.SetItemOptions(BannerBpmPill, new FlexItemOptions { Basis = BannerBpmPill.Width, Shrink = 0 });
            BottomPillLayout.RefreshLayout();

            var includesBottomPills = !List.UsesSingleDifficultyRows && !ShowsPartialBanner;
            var blockHeight = TopPillLayout.Height + (includesBottomPills ? Config.PillGap + BottomPillLayout.Height : 0);
            PillLayout.RowGap = Config.PillGap;
            PillLayout.Size = new ScalableVector2(
                includesBottomPills ? Math.Max(TopPillLayout.Width, BottomPillLayout.Width) : TopPillLayout.Width, 
                blockHeight);
            PillLayout.SetItemOptions(TopPillLayout, new FlexItemOptions { Basis = TopPillLayout.Height, Shrink = 0 });

            if (includesBottomPills)
                PillLayout.SetItemOptions(BottomPillLayout, new FlexItemOptions { Basis = BottomPillLayout.Height, Shrink = 0 });
            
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

        private void UpdateTimingPillVisibility()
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

            if (BottomPillLayout.Visible != visible)
                BottomPillLayout.Visible = visible;

            if (PartialBannerStatsHost.Visible != partialBannerHostVisible)
                PartialBannerStatsHost.Visible = partialBannerHostVisible;

            if (layoutChanged && partialBannerHostVisible)
                UpdatePartialBannerLayout(Width);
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

        private string GetModeText() => string.Join("/", Item.Mapset.Maps.Select(map => ModeHelper.ToShortHand(map.Mode)).Distinct());

        private Color GetModePillColor()
        {
            var modes = Item.Mapset.Maps.Select(map => map.Mode).Distinct().ToList();
            if (modes.Count == 1)
                return GameModeHelper.GetColor(modes[0]);

            if (modes.Count == 2 && modes.Contains(GameMode.Keys4) && modes.Contains(GameMode.Keys7))
                return SkinV2Color.Parse("#5969E2FF");

            return SkinV2Color.Parse("#808080FF");
        }

        private string GetStatusText()
        {
            var games = Item.Mapset.Maps.Select(map => map.Game).Distinct().ToList();
            if (games.Count > 1)
                return "VARIOUS";

            if (games[0] == MapGame.Osu)
                return "OSU!";

            if (games[0] == MapGame.Etterna)
                return "ETTERNA";

            return Item.Mapset.Maps.Max(map => map.RankedStatus) switch
            {
                RankedStatus.Ranked => "RANKED",
                RankedStatus.Unranked => "UNRANKED",
                RankedStatus.DanCourse => "DAN COURSE",
                _ => "UNSUBMITTED"
            };
        }

        private Color GetStatusPillColor()
        {
            var games = Item.Mapset.Maps.Select(map => map.Game).Distinct().ToList();
            if (games.Count > 1)
                return SkinV2Color.Parse("#0FBAE5FF");

            if (games[0] == MapGame.Osu)
                return SkinV2Color.Parse("#EE5FACFF");

            if (games[0] == MapGame.Etterna)
                return SkinV2Color.Parse("#60407FFF");

            return Item.Mapset.Maps.Max(map => map.RankedStatus) switch
            {
                RankedStatus.Ranked => SkinV2Color.Parse("#27B06EFF"),
                RankedStatus.Unranked => SkinV2Color.Parse("#F9645DFF"),
                _ => SkinV2Color.Parse("#808080FF")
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
                Tint = SkinV2Color.Parse(Config.BannerStatPillColor),
                IsClickable = false,
                IsInteractionEnabled = false,
                PerformHoverFade = false,
                UsePreviousSpriteBatchOptions = true
            };
            pill.SetIcon(icon, new Vector2(Config.BannerStatIconSize));
            pill.Icon.Tint = SkinV2Color.Parse(Config.DifficultyStatColor);

            return pill;
        }

        private void UpdateBannerStatsContent()
        {
            if (Item.Mapset?.Maps?.Count == 0)
                return;

            var maps = Item.Mapset.Maps;
            var hasVariousDurations = HasVariousSongLengths(maps);
            var hasVariousBpms = maps.Select(DifficultyRow.GetBpmStatText).Distinct().Count() > 1;

            var duration = hasVariousDurations ? "VARIOUS" : DifficultyRow.GetDurationStatText(maps[0]);
            SetBannerStatLabel(BannerDurationPill, duration);

            var bpm = hasVariousBpms ? "VARIOUS" : $"{DifficultyRow.GetBpmStatText(maps[0])} BPM";
            SetBannerStatLabel(BannerBpmPill, bpm);
        }

        /// <summary>
        ///     Difficulties with ~1 second length variation shouldn't use the "Various" display
        /// </summary>
        internal static bool HasVariousSongLengths(IEnumerable<Map> maps) =>
            maps.Max(map => map.SongLength) - maps.Min(map => map.SongLength) > SongLengthToleranceMilliseconds;

        private void SetBannerStatLabel(RoundedButton pill, string text)
        {
            pill.SetLabel(FontManager.GetWobbleFont(Config.Font), text, Config.BannerStatFontSize, SkinV2Color.Parse(Config.DifficultyStatColor));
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
