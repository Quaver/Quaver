using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Assets;
using Quaver.Shared.Audio;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Audio.Tracks;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.UI
{
    internal sealed class FooterMusicPlayer : Container
    {
        private const double SeekThresholdMilliseconds = 200;
        private const double ProgressAnimationMilliseconds = 250;
        private const double TrackReadyTimeoutMilliseconds = 300;

        private SkinV2FooterMusicPlayerConfig Config { get; }

        private MusicPlaybackController Playback { get; }

        private bool Expanded { get; set; }

        private bool ShowsBanner => Expanded && Config.ShowBanner;

        private float ControlsLeftInset => Config.ControlsLeftInset;

        private Sprite Background { get; }

        private RoundedBanner Banner { get; set; }

        private Sprite BannerBrightness { get; set; }

        private MarqueeSpriteText Title { get; set; }

        private MarqueeSpriteText Artist { get; set; }

        private FlexContainer Controls { get; }

        private Container HiddenControls { get; }

        private RoundedButton PlayButton { get; }

        private RoundedButton VolumeButton { get; }

        public Drawable VolumeDialogAnchor => VolumeButton;

        private RoundedButton QueueButton { get; }

        public Drawable QueueDialogAnchor => this;

        private RoundedButton ProgressButton { get; }

        private RoundedButton ProgressFill { get; }

        private Container TimeSlot { get; }

        private SpriteTextPlus TimeText { get; }

        private Texture2D PlayIcon { get; }

        private Texture2D PauseIcon { get; }

        private float LastProgressWidth { get; set; } = -1;

        private IAudioTrack LastTrack { get; set; }
        private double DisplayedProgress { get; set; }
        private double ProgressAnimationStart { get; set; }
        private double ProgressAnimationElapsed { get; set; }
        private double TrackReadyElapsed { get; set; }
        private double LastSeekTime { get; set; } = double.NaN;
        private double? DraggedProgress { get; set; }
        private bool ProgressAnimationPending { get; set; }
        private bool ProgressAnimationActive { get; set; }
        private bool WasProgressHeld { get; set; }
        private bool SeekBlockedForDrag { get; set; }
        private Texture2D? OwnedBannerTexture { get; set; }
        private string? LoadedBannerDirectory { get; set; }
        private int LoadedBannerWidth { get; set; }
        private int LoadedBannerHeight { get; set; }
        private long BannerRequestVersion { get; set; }

        public FooterMusicPlayer(SkinStoreV2Lease skin, SkinV2FooterMusicPlayerConfig config,
            MusicPlaybackController playback, bool expanded, Action<Drawable> showQueue,
            Action<Drawable> showVolume)
        {
            Config = config;
            Playback = playback;
            Expanded = expanded;
            Size = new ScalableVector2(GetPreferredWidth(), ShowsBanner ? GetPreferredHeight() : GetCollapsedHeight());
            Position = new ScalableVector2(Config.PositionOffsetX, Config.PositionOffsetY);

            Background = new Sprite
            {
                Parent = this,
                Size = Size,
                Image = RoundedRectTextureCache.Get(Width, Height, Config.CornerRadius),
                Tint = SkinV2Color.Parse(Config.BackgroundColor)
            };

            if (ShowsBanner)
                EnsureBanner();

            Controls = new FlexContainer
            {
                Parent = this,
                Position = new ScalableVector2(Config.Padding + ControlsLeftInset, GetControlsY()),
                Size = new ScalableVector2(Width - Config.Padding * 2 - ControlsLeftInset, Config.ControlsHeight),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.ControlGap
            };
            HiddenControls = new Container { Parent = this, Visible = false };

            var previous = CreateIconButton(skin.LoadTexture(Config.Icons.Previous, UserInterface.JukeboxBackwardButtonV2), new Vector2(Config.PreviousNextIconWidth, Config.PreviousNextIconHeight), Playback.Previous);

            PlayIcon = skin.LoadTexture(Config.Icons.Play, UserInterface.JukeboxPlayButtonV2);
            PauseIcon = skin.LoadTexture(Config.Icons.Pause, UserInterface.JukeboxPauseButtonV2);
            PlayButton = CreateIconButton(PlayIcon, new Vector2(Config.PlayPauseIconWidth, Config.PlayPauseIconHeight), Playback.TogglePlayback);
            PlayButton.CornerRadius = Config.ButtonSize / 2f;

            var next = CreateIconButton(skin.LoadTexture(Config.Icons.Next, UserInterface.JukeboxForwardButton), new Vector2(Config.PreviousNextIconWidth, Config.PreviousNextIconHeight), Playback.Next);

            ProgressButton = new RoundedButton
            {
                Parent = Controls,
                Size = new ScalableVector2(Config.ProgressWidth, Config.ProgressHeight),
                CornerRadius = Config.ProgressCornerRadius,
                Tint = SkinV2Color.Parse(Config.ProgressTrackColor),
                PerformHoverFade = false
            };
            Controls.SetItemOptions(ProgressButton, new FlexItemOptions { Basis = Config.ProgressWidth, Grow = 1, Shrink = 1 });

            ProgressFill = new RoundedButton
            {
                Parent = ProgressButton,
                Alignment = Alignment.MidLeft,
                Size = new ScalableVector2(0, Config.ProgressHeight),
                CornerRadius = Config.ProgressCornerRadius,
                Tint = SkinV2Color.Parse(Config.ProgressFillColor),
                UsePreviousSpriteBatchOptions = true,
                PerformHoverFade = false,
                IsInteractionEnabled = false,
                Visible = false
            };

            TimeSlot = new Container
            {
                Parent = Controls,
                Size = new ScalableVector2(Config.TimeWidth, Config.ControlsHeight)
            };
            Controls.SetItemOptions(TimeSlot, new FlexItemOptions { Basis = Config.TimeWidth, Shrink = 0 });

            TimeText = new SpriteTextPlus(FontManager.GetWobbleFont(Config.TimeFont),
                "00:00 / 00:00", Config.TimeFontSize, false)
            {
                Parent = TimeSlot,
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(Config.SecondaryForegroundColor)
            };

            QueueButton = CreateIconButton(skin.LoadTexture(Config.Icons.Queue, UserInterface.JukeboxHamburgerIconV2),
                new Vector2(Config.ListIconWidth, Config.ListIconHeight), () => showQueue(this));
            VolumeButton = CreateIconButton(GlobalIcons.Get(GlobalIcon.Volume), new Vector2(Config.VolumeIconWidth, Config.VolumeIconHeight), () => showVolume(VolumeButton));

            SetFixedControl(previous);
            SetFixedControl(PlayButton);
            SetFixedControl(next);
            SetFixedControl(QueueButton, 1);
            SetFixedControl(VolumeButton, 2);
            if (!Expanded)
                QueueButton.Parent = HiddenControls;
            Controls.RefreshLayout();

            if (ShowsBanner)
                UpdateBanner(MapManager.Selected?.Value);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            UpdateMarqueeAlignment(Title);
            UpdateMarqueeAlignment(Artist);
            UpdateProgressDrag();
            UpdatePlaybackState(gameTime);
        }

        public override void Destroy()
        {
            BannerRequestVersion++;

            if (Banner != null)
                MapManager.Selected.ValueChanged -= OnSelectedMapChanged;

            DisposeBanner(OwnedBannerTexture);
            OwnedBannerTexture = null;
            LoadedBannerDirectory = null;
            LoadedBannerWidth = 0;
            LoadedBannerHeight = 0;

            base.Destroy();
        }

        public void SetExpanded(bool expanded)
        {
            if (Expanded == expanded)
                return;

            var showedBanner = ShowsBanner;
            Expanded = expanded;
            if (Expanded)
            {
                QueueButton.Parent = Controls;
                SetFixedControl(QueueButton, 1);
            }
            else
            {
                QueueButton.ResetInteractionState();
                QueueButton.Parent = HiddenControls;
            }
            Controls.RefreshLayout();

            if (showedBanner == ShowsBanner)
                return;

            if (ShowsBanner)
                EnsureBanner();

            if (Banner != null)
            {
                Banner.Visible = BannerBrightness.Visible = Title.Visible = Artist.Visible = ShowsBanner;
                Title.IsActive = Artist.IsActive = ShowsBanner;
            }

            Height = ShowsBanner ? GetPreferredHeight() : GetCollapsedHeight();
            Background.Size = Size;
            Background.Image = RoundedRectTextureCache.Get(Width, Height, Config.CornerRadius);
            Controls.Y = GetControlsY();
            if (ShowsBanner)
                UpdateBanner(MapManager.Selected?.Value);
        }

        public void ResetInteractionState()
        {
            foreach (var control in Controls.Children)
                if (control is RoundedButton button)
                    button.ResetInteractionState();
        }

        public void ApplyWidth(float width)
        {
            width = Math.Max(Config.MinimumWidth, width);
            if (Math.Abs(Width - width) < 0.001f)
                return;

            Width = width;
            Background.Width = width;
            Background.Image = RoundedRectTextureCache.Get(width, Height, Config.CornerRadius);

            if (Banner != null)
            {
                Banner.Resize(Math.Min(Config.BannerWidth, Math.Max(1, width - Config.Padding * 2)), Config.BannerHeight);
                Banner.X = (width - Banner.Width) / 2f;
                BannerBrightness.Position = Banner.Position;
                BannerBrightness.Size = Banner.Size;
                BannerBrightness.Image = RoundedRectTextureCache.Get(Banner.Width, Banner.Height, Config.BannerCornerRadius);
                RefreshBannerMetadataLayout();

                if (ShowsBanner && (GetTargetBannerWidth() != LoadedBannerWidth || GetTargetBannerHeight() != LoadedBannerHeight))
                    UpdateBanner(MapManager.Selected?.Value);
            }

            Controls.Width = Math.Max(1, width - Config.Padding * 2 - ControlsLeftInset);
            Controls.RefreshLayout();
            LastProgressWidth = -1;
        }

        private float GetPreferredWidth() => Config.BannerWidth + Config.Padding * 2;

        private float GetPreferredHeight() => Config.Padding * 2 + Config.BannerHeight + Config.SectionGap + Config.ControlsHeight;

        private float GetCollapsedHeight() => Config.Padding * 2 + Config.ControlsHeight;

        private RoundedButton CreateIconButton(Texture2D icon, Vector2 iconSize, Action action, Color? background = null, Color? foreground = null)
        {
            var button = new RoundedButton((sender, args) => action())
            {
                Parent = Controls,
                Size = new ScalableVector2(iconSize.X, Config.ButtonSize),
                CornerRadius = Config.CornerRadius,
                Tint = background ?? Color.Transparent
            };
            button.SetIcon(icon, iconSize);
            button.Icon.Tint = foreground ?? SkinV2Color.Parse(Config.ForegroundColor);

            return button;
        }

        private RoundedButton CreateIconButton(TextureRegion icon, Vector2 iconSize, Action action)
        {
            var button = new RoundedButton((sender, args) => action())
            {
                Parent = Controls,
                Size = new ScalableVector2(iconSize.X, Config.ButtonSize),
                CornerRadius = Config.CornerRadius,
                Tint = Color.Transparent
            };
            button.SetIcon(icon, iconSize);
            button.Icon.Tint = SkinV2Color.Parse(Config.ForegroundColor);

            return button;
        }

        private void SetFixedControl(Drawable control, int order = 0) => Controls.SetItemOptions(control, new FlexItemOptions { Basis = control.Width, Grow = 0, Shrink = 0, Order = order });

        private float GetControlsY() => ShowsBanner
            ? Config.Padding + Config.BannerHeight + Config.SectionGap : Config.Padding;

        private void UpdateProgressDrag()
        {
            var held = ProgressButton.IsHeld && (WasProgressHeld || ProgressButton.MouseButtonClicked == MouseButton.Left);
            if (held && !WasProgressHeld)
            {
                LastSeekTime = double.NaN;
                SeekBlockedForDrag = false;
                ProgressAnimationPending = false;
                ProgressAnimationActive = false;
            }

            if (held)
                SeekFromMouse();
            else if (WasProgressHeld && MouseManager.CurrentState.LeftButton == ButtonState.Released)
                SeekFromMouse(true);

            if (!held)
                DraggedProgress = null;

            WasProgressHeld = held;
        }

        private void UpdatePlaybackState(GameTime gameTime)
        {
            var track = AudioEngine.Track;
            var validTrack = track != null && !track.IsDisposed;
            var position = validTrack ? Math.Max(0, track.Position) : 0;
            var length = validTrack ? Math.Max(0, track.Length) : 0;
            var progress = length > 0 ? Math.Min(1, position / length) : 0;

            if (!ReferenceEquals(track, LastTrack))
            {
                LastTrack = track;
                LastSeekTime = double.NaN;
                ProgressAnimationPending = validTrack && LastProgressWidth >= 0 && !DraggedProgress.HasValue;
                ProgressAnimationActive = false;
                ProgressAnimationStart = DisplayedProgress;
                ProgressAnimationElapsed = 0;
                TrackReadyElapsed = 0;
            }

            if (DraggedProgress.HasValue)
            {
                ProgressAnimationPending = false;
                ProgressAnimationActive = false;
                DisplayedProgress = DraggedProgress.Value;
                position = DisplayedProgress * length;
            }
            else if (ProgressAnimationPending)
            {
                TrackReadyElapsed += gameTime.ElapsedGameTime.TotalMilliseconds;
                if (validTrack && (track.IsPlaying || position > 0 || TrackReadyElapsed >= TrackReadyTimeoutMilliseconds))
                {
                    ProgressAnimationPending = false;
                    ProgressAnimationActive = true;
                    ProgressAnimationElapsed = 0;
                }
            }

            if (ProgressAnimationActive)
            {
                ProgressAnimationElapsed += gameTime.ElapsedGameTime.TotalMilliseconds;
                var amount = Math.Min(1, ProgressAnimationElapsed / ProgressAnimationMilliseconds);
                var eased = 1 - Math.Pow(1 - amount, 3);
                DisplayedProgress = ProgressAnimationStart + (progress - ProgressAnimationStart) * eased;
                if (amount >= 1)
                    ProgressAnimationActive = false;
            }
            else if (!ProgressAnimationPending && !DraggedProgress.HasValue && (validTrack || MapManager.Selected?.Value == null || LastProgressWidth < 0))
                DisplayedProgress = progress;

            var progressWidth = (float) (ProgressButton.Width * DisplayedProgress);

            if (Math.Abs(progressWidth - LastProgressWidth) >= 0.5f)
            {
                LastProgressWidth = progressWidth;
                ProgressFill.Visible = progressWidth > 0;
                ProgressFill.Width = progressWidth;
            }

            var time = $"{FormatTime(position)} / {FormatTime(length)}";
            if (TimeText.Text != time)
                TimeText.Text = time;

            var icon = validTrack && track.IsPlaying ? PauseIcon : PlayIcon;
            if (PlayButton.Icon.Image != icon)
                PlayButton.Icon.Image = icon;
        }

        private void SeekFromMouse(bool finalSeek = false)
        {
            var track = AudioEngine.Track;
            if (SeekBlockedForDrag || track == null || track.IsDisposed || track.Length <= 0 || ProgressButton.AbsoluteSize.X <= 0)
                return;

            var progress = MathHelper.Clamp((MouseManager.CurrentState.X - ProgressButton.AbsolutePosition.X) / ProgressButton.AbsoluteSize.X, 0, 1);
            var seekTime = progress * track.Length;
            var minimumChange = finalSeek ? 1 : SeekThresholdMilliseconds;
            if (!double.IsNaN(LastSeekTime) && Math.Abs(seekTime - LastSeekTime) < minimumChange)
            {
                DraggedProgress = progress;
                return;
            }

            if (Playback.Seek(progress))
            {
                LastSeekTime = seekTime;
                DraggedProgress = progress;
            }
            else
            {
                SeekBlockedForDrag = true;
                DraggedProgress = null;
            }
        }

        private void OnSelectedMapChanged(object sender, BindableValueChangedEventArgs<Map> args) => UpdateBanner(args.Value);

        private void EnsureBanner()
        {
            if (Banner != null)
                return;

            var width = Math.Min(Config.BannerWidth, Math.Max(1, Width - Config.Padding * 2));
            Banner = new RoundedBanner(width, Config.BannerHeight, Config.BannerCornerRadius, UserInterface.DefaultBanner)
            {
                Parent = this,
                Position = new ScalableVector2((Width - width) / 2f, Config.Padding)
            };
            BannerBrightness = new Sprite
            {
                Parent = this,
                Position = Banner.Position,
                Size = Banner.Size,
                Image = RoundedRectTextureCache.Get(Banner.Width, Banner.Height, Config.BannerCornerRadius),
                Tint = Color.White * Config.BannerBrightness
            };
            Title = CreateBannerText(Config.TitleFont, Config.TitleFontSize, Config.TitleColor);
            Artist = CreateBannerText(Config.ArtistFont, Config.ArtistFontSize, Config.ArtistColor);
            RefreshBannerMetadataLayout();
            MapManager.Selected.ValueChanged += OnSelectedMapChanged;
        }

        private void UpdateBanner(Map? map)
        {
            if (!ShowsBanner || Banner == null)
                return;

            SetBannerMetadata(map?.Title ?? string.Empty, map?.Artist ?? string.Empty);

            var mapset = map?.Mapset;
            if (mapset == null)
            {
                BannerRequestVersion++;
                ResetBannerToDefault();
                return;
            }

            var width = GetTargetBannerWidth();
            var height = GetTargetBannerHeight();
            var directory = mapset.Directory;

            if (directory == LoadedBannerDirectory && width == LoadedBannerWidth && height == LoadedBannerHeight &&
                Banner.Content.Image != null && !Banner.Content.Image.IsDisposed)
                return;

            var requestVersion = ++BannerRequestVersion;
            BackgroundHelper.LoadMapsetBanner(mapset, width, height,
                (banner, loadedMapset) => OnBannerLoaded(banner, loadedMapset, directory, width, height, requestVersion));
        }

        private void OnBannerLoaded(Texture2D banner, Mapset mapset, string directory, int width, int height, long requestVersion)
        {
            if (IsDisposed || requestVersion != BannerRequestVersion)
            {
                DisposeBanner(banner);
                return;
            }

            AddScheduledUpdate(() =>
            {
                if (IsDisposed || !ShowsBanner || Banner == null || requestVersion != BannerRequestVersion ||
                    banner == null || banner.IsDisposed || mapset == null ||
                    MapManager.Selected?.Value?.Mapset?.Directory != directory)
                {
                    DisposeBanner(banner);
                    return;
                }

                var previous = OwnedBannerTexture;
                OwnedBannerTexture = banner == UserInterface.DefaultBanner ? null : banner;
                LoadedBannerDirectory = directory;
                LoadedBannerWidth = width;
                LoadedBannerHeight = height;
                Banner.SetImage(banner);

                if (previous != banner)
                    DisposeBanner(previous);
            });
        }

        private void ResetBannerToDefault()
        {
            var previous = OwnedBannerTexture;
            OwnedBannerTexture = null;
            LoadedBannerDirectory = null;
            LoadedBannerWidth = 0;
            LoadedBannerHeight = 0;
            Banner.SetImage(UserInterface.DefaultBanner);
            DisposeBanner(previous);
        }

        private int GetTargetBannerWidth() => Math.Max(1, (int) Math.Round(Banner.Width));

        private int GetTargetBannerHeight() => Math.Max(1, (int) Math.Round(Banner.Height));

        private static void DisposeBanner(Texture2D? banner)
        {
            if (banner == null || banner == UserInterface.DefaultBanner || banner.IsDisposed)
                return;

            GameBase.Game.ScheduleRenderTargetDraw(() =>
            {
                if (!banner.IsDisposed)
                    banner.Dispose();
            });
        }

        private MarqueeSpriteText CreateBannerText(string font, int fontSize, string color)
        {
            var text = new MarqueeSpriteText(FontManager.GetWobbleFont(font), string.Empty, fontSize, Config.BannerWidth - Config.BannerTextHorizontalPadding * 2)
            {
                Parent = this,
                IsActive = true
            };
            text.TextSprite.Tint = SkinV2Color.Parse(color);
            return text;
        }

        private void SetBannerMetadata(string title, string artist)
        {
            Title.TextSprite.Text = title;
            Artist.TextSprite.Text = artist;

            Title.ResetPosition();
            Artist.ResetPosition();
            UpdateMarqueeAlignment(Title);
            UpdateMarqueeAlignment(Artist);
        }

        private void RefreshBannerMetadataLayout()
        {
            var textWidth = Math.Max(1, Banner.Width - Config.BannerTextHorizontalPadding * 2);
            Title.Width = textWidth;
            Title.Height = Title.TextSprite.Height;
            Artist.Width = textWidth;
            Artist.Height = Artist.TextSprite.Height;

            var contentHeight = Title.Height + Config.BannerTextGap + Artist.Height;
            var contentY = (Banner.Height - contentHeight) / 2f;

            Title.Position = new ScalableVector2(Banner.X + Config.BannerTextHorizontalPadding, Banner.Y + contentY);
            Title.ResetPosition();
            UpdateMarqueeAlignment(Title);

            Artist.Position = new ScalableVector2(Banner.X + Config.BannerTextHorizontalPadding, Banner.Y + contentY + Title.Height + Config.BannerTextGap);
            Artist.ResetPosition();
            UpdateMarqueeAlignment(Artist);
        }

        private static void UpdateMarqueeAlignment(MarqueeSpriteText marquee)
        {
            if (marquee == null)
                return;

            var alignment = marquee.TextSprite.Width <= marquee.Width ? Alignment.MidCenter : Alignment.MidLeft;
            if (marquee.TextSprite.Alignment != alignment)
                marquee.TextSprite.Alignment = alignment;
        }

        private static string FormatTime(double milliseconds)
        {
            var totalSeconds = Math.Max(0, (int) (milliseconds / 1000));
            var minutes = totalSeconds / 60;
            var seconds = totalSeconds % 60;
            return $"{minutes:00}:{seconds:00}";
        }

        private sealed class RoundedBanner : SpriteMaskContainer
        {
            private float CornerRadius { get; }

            public Sprite Content { get; }

            public RoundedBanner(float width, float height, float cornerRadius, Texture2D image)
            {
                CornerRadius = cornerRadius;
                Size = new ScalableVector2(width, height);
                Image = RoundedRectTextureCache.Get(width, height, cornerRadius);

                Content = new Sprite
                {
                    Alignment = Alignment.MidCenter,
                    Size = Size,
                    Image = image
                };
                AddContainedSprite(Content);
                UpdateContentSize();
            }

            public void SetImage(Texture2D image)
            {
                Content.Image = image;
                UpdateContentSize();
            }

            public void Resize(float width, float height)
            {
                Size = new ScalableVector2(width, height);
                Image = RoundedRectTextureCache.Get(width, height, CornerRadius);
                UpdateContentSize();
            }

            private void UpdateContentSize()
            {
                var image = Content.Image;
                if (image == null || image.IsDisposed || image.Width <= 0 || image.Height <= 0 || Width <= 0 || Height <= 0)
                {
                    Content.Size = Size;
                    return;
                }

                var targetRatio = Width / Height;
                var sourceRatio = image.Width / (float) image.Height;

                Content.Size = sourceRatio > targetRatio
                    ? new ScalableVector2(Height * sourceRatio, Height)
                    : new ScalableVector2(Width, Width / sourceRatio);
            }
        }

    }
}
