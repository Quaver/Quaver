using System;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModHelper = Quaver.API.Helpers.ModHelper;
using ModeHelper = Quaver.API.Helpers.ModeHelper;
using Quaver.Shared.Assets;
using Quaver.Shared.Audio;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Modifiers;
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
        private const float InlineStatsWidth = 270;
        private const float GridStatsWidth = 160;
        internal const float SelectionStatsGap = 8;
        private const float SelectionTimeGap = SkinV2MarginsConfig.Md;

        internal static float GetSelectionStatsReservedWidth(SkinV2FooterMusicPlayerConfig config)
        {
            if (config.SelectionStatsDisplay == SkinV2SelectionStatsDisplay.Hidden ||
                !(config.SelectionStats.ShowKeymode || config.SelectionStats.ShowBpm || config.SelectionStats.ShowLongNotePercentage || config.SelectionStats.ShowNotesPerSecond))
                return 0;

            return (config.SelectionStatsDisplay == SkinV2SelectionStatsDisplay.Grid ? GridStatsWidth : InlineStatsWidth) + SelectionStatsGap;
        }

        private const double SeekThresholdMilliseconds = 200;
        private const double ProgressAnimationMilliseconds = 250;
        private const double TrackReadyTimeoutMilliseconds = 300;

        private SkinV2FooterMusicPlayerConfig Config { get; }

        private MusicPlaybackController Playback { get; }

        private bool Expanded { get; set; }

        private bool SelectionMode { get; set; }

        private bool SelectionStatsAllowed { get; set; } = true;

        private Action SelectionPrevious { get; set; } = null!;

        private Action SelectionNext { get; set; } = null!;

        private Func<IAudioTrack?>? ExternalGetTrack { get; set; }

        private Action? ExternalTogglePlayback { get; set; }

        private Func<double, bool>? ExternalSeek { get; set; }

        private Action? ExternalPrevious { get; set; }

        private Action? ExternalNext { get; set; }

        private bool HasExternalPlayback => ExternalGetTrack != null;

        private bool ShowsBanner => Expanded && Config.ShowBanner;

        private float ControlsLeftInset => Config.ControlsLeftInset;

        private Sprite Background { get; }

        private RoundedBanner Banner { get; set; } = null!;

        private Sprite BannerBrightness { get; set; } = null!;

        private MarqueeSpriteText Title { get; set; } = null!;

        private MarqueeSpriteText Artist { get; set; } = null!;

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

        private float SelectionTimeBaseWidth { get; }

        private FlexContainer SelectionMetaGroup { get; }

        private MarqueeSpriteText SelectionTitle { get; }

        private RoundedButton SelectionStats { get; }

        internal Drawable SelectionStatsEditorSurface => SelectionStats;
        internal Drawable BackgroundEditorSurface => Background;
        internal Drawable ControlsEditorSurface => Controls;
        internal Drawable SelectionTitleEditorSurface => SelectionTitle;
        internal Drawable TimeEditorSurface => TimeText;

        internal float SelectionStatsReservedWidth => SelectionMode && SelectionStats.Visible
            ? SelectionStats.Width + SelectionStatsGap : 0;

        private FlexContainer SelectionStatsLayout { get; }

        private FlexContainer SelectionStatsTopRow { get; } = null!;

        private FlexContainer SelectionStatsBottomRow { get; } = null!;

        private SpriteTextPlus? ModeValue { get; }

        private SpriteTextPlus? BpmValue { get; }

        private SpriteTextPlus? LongNoteValue { get; }

        private SpriteTextPlus? NotesPerSecondValue { get; }

        private Texture2D PlayIcon { get; }

        private Texture2D PauseIcon { get; }

        private float LastProgressWidth { get; set; } = -1;

        private IAudioTrack LastTrack { get; set; } = null!;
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
        private int PendingMapMetadataUpdate;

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

            var previous = CreateIconButton(skin.LoadTexture(Config.Icons.Previous, UserInterface.JukeboxBackwardButtonV2),
                new Vector2(Config.PreviousNextIconWidth, Config.PreviousNextIconHeight),
                () =>
                {
                    if (HasExternalPlayback)
                        ExternalPrevious?.Invoke();
                    else if (SelectionMode)
                        SelectionPrevious?.Invoke();
                    else
                        Playback.Previous();
                });

            PlayIcon = skin.LoadTexture(Config.Icons.Play, UserInterface.JukeboxPlayButtonV2);
            PauseIcon = skin.LoadTexture(Config.Icons.Pause, UserInterface.JukeboxPauseButtonV2);
            PlayButton = CreateIconButton(PlayIcon, new Vector2(Config.PlayPauseIconWidth, Config.PlayPauseIconHeight), () =>
            {
                if (HasExternalPlayback)
                    ExternalTogglePlayback?.Invoke();
                else
                    Playback.TogglePlayback();
            });
            PlayButton.CornerRadius = Config.ButtonSize / 2f;

            var next = CreateIconButton(skin.LoadTexture(Config.Icons.Next, UserInterface.JukeboxForwardButton),
                new Vector2(Config.PreviousNextIconWidth, Config.PreviousNextIconHeight),
                () =>
                {
                    if (HasExternalPlayback)
                        ExternalNext?.Invoke();
                    else if (SelectionMode)
                        SelectionNext?.Invoke();
                    else
                        Playback.Next();
                });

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
            Controls.SetItemOptions(TimeSlot, new FlexItemOptions { Basis = Config.TimeWidth, Shrink = 0, Order = 1 });

            TimeText = new SpriteTextPlus(FontManager.GetWobbleFont(Config.TimeFont),
                "00:00 / 00:00", Config.TimeFontSize, false)
            {
                Parent = TimeSlot,
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(Config.SecondaryForegroundColor)
            };
            SelectionTimeBaseWidth = (float) Math.Ceiling(TimeText.Width);

            SelectionMetaGroup = new FlexContainer
            {
                Parent = HiddenControls,
                Size = new ScalableVector2(Config.ProgressWidth, Config.ControlsHeight),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Math.Min(Config.ControlGap, SelectionTimeGap)
            };

            SelectionTitle = new MarqueeSpriteText(FontManager.GetWobbleFont(Config.TitleFont), string.Empty, Config.TitleFontSize, Config.ProgressWidth, cacheText: false)
            {
                Parent = HiddenControls,
                Height = Config.ControlsHeight,
                IsActive = false
            };
            SelectionTitle.TextSprite.Tint = SkinV2Color.Parse(Config.ForegroundColor);
            SelectionTitle.TextSprite.Alignment = Alignment.MidLeft;

            var statsWidth = Config.SelectionStatsDisplay == SkinV2SelectionStatsDisplay.Grid ? GridStatsWidth : InlineStatsWidth;
            SelectionStats = new RoundedButton
            {
                Parent = this,
                Position = new ScalableVector2(Width + SelectionStatsGap, 0),
                Size = new ScalableVector2(statsWidth, GetCollapsedHeight()),
                CornerRadius = Config.CornerRadius,
                Tint = SkinV2Color.Parse(Config.SelectionStatsBackgroundColor),
                IsClickable = false,
                IsInteractionEnabled = false,
                PerformHoverFade = false,
                UsePreviousSpriteBatchOptions = true,
                Visible = false
            };
            SelectionStatsLayout = new FlexContainer
            {
                Parent = SelectionStats,
                Position = new ScalableVector2(10, 0),
                Size = new ScalableVector2(statsWidth - 20, GetCollapsedHeight()),
                Direction = Config.SelectionStatsDisplay == SkinV2SelectionStatsDisplay.Grid ? FlexDirection.Column : FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                JustifyContent = FlexJustifyContent.Center,
                ColumnGap = 10,
                RowGap = 1
            };
            if (Config.SelectionStatsDisplay == SkinV2SelectionStatsDisplay.Grid)
            {
                if (Config.SelectionStats.ShowKeymode || Config.SelectionStats.ShowBpm)
                {
                    SelectionStatsTopRow = new FlexContainer
                    {
                        Parent = SelectionStatsLayout,
                        Size = new ScalableVector2(statsWidth - 20, 20),
                        Direction = FlexDirection.Row,
                        AlignItems = FlexAlignItems.Center,
                        JustifyContent = FlexJustifyContent.Center,
                        ColumnGap = 8
                    };
                    SelectionStatsLayout.SetItemOptions(SelectionStatsTopRow, new FlexItemOptions { Basis = 20, Shrink = 0 });
                }
                if (Config.SelectionStats.ShowLongNotePercentage || Config.SelectionStats.ShowNotesPerSecond)
                {
                    SelectionStatsBottomRow = new FlexContainer
                    {
                        Parent = SelectionStatsLayout,
                        Size = new ScalableVector2(statsWidth - 20, 20),
                        Direction = FlexDirection.Row,
                        AlignItems = FlexAlignItems.Center,
                        JustifyContent = FlexJustifyContent.Center,
                        ColumnGap = 8
                    };
                    SelectionStatsLayout.SetItemOptions(SelectionStatsBottomRow, new FlexItemOptions { Basis = 20, Shrink = 0 });
                }
            }
            if (Config.SelectionStats.ShowKeymode)
            {
                ModeValue = CreateSelectionStat(SelectionStatsTopRow ?? SelectionStatsLayout, null!);
                ModeValue.X = 24;
                new Sprite
                {
                    Parent = ModeValue.Parent,
                    Alignment = Alignment.MidLeft,
                    Size = new ScalableVector2(16, 16),
                    Region = CapsuleIcons.Get(CapsuleIcon.Time),
                    Tint = SkinV2Color.Parse(Config.SelectionStatsColor),
                    UsePreviousSpriteBatchOptions = true
                };
            }
            if (Config.SelectionStats.ShowBpm)
                BpmValue = CreateSelectionStat(SelectionStatsTopRow ?? SelectionStatsLayout, UserInterface.SelectionBpm);
            if (Config.SelectionStats.ShowLongNotePercentage)
                LongNoteValue = CreateSelectionStat(SelectionStatsBottomRow ?? SelectionStatsLayout, UserInterface.SelectionLongNotePercentage);
            if (Config.SelectionStats.ShowNotesPerSecond)
                NotesPerSecondValue = CreateSelectionStat(SelectionStatsBottomRow ?? SelectionStatsLayout, UserInterface.SelectionNotesPerSecond);

            QueueButton = CreateIconButton(skin.LoadTexture(Config.Icons.Queue, UserInterface.JukeboxHamburgerIconV2),
                new Vector2(Config.ListIconWidth, Config.ListIconHeight), () => showQueue(this));
            VolumeButton = CreateIconButton(GlobalIcons.Get(GlobalIcon.Volume), new Vector2(Config.VolumeIconWidth, Config.VolumeIconHeight), () => showVolume(VolumeButton!));

            SetFixedControl(previous);
            SetFixedControl(PlayButton);
            SetFixedControl(next);
            SetFixedControl(QueueButton, 2);
            SetFixedControl(VolumeButton, 3);
            if (!Expanded)
                QueueButton.Parent = HiddenControls;
            Controls.RefreshLayout();

            if (ShowsBanner)
                UpdateBanner(MapManager.Selected?.Value);

            MapManager.Selected!.ValueChanged += OnSelectedMapChanged;
            ModManager.ModsChanged += OnModsChanged;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            UpdateMarqueeAlignment(Title);
            UpdateMarqueeAlignment(Artist);
            if (!SelectionMode)
                UpdateProgressDrag();
            UpdatePlaybackState(gameTime);
        }

        public override void Destroy()
        {
            BannerRequestVersion++;

            MapManager.Selected.ValueChanged -= OnSelectedMapChanged;
            ModManager.ModsChanged -= OnModsChanged;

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
                SetFixedControl(QueueButton, 2);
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

        public void SetSelectionStatsAvailable(bool available)
        {
            if (SelectionStatsAllowed == available)
                return;

            SelectionStatsAllowed = available;
            SelectionStats.Visible = SelectionMode && SelectionStatsAllowed && GetSelectionStatsReservedWidth(Config) > 0 && MapManager.Selected?.Value != null;
        }

        public void SetSelectionMode(bool enabled)
        {
            if (SelectionMode == enabled)
                return;

            SelectionMode = enabled;
            ProgressButton.ResetInteractionState();
            ProgressButton.Parent = enabled ? HiddenControls : Controls;
            SelectionTitle.IsActive = enabled;
            SelectionStats.Visible = enabled && SelectionStatsAllowed && GetSelectionStatsReservedWidth(Config) > 0 && MapManager.Selected?.Value != null;

            if (enabled)
            {
                var timeWidth = GetSelectionTimeWidth();
                TimeSlot.Width = timeWidth;
                SelectionMetaGroup.Parent = Controls;
                SelectionTitle.Parent = SelectionMetaGroup;
                TimeSlot.Parent = SelectionMetaGroup;
                VolumeButton.Parent = SelectionMetaGroup;

                SelectionMetaGroup.SetItemOptions(SelectionTitle, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1, Order = 0 });
                SelectionMetaGroup.SetItemOptions(TimeSlot, new FlexItemOptions { Basis = timeWidth, Shrink = 0, Order = 1 });
                SelectionMetaGroup.SetItemOptions(VolumeButton, new FlexItemOptions { Basis = VolumeButton.Width, Grow = 0, Shrink = 0, Order = 2 });
                Controls.SetItemOptions(SelectionMetaGroup, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1, Order = 1 });
            }
            else
            {
                SelectionMetaGroup.Parent = HiddenControls;
                SelectionTitle.Parent = HiddenControls;
                TimeSlot.Width = Config.TimeWidth;
                TimeSlot.Parent = Controls;
                VolumeButton.Parent = Controls;

                Controls.SetItemOptions(ProgressButton, new FlexItemOptions { Basis = Config.ProgressWidth, Grow = 1, Shrink = 1 });
                Controls.SetItemOptions(TimeSlot, new FlexItemOptions { Basis = Config.TimeWidth, Shrink = 0, Order = 1 });
                SetFixedControl(VolumeButton, 3);
            }

            Controls.RefreshLayout();
            if (enabled)
                SelectionMetaGroup.RefreshLayout();
            SelectionTitle.ResetPosition();

            if (enabled)
                UpdateSelectionMetadata(MapManager.Selected?.Value!);
        }

        public void SetSelectionActions(Action previous, Action next)
        {
            SelectionPrevious = previous;
            SelectionNext = next;
        }

        public void SetExternalPlayback(Func<IAudioTrack?> getTrack, Action togglePlayback,
            Func<double, bool> seek, Action previous, Action next)
        {
            ExternalGetTrack = getTrack;
            ExternalTogglePlayback = togglePlayback;
            ExternalSeek = seek;
            ExternalPrevious = previous;
            ExternalNext = next;
            LastTrack = null!;
            LastProgressWidth = -1;
        }

        public void ClearExternalPlayback()
        {
            ExternalGetTrack = null;
            ExternalTogglePlayback = null;
            ExternalSeek = null;
            ExternalPrevious = null;
            ExternalNext = null;
            LastTrack = null!;
            LastProgressWidth = -1;
        }

        private IAudioTrack? GetActiveTrack() =>
            ExternalGetTrack != null ? ExternalGetTrack() : AudioEngine.Track;

        public void ResetInteractionState()
        {
            foreach (var control in Controls.Children)
                if (control is RoundedButton button)
                    button.ResetInteractionState();
            VolumeButton.ResetInteractionState();
        }

        public void ApplyWidth(float width)
        {
            width = Math.Max(1, width);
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
            if (SelectionMode)
                SelectionMetaGroup.RefreshLayout();
            SelectionTitle.ResetPosition();
            SelectionStats.X = width + SelectionStatsGap;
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

        private SpriteTextPlus CreateSelectionStat(FlexContainer parent, Texture2D icon)
        {
            var item = new Container
            {
                Parent = parent,
                Size = new ScalableVector2(24, 20)
            };
            parent.SetItemOptions(item, new FlexItemOptions { Shrink = 0 });

            if (icon != null)
            {
                new Sprite
                {
                    Parent = item,
                    Alignment = Alignment.MidLeft,
                    Size = new ScalableVector2(16, 16),
                    Image = icon,
                    Tint = SkinV2Color.Parse(Config.SelectionStatsColor),
                    UsePreviousSpriteBatchOptions = true
                };
            }

            return new SpriteTextPlus(FontManager.GetWobbleFont(Config.TimeFont), string.Empty, Config.TimeFontSize, false)
            {
                Parent = item,
                Alignment = Alignment.MidLeft,
                Position = new ScalableVector2(icon == null ? 0 : 24, 0),
                Tint = SkinV2Color.Parse(Config.SelectionStatsColor),
                UsePreviousSpriteBatchOptions = true
            };
        }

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
            var track = GetActiveTrack();
            var validTrack = track != null && !track.IsDisposed;
            var position = validTrack ? Math.Max(0, track!.Position) : 0;
            var length = validTrack ? Math.Max(0, track!.Length) : 0;
            var progress = length > 0 ? Math.Min(1, position / length) : 0;

            if (!ReferenceEquals(track, LastTrack))
            {
                LastTrack = track!;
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
                if (validTrack && (track!.IsPlaying || position > 0 || TrackReadyElapsed >= TrackReadyTimeoutMilliseconds))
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
            {
                TimeText.Text = time;
                if (SelectionMode)
                    UpdateSelectionTimeWidth();
            }

            var icon = validTrack && track!.IsPlaying ? PauseIcon : PlayIcon;
            if (PlayButton.Icon.Image != icon)
                PlayButton.Icon.Image = icon;
        }

        private float GetSelectionTimeWidth() =>
            Math.Max(SelectionTimeBaseWidth, (float) Math.Ceiling(TimeText.Width));

        private void UpdateSelectionTimeWidth()
        {
            var width = GetSelectionTimeWidth();
            if (Math.Abs(width - TimeSlot.Width) < 1f)
                return;

            TimeSlot.Width = width;
            SelectionMetaGroup.SetItemOptions(TimeSlot, new FlexItemOptions { Basis = width, Shrink = 0, Order = 1 });
            SelectionMetaGroup.RefreshLayout();
        }

        private void SeekFromMouse(bool finalSeek = false)
        {
            var track = GetActiveTrack();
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

            if (ExternalSeek != null ? ExternalSeek(progress) : Playback.Seek(progress))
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

        private void OnSelectedMapChanged(object? sender, BindableValueChangedEventArgs<Map> args) =>
            RunOnMainThreadOrSchedule(updateBanner: true);

        private void OnModsChanged(object? sender, ModsChangedEventArgs args) =>
            RunOnMainThreadOrSchedule(updateBanner: false);

        private void RunOnMainThreadOrSchedule(bool updateBanner)
        {
            if (IsDisposed)
                return;

            if (GameBase.Game != null && Thread.CurrentThread.ManagedThreadId == GameBase.Game.MainThreadId)
            {
                var map = MapManager.Selected?.Value;
                if (updateBanner)
                    UpdateBanner(map);
                if (SelectionMode)
                    UpdateSelectionMetadata(map!);
                return;
            }

            if (Interlocked.Exchange(ref PendingMapMetadataUpdate, 1) != 0)
                return;

            AddScheduledUpdate(() =>
            {
                Interlocked.Exchange(ref PendingMapMetadataUpdate, 0);
                if (IsDisposed)
                    return;

                var map = MapManager.Selected?.Value;
                UpdateBanner(map);
                if (SelectionMode)
                    UpdateSelectionMetadata(map!);
            });
        }

        private void UpdateSelectionMetadata(Map map)
        {
            SelectionTitle.TextSprite.Text = map == null ? string.Empty : $"{map.Artist} - {map.Title} [{map.DifficultyName}]";
            SelectionTitle.ResetPosition();
            SelectionStats.Visible = SelectionStatsAllowed && map != null && GetSelectionStatsReservedWidth(Config) > 0;

            if (map == null)
                return;

            if (ModeValue != null)
            {
                ModeValue.Text = ModeHelper.ToShortHand(map.Mode, map.HasScratchKey);
                UpdateSelectionStatWidth(ModeValue);
            }

            if (BpmValue != null)
            {
                BpmValue.Text = $"{map.Bpm * ModHelper.GetRateFromMods(ModManager.Mods):0}";
                UpdateSelectionStatWidth(BpmValue);
            }

            if (LongNoteValue != null)
            {
                LongNoteValue.Text = $"{(int) map.LNPercentage}%";
                UpdateSelectionStatWidth(LongNoteValue);
            }

            if (NotesPerSecondValue != null)
            {
                NotesPerSecondValue.Text = $"{Math.Floor(map.NotesPerSecond * 100) / 100:0.##}";
                UpdateSelectionStatWidth(NotesPerSecondValue);
            }

            var contentWidth = Config.SelectionStatsDisplay == SkinV2SelectionStatsDisplay.Grid
                ? Math.Max(GetStatsRowWidth(SelectionStatsTopRow, 8), GetStatsRowWidth(SelectionStatsBottomRow, 8))
                : GetStatsRowWidth(SelectionStatsLayout, SelectionStatsLayout.ColumnGap);
            SelectionStats.Width = contentWidth + 20;
            SelectionStatsLayout.Width = contentWidth;
            if (SelectionStatsTopRow != null)
                SelectionStatsTopRow.Width = contentWidth;
            if (SelectionStatsBottomRow != null)
                SelectionStatsBottomRow.Width = contentWidth;
            SelectionStatsTopRow?.RefreshLayout();
            SelectionStatsBottomRow?.RefreshLayout();
            SelectionStatsLayout.RefreshLayout();
        }

        private static void UpdateSelectionStatWidth(SpriteTextPlus value)
        {
            var width = value.X + value.Width;
            value.Parent.Width = width;
            if (value.Parent.Parent is FlexContainer parent)
                parent.SetItemOptions(value.Parent, new FlexItemOptions { Basis = width, Shrink = 0 });
        }

        private static float GetStatsRowWidth(FlexContainer row, float gap)
        {
            if (row == null)
                return 0;

            var width = 0f;
            foreach (var item in row.Children)
                width += item.Width;

            return width + Math.Max(0, row.Children.Count - 1) * gap;
        }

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
