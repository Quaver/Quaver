using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    /// <summary>
    ///     Shared playlist appearance for a list row and the fixed header above its maps.
    /// </summary>
    internal sealed class PlaylistCard : Container
    {
        private const int CoverWidth = 80;

        private SkinV2SelectionPlaylistConfig Config { get; }
        private SkinV2Fill BackgroundFill { get; }
        private Color SelectedColor { get; }
        private Color PillTextColor { get; }
        private Action<Playlist> Open { get; }
        private Action<Playlist> ShowMenu { get; }
        private RoundedTextureCache CoverCache { get; }
        private Playlist Playlist { get; set; } = null!;
        private RoundedButton Background { get; }
        private SkinV2FillSprite CustomBackground { get; } = null!;
        private RoundedButton MapCountPill { get; }
        private RoundedButton DifficultyPill { get; }
        private Sprite DifficultyIcon { get; }
        private RoundedButton ModesPill { get; }
        private RoundedButton StatusPill { get; }
        private MarqueeSpriteText Title { get; }
        private Sprite OnlineIcon { get; }
        private MarqueeSpriteText Description { get; }
        private SpriteTextPlus Creator { get; }
        private SpriteTextPlus MinimumDifficulty { get; }
        private SpriteTextPlus DifficultySeparator { get; }
        private SpriteTextPlus MaximumDifficulty { get; }
        private Sprite Cover { get; }
        private Texture2D CoverSource { get; set; } = null!;
        private bool HasCustomCover { get; set; }

        internal Drawable TitleEditorSurface => Title;
        internal Drawable BackgroundEditorSurface => Background;
        internal Drawable DescriptionEditorSurface => Description;
        internal Drawable CreatorEditorSurface => Creator;
        internal Drawable MapCountEditorSurface => MapCountPill;
        internal Drawable DifficultyEditorSurface => DifficultyPill;
        internal Drawable ModeEditorSurface => ModesPill;
        internal Drawable StatusEditorSurface => StatusPill;

        internal PlaylistCard(SkinStoreV2Lease skin, SkinV2SelectionPlaylistConfig config, RoundedTextureCache coverCache, Action<Playlist> open, Action<Playlist> showMenu)
        {
            Config = config;
            BackgroundFill = SkinV2FillRenderer.Resolve(skin, config.Background);
            SelectedColor = SkinV2Color.Parse(config.SelectedBackgroundColor);
            PillTextColor = SkinV2Color.Parse(config.PillTextColor);
            
            CoverCache = coverCache;
            Open = open;
            ShowMenu = showMenu;
            Size = new ScalableVector2(1, PlaylistList.RowHeight);

            Background = new RoundedButton((sender, args) => Open(Playlist))
            {
                Parent = this,
                Size = Size,
                CornerRadius = 8,
                Tint = BackgroundFill.Color,
                PerformHoverFade = true,
                UsePreviousSpriteBatchOptions = true
            };
            Background.RightClicked += (sender, args) => ShowMenu(Playlist);

            if (BackgroundFill.Image != null)
                CustomBackground = new SkinV2FillSprite
                {
                    Parent = this,
                    Image = BackgroundFill.Image,
                    UsePreviousSpriteBatchOptions = true
                };
            if (CustomBackground != null)
                BackgroundFill.Resize(CustomBackground, Size);

            OnlineIcon = new Sprite
            {
                Parent = this,
                Position = new ScalableVector2(12, 16),
                Size = new ScalableVector2(16, 16),
                Image = FontAwesome.Get(FontAwesomeIcon.fa_earth_globe),
                Tint = SkinV2Color.Parse(config.TitleColor),
                Visible = false,
                UsePreviousSpriteBatchOptions = true
            };

            Title = CreateMarqueeText(22, config.TitleColor, 12, 0);
            Description = CreateMarqueeText(16, config.DescriptionColor, 12, 0);
            Creator = CreateText(18, config.CreatorColor, 12, 0);

            var mapCountFill = SkinV2FillRenderer.Resolve(skin, config.MapCountPill);
            MapCountPill = CreatePill(mapCountFill.Color);
            SkinV2FillRenderer.Bind(MapCountPill, mapCountFill);
            MapCountPill.WidthMode = ButtonSizeMode.Auto;
            MapCountPill.AutoSizePadding = new Vector2(24, 0);
            MapCountPill.SetIcon(CapsuleIcons.Get(CapsuleIcon.Music), CapsuleIcons.GetDisplaySize(CapsuleIcon.Music, CapsuleIcons.IconHeight));
            MapCountPill.Icon.Tint = PillTextColor;

            var difficultyFill = SkinV2FillRenderer.Resolve(skin, config.DifficultyPill);
            DifficultyPill = CreatePill(difficultyFill.Color);
            SkinV2FillRenderer.Bind(DifficultyPill, difficultyFill);
            var difficultyIconSize = CapsuleIcons.GetDisplaySize(CapsuleIcon.BarChart, CapsuleIcons.IconHeight);
            DifficultyIcon = new Sprite
            {
                Parent = DifficultyPill,
                Region = CapsuleIcons.Get(CapsuleIcon.BarChart),
                Size = new ScalableVector2(difficultyIconSize.X, difficultyIconSize.Y),
                Tint = PillTextColor,
                UsePreviousSpriteBatchOptions = true
            };
            MinimumDifficulty = CreateDifficultyText("0.00");
            DifficultySeparator = CreateDifficultyText("-");
            MaximumDifficulty = CreateDifficultyText("0.00");

            ModesPill = CreatePill(config.ModePillColor);
            StatusPill = CreatePill(config.RankedStatusPillColor);

            Cover = new Sprite
            {
                Parent = this,
                Size = new ScalableVector2(CoverWidth, CoverWidth),
                Image = UserInterface.SelectionPlaylistPreview,
                UsePreviousSpriteBatchOptions = true
            };
        }

        private SpriteTextPlus CreateText(int size, string color, float x, float y) =>
            new(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), string.Empty, size)
            {
                Parent = this,
                Position = new ScalableVector2(x, y),
                Tint = SkinV2Color.Parse(color),
                IsCached = false,
                UsePreviousSpriteBatchOptions = true
            };

        private MarqueeSpriteText CreateMarqueeText(int size, string color, float x, float y)
        {
            var text = new MarqueeSpriteText(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), string.Empty, size, 1, cacheText: false)
            {
                Parent = this,
                Position = new ScalableVector2(x, y),
                UsePreviousSpriteBatchOptions = true
            };
            text.TextSprite.Tint = SkinV2Color.Parse(color);
            return text;
        }

        private RoundedButton CreatePill(string color) => CreatePill(SkinV2Color.Parse(color));

        private RoundedButton CreatePill(Color color) => new()
        {
            Parent = this,
            Size = new ScalableVector2(100, 30),
            CornerRadius = 15,
            Tint = color,
            IsClickable = false,
            IsInteractionEnabled = false,
            PerformHoverFade = false,
            CacheLabel = false,
            UsePreviousSpriteBatchOptions = true
        };

        private SpriteTextPlus CreateDifficultyText(string text) =>
            new(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), text, 14)
            {
                Parent = DifficultyPill,
                Tint = PillTextColor,
                IsCached = false,
                UsePreviousSpriteBatchOptions = true
            };

        internal void SetPlaylist(Playlist playlist)
        {
            Playlist = playlist;
            OnlineIcon.Visible = playlist.IsOnlineMapPool();
            Title.X = OnlineIcon.Visible ? 34 : 12;
            MapCountPill.SetLabel(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), playlist.Maps.Count.ToString("N0"), 14, PillTextColor);
            var minimum = playlist.Maps.Count == 0 ? 0 : playlist.Maps.Min(map => map.DifficultyFromMods(ModManager.Mods));
            var maximum = playlist.Maps.Count == 0 ? 0 : playlist.Maps.Max(map => map.DifficultyFromMods(ModManager.Mods));
            MinimumDifficulty.Text = minimum.ToString("0.00", CultureInfo.InvariantCulture);
            MaximumDifficulty.Text = maximum.ToString("0.00", CultureInfo.InvariantCulture);
            MinimumDifficulty.Tint = ColorHelper.DifficultyToColor((float)minimum);
            MaximumDifficulty.Tint = ColorHelper.DifficultyToColor((float)maximum);

            var modes = playlist.Maps.Count == 0
                ? "—"
                : string.Join("/", playlist.Maps.Select(map => ModeHelper.ToShortHand(map.Mode)).Distinct());
            ModesPill.SetLabel(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), modes, 12, PillTextColor);

            var status = playlist.PlaylistGame != MapGame.Quaver
                ? "OTHER GAME"
                : playlist.Maps.Count == 0
                    ? "NONE"
                    : playlist.Maps.Any(map => map.RankedStatus != playlist.Maps[0].RankedStatus)
                        ? "VARIOUS"
                        : playlist.Maps[0].RankedStatus switch
                        {
                            RankedStatus.Ranked => "RANKED",
                            RankedStatus.Unranked => "UNRANKED",
                            _ => "UNSUBMITTED"
                        };
            StatusPill.SetLabel(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), status, 11, PillTextColor);
            StatusPill.Tint = SkinV2Color.Parse(status switch
            {
                "RANKED" => Config.RankedStatusPillColor,
                "UNRANKED" => Config.UnrankedStatusPillColor,
                _ => Config.OtherStatusPillColor
            });

            HasCustomCover = BackgroundHelper.GetPlaylistBannerPath(playlist) != null;
            if (HasCustomCover)
            {
                if (BackgroundHelper.PlaylistBanners.TryGetValue(playlist.Id.ToString(), out var banner) &&
                    banner != null && !banner.IsDisposed)
                    SetCover(banner);
                else
                {
                    SetCover(UserInterface.SelectionPlaylistPreview);
                    BackgroundHelper.LoadPlaylistBanner(playlist);
                }
            }
            else
            {
                SetCover(UserInterface.SelectionPlaylistPreview);
                if (playlist.IsOnlineMapPool())
                    _ = LoadOnlineCoverAsync(playlist.OnlineMapPoolId);
            }
            RefreshLayout();
        }

        private async Task LoadOnlineCoverAsync(int onlineId)
        {
            var image = await ImageDownloader.DownloadPlaylistCover(onlineId).ConfigureAwait(false);
            if (image == null)
                return;

            AddScheduledUpdate(() =>
            {
                if (Playlist?.OnlineMapPoolId == onlineId && !HasCustomCover)
                    SetCover(image);
            });
        }

        private void SetCover(Texture2D image)
        {
            CoverSource = image;
            CoverCache.Bind(Cover, image);
        }

        internal void RefreshLayout()
        {
            if (Playlist != null)
            {
                Title.TextSprite.Text = Playlist.Name ?? string.Empty;
                Description.TextSprite.Text = string.IsNullOrWhiteSpace(Playlist.Description)
                    ? "No description" : string.Join(" ", Playlist.Description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                Creator.Text = Playlist.Creator ?? string.Empty;
            }

            Background.Width = Width;
            if (CustomBackground != null)
                BackgroundFill.Resize(CustomBackground, Size);
            
            Title.Height = Title.TextSprite.Height + 10;
            Title.Y = 16 + (16 - Title.TextSprite.CapHeight) / 2f - Title.TextSprite.CapTopOffset - (Title.Height - Title.TextSprite.Height) / 2f;
            
            Description.Height = Description.TextSprite.Height + 10;
            Description.Y = 44 + (14 - Description.TextSprite.CapHeight) / 2f - Description.TextSprite.CapTopOffset - (Description.Height - Description.TextSprite.Height) / 2f;
            
            Creator.Y = 70 + (14 - Creator.CapHeight) / 2f - Creator.CapTopOffset;
            
            Cover.Position = new ScalableVector2(Width - CoverWidth - 10, 10);
            DifficultyIcon.Position = new ScalableVector2(12, (DifficultyPill.Height - DifficultyIcon.Height) / 2f);
            
            MinimumDifficulty.Position = new ScalableVector2(DifficultyIcon.X + DifficultyIcon.Width + 8,
                (DifficultyPill.Height - MinimumDifficulty.Height) / 2f);
            
            DifficultySeparator.Position = new ScalableVector2(MinimumDifficulty.X + MinimumDifficulty.Width + 6,
                (DifficultyPill.Height - DifficultySeparator.Height) / 2f);
            
            MaximumDifficulty.Position = new ScalableVector2(DifficultySeparator.X + DifficultySeparator.Width + 6,
                (DifficultyPill.Height - MaximumDifficulty.Height) / 2f);
            
            ModesPill.X = Cover.X - ModesPill.Width - 10;
            StatusPill.X = ModesPill.X;
            
            DifficultyPill.Width = MaximumDifficulty.X + MaximumDifficulty.Width + 12;
            DifficultyPill.X = ModesPill.X - DifficultyPill.Width - 10;
            DifficultyPill.Y = StatusPill.Y = 54;
            
            MapCountPill.X = ModesPill.X - MapCountPill.Width - 10;
            MapCountPill.Y = ModesPill.Y = 16;
            
            var statsX = Math.Min(MapCountPill.X, DifficultyPill.X);
            var textWidth = Math.Max(40, statsX - Title.X - 12);
            Title.Width = textWidth;
            Title.ResetPosition();
            
            Description.Width = Math.Max(40, statsX - Description.X - 12);
            Description.ResetPosition();
            
            Creator.TruncateWithEllipsis((int)Math.Max(40, statsX - Creator.X - 12));
        }

        internal void SetInputEnabled(bool enabled)
        {
            Background.IsClickable = enabled;
        }

        internal void SetSelected(bool selected)
        {
            if (CustomBackground == null)
            {
                Background.Tint = selected ? SelectedColor : BackgroundFill.Color;
                return;
            }

            Background.Tint = Color.Transparent;
            CustomBackground.Tint = selected ? Color.Lerp(Color.White, SelectedColor, 0.25f)
                : Background.IsHovered ? Color.Lerp(Color.White, BackgroundFill.Color, 0.15f) : Color.White;
        }

        public override void Update(GameTime gameTime)
        {
            if (Playlist != null && HasCustomCover && BackgroundHelper.PlaylistBanners.TryGetValue(Playlist.Id.ToString(), out Texture2D? banner) &&
                banner != null && !banner.IsDisposed && CoverSource != banner)
                SetCover(banner);

            Title.IsActive = Description.IsActive = Background.IsClickable && Background.IsHovered;
            base.Update(gameTime);
        }

        public override void Destroy()
        {
            CoverCache.Unbind(Cover);
            base.Destroy();
        }
    }
}
