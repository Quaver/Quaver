using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using SkiaSharp;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Navigation;
using Wobble.Logging;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Importing
{
    /// <summary>
    ///     V2 view for <see cref="ImportingScreen"/> styled after V2 modals, rendered over
    ///     a dimmed snapshot of the outgoing screen with a live banner preview of importing maps.
    /// </summary>
    internal sealed class ImportingScreenView : ScreenView, ISkinV2EditorHost
    {
        private const float DialogSlideInOffset = 14f;
        private const float IndeterminateSweepDurationMs = 1350f;
        private const float ProgressSmoothingRate = 0.16f;
        private const long BannerDecodeThrottleMs = 240;
        private const int BannerCrossfadeMs = 220;

        private SkinStoreV2Lease Skin { get; }

        private SkinV2Config RootConfig { get; set; }

        private SkinV2ImportingConfig Config => RootConfig.Screens.Importing;

        private string HeadingText { get; }

        private Color BackgroundClearColor { get; set; }

        private RenderTarget2D CapturedBackdrop { get; set; }

        private Container ContentRoot { get; set; }

        private NavigationBar FallbackBackground { get; set; }

        private Sprite BackdropSprite { get; set; }

        private Sprite OverlayScrim { get; set; }

        private FlexContainer DialogLayout { get; set; }

        private NineSliceSprite TitlePill { get; set; }

        private SpriteTextPlus TitleText { get; set; }

        private Container BannerContainer { get; set; }

        private Sprite BannerBack { get; set; }

        private Sprite BannerFront { get; set; }

        private NineSliceSprite BannerShade { get; set; }

        private SpriteTextPlus BannerText { get; set; }

        private NineSliceSprite Panel { get; set; }

        private NineSliceSprite PhasePill { get; set; }

        private SpriteTextPlus PhaseText { get; set; }

        private SpriteTextPlus ProgressReadoutText { get; set; }

        private NineSliceSprite ProgressTrack { get; set; }

        private NineSliceSprite ProgressFill { get; set; }

        private NineSliceSprite DetailsPill { get; set; }

        private SpriteTextPlus DetailsPillText { get; set; }

        private NineSliceSprite DetailsBox { get; set; }

        private SpriteTextPlus DetailsText { get; set; }

        private RoundedTextureCache BannerTextureCache { get; set; }

        private Texture2D FallbackBannerTexture { get; set; }

        private Texture2D ActiveBannerTexture { get; set; }

        private Texture2D PreviousBannerTexture { get; set; }

        private readonly object BannerLoadLock = new object();

        private string PendingBackgroundPath { get; set; }

        private string LastLoadedBackgroundPath { get; set; }

        private long LastBannerDecodeStartedMs { get; set; }

        private bool IsDecodingBanner { get; set; }

        private bool IsViewDestroyed { get; set; }

        private float LastWindowWidth { get; set; } = -1;

        private float LastWindowHeight { get; set; } = -1;

        private bool EditorLayoutActive { get; set; }

        private float EditorLeftWidth { get; set; }

        private float EditorRightWidth { get; set; }

        private float EditorBottomHeight { get; set; }

        private List<SkinEditorTarget> editorTargets = new List<SkinEditorTarget>();

        private ImportProgressEventArgs LatestProgress { get; set; } =
            new ImportProgressEventArgs("Preparing Map Library", "Gathering import tasks", 0, 0);

        private float DisplayedProgressRatio { get; set; }

        private float TargetProgressRatio { get; set; }

        private bool IsIndeterminate { get; set; } = true;

        private double IndeterminateElapsedMs { get; set; }

        private bool EntryAnimationPlayed { get; set; }

        public string EditorGroupLabel => LocalizationManager.Get("Screen_V2_ImportingScreen");

        public Container PreviewRoot { get; }

        public Container EditorRoot { get; }

        public IReadOnlyList<SkinEditorTarget> EditorTargets => editorTargets;

        public ImportingScreenView(ImportingScreen screen, string headingText) : base(screen)
        {
            HeadingText = headingText;
            Skin = SkinManager.AcquireV2();
            RootConfig = Skin.Config;

            Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            PreviewRoot = new Container
            {
                Parent = Container,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Pivot = Vector2.Zero
            };
            EditorRoot = new Container
            {
                Parent = Container,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Visible = false
            };

            BuildContent();
        }

        public void SetCapturedBackdrop(RenderTarget2D backdrop)
        {
            if (backdrop == null || backdrop.IsDisposed)
                return;

            if (CapturedBackdrop != null && !ReferenceEquals(CapturedBackdrop, backdrop) && !CapturedBackdrop.IsDisposed)
                CapturedBackdrop.Dispose();

            CapturedBackdrop = backdrop;

            if (BackdropSprite != null)
            {
                BackdropSprite.Image = CapturedBackdrop;
                BackdropSprite.Visible = true;
            }

            if (FallbackBackground != null)
                FallbackBackground.Visible = false;

            PlayEntryAnimation();
        }

        public void SetProgress(ImportProgressEventArgs progress)
        {
            if (progress == null)
                return;

            if (!string.IsNullOrWhiteSpace(progress.BackgroundPath))
                QueueBannerBackgroundLoad(progress.BackgroundPath);

            Container.AddScheduledUpdate(() => ApplyProgress(progress));
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            UpdateProgressBarAnimation(gameTime);
            MaybeStartPendingBannerDecode();
            Container.Update(gameTime);
        }

        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(BackgroundClearColor);
            Container.Draw(gameTime);
        }

        public override void Destroy()
        {
            lock (BannerLoadLock)
                IsViewDestroyed = true;

            DisposeBannerResources();

            if (BackdropSprite != null)
                BackdropSprite.Image = null;

            if (CapturedBackdrop != null && !CapturedBackdrop.IsDisposed)
                CapturedBackdrop.Dispose();

            CapturedBackdrop = null;

            Container.Destroy();
            Skin.Dispose();
        }

        public void EnsureNavigation() => ScreenManager.RemoveElement(ScreenNavigation.ElementKey);

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            RootConfig = config;
            BuildContent();
            UpdateEditorLayout();
        }

        public void SetSkinEditorLayout(bool active, float leftPanelWidth = 0, float rightPanelWidth = 0,
            float assetPanelHeight = 0)
        {
            EditorLayoutActive = active;
            EditorLeftWidth = leftPanelWidth;
            EditorRightWidth = rightPanelWidth;
            EditorBottomHeight = assetPanelHeight;
            EditorRoot.Visible = active;
            UpdateEditorLayout();
        }

        private void BuildContent()
        {
            DisposeBannerCacheOnly();

            if (BackdropSprite != null)
                BackdropSprite.Image = null;

            ContentRoot?.Destroy();
            ContentRoot = new Container
            {
                Parent = PreviewRoot,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height)
            };

            BackgroundClearColor = SkinV2Color.Parse(Config.Background.SolidColor);

            FallbackBackground = new NavigationBar(WindowManager.Width, WindowManager.Height)
            {
                Parent = ContentRoot,
                Background = SkinV2Background.Create(Skin, Config.Background),
                Visible = CapturedBackdrop == null
            };

            BackdropSprite = new Sprite
            {
                Parent = ContentRoot,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Image = CapturedBackdrop,
                Visible = CapturedBackdrop != null,
                SpriteBatchOptions = new SpriteBatchOptions { BlendState = BlendState.Opaque }
            };

            OverlayScrim = new Sprite
            {
                Parent = ContentRoot,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Tint = SkinV2Color.Parse(Config.Overlay.Color),
                Alpha = Config.Overlay.Opacity
            };

            BuildDialog();

            editorTargets = new List<SkinEditorTarget>
            {
                new SkinEditorTarget("importing-background",
                    LocalizationManager.Get("SkinEditor_Component_Background"),
                    "Screens.Importing.Background", FallbackBackground),
                new SkinEditorTarget("importing-overlay",
                    "Import Overlay",
                    "Screens.Importing.Overlay", OverlayScrim),
                new SkinEditorTarget("importing-card",
                    "Import Dialog",
                    "Screens.Importing.Card", Panel, BannerContainer, TitlePill),
                new SkinEditorTarget("importing-progress-bar",
                    "Import Progress Bar",
                    "Screens.Importing.ProgressBar", ProgressTrack)
            };

            ApplyProgress(LatestProgress, snapBar: true);

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);
        }

        private void BuildDialog()
        {
            var cardConfig = Config.Card;
            var barConfig = Config.ProgressBar;

            var dialogWidth = Math.Min(cardConfig.Width, Math.Max(360, WindowManager.Width - 64));
            var contentWidth = Math.Max(160, dialogWidth - cardConfig.Padding * 2);
            var cornerRadius = Math.Max(0, cardConfig.CornerRadius);

            DialogLayout = new FlexContainer
            {
                Parent = ContentRoot,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(dialogWidth, 1),
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.FlexStart,
                RowGap = cardConfig.SectionGap
            };

            // 1. Top-left title pill (matches V2 ModalDialog header pill)
            TitleText = new SpriteTextPlus(FontManager.GetWobbleFont(cardConfig.TitleFont),
                HeadingText, cardConfig.TitleFontSize, false)
            {
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(cardConfig.TitleTextColor)
            };

            var titlePillWidth = Math.Min(dialogWidth, TitleText.Width + cardConfig.TitleHorizontalPadding);
            TitlePill = CreateRoundedNineSlice(cornerRadius, SkinV2Color.Parse(cardConfig.TitleColor));
            TitlePill.Parent = DialogLayout;
            TitlePill.Size = new ScalableVector2(titlePillWidth, cardConfig.TitleHeight);
            TitleText.Parent = TitlePill;
            DialogLayout.SetItemOptions(TitlePill, new FlexItemOptions { Basis = cardConfig.TitleHeight, Shrink = 0 });

            // 2. Rounded banner with live importing map background + dark shade + centered subtitle
            var bannerWidthInt = Math.Max(1, (int) Math.Ceiling(dialogWidth));
            var bannerHeightInt = Math.Max(1, (int) Math.Ceiling(cardConfig.BannerHeight));
            BannerTextureCache = new RoundedTextureCache(bannerWidthInt, bannerHeightInt, cornerRadius, cropToFill: true);

            var modalBannerPath = string.IsNullOrWhiteSpace(cardConfig.BannerImage)
                ? RootConfig.Shared.Modal.BannerImage
                : cardConfig.BannerImage;
            FallbackBannerTexture = Skin.LoadTexture(modalBannerPath, UserInterface.DefaultBanner);

            BannerContainer = new Container
            {
                Parent = DialogLayout,
                Size = new ScalableVector2(dialogWidth, cardConfig.BannerHeight)
            };
            DialogLayout.SetItemOptions(BannerContainer, new FlexItemOptions { Basis = cardConfig.BannerHeight, Shrink = 0 });

            BannerBack = new Sprite
            {
                Parent = BannerContainer,
                Size = BannerContainer.Size
            };

            BannerFront = new Sprite
            {
                Parent = BannerContainer,
                Size = BannerContainer.Size,
                Alpha = 0
            };

            if (ActiveBannerTexture != null && !ActiveBannerTexture.IsDisposed)
                BannerTextureCache.Bind(BannerBack, ActiveBannerTexture);
            else if (FallbackBannerTexture != null && !FallbackBannerTexture.IsDisposed)
                BannerTextureCache.Bind(BannerBack, FallbackBannerTexture);

            BannerShade = CreateRoundedNineSlice(cornerRadius, SkinV2Color.Parse(cardConfig.BannerShadeColor));
            BannerShade.Parent = BannerContainer;
            BannerShade.Size = BannerContainer.Size;

            BannerText = new SpriteTextPlus(FontManager.GetWobbleFont(cardConfig.SubtitleFont),
                "Please wait while your maps are being processed.", cardConfig.SubtitleFontSize, false)
            {
                Parent = BannerContainer,
                Alignment = Alignment.MidCenter,
                TextAlignment = TextAlignment.Center,
                Tint = SkinV2Color.Parse(cardConfig.BannerTextColor)
            };

            // 3. Body panel (matches V2 ModalDialog panel with pill headers & dark rounded boxes)
            Panel = CreateRoundedNineSlice(cornerRadius, SkinV2Color.Parse(cardConfig.BackgroundColor));
            Panel.Parent = DialogLayout;
            Panel.Width = dialogWidth;

            var y = cardConfig.Padding;

            // Phase pill + right-aligned progress readout
            PhaseText = new SpriteTextPlus(FontManager.GetWobbleFont(cardConfig.StatusFont),
                LatestProgress.Status, cardConfig.StatusFontSize, false)
            {
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(cardConfig.TitleTextColor)
            };

            PhasePill = CreateRoundedNineSlice(cornerRadius, SkinV2Color.Parse(cardConfig.TitleColor));
            PhasePill.Parent = Panel;
            PhasePill.Position = new ScalableVector2(cardConfig.Padding, y);
            PhasePill.Size = new ScalableVector2(
                Math.Min(contentWidth, PhaseText.Width + cardConfig.PillHorizontalPadding),
                cardConfig.PillHeight);
            PhaseText.Parent = PhasePill;

            ProgressReadoutText = new SpriteTextPlus(FontManager.GetWobbleFont(cardConfig.StatusFont),
                string.Empty, cardConfig.StatusFontSize, false)
            {
                Parent = Panel,
                Alignment = Alignment.TopRight,
                Position = new ScalableVector2(-cardConfig.Padding, y + (cardConfig.PillHeight - PhaseText.Height) / 2f),
                Tint = SkinV2Color.Parse(cardConfig.CounterColor)
            };

            y += cardConfig.PillHeight + cardConfig.ItemGap;

            // Progress bar
            var barHeight = Math.Max(4, (int) Math.Ceiling(barConfig.Height));
            var barCorner = Math.Min(barConfig.CornerRadius, barHeight / 2f);
            var barSlice = Math.Max(1, (int) Math.Ceiling(barCorner));
            var barTexWidth = Math.Max(16, barSlice * 2 + 4);
            var barTexture = RoundedRectTextureCache.Get(barTexWidth, barHeight, barCorner);

            ProgressTrack = new NineSliceSprite(barTexture, new SliceMargins(barSlice, 0))
            {
                Parent = Panel,
                Position = new ScalableVector2(cardConfig.Padding, y),
                Size = new ScalableVector2(contentWidth, barConfig.Height),
                Tint = SkinV2Color.Parse(barConfig.TrackColor)
            };

            ProgressFill = new NineSliceSprite(barTexture, new SliceMargins(barSlice, 0))
            {
                Parent = ProgressTrack,
                Alignment = Alignment.MidLeft,
                Size = new ScalableVector2(0, barConfig.Height),
                Tint = SkinV2Color.Parse(barConfig.FillColor)
            };

            y += barConfig.Height + cardConfig.GroupGap;

            // Current item pill + dark detail box
            DetailsPillText = new SpriteTextPlus(FontManager.GetWobbleFont(cardConfig.StatusFont),
                "Current Item", cardConfig.StatusFontSize, false)
            {
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(cardConfig.TitleTextColor)
            };

            DetailsPill = CreateRoundedNineSlice(cornerRadius, SkinV2Color.Parse(cardConfig.TitleColor));
            DetailsPill.Parent = Panel;
            DetailsPill.Position = new ScalableVector2(cardConfig.Padding, y);
            DetailsPill.Size = new ScalableVector2(
                Math.Min(contentWidth, DetailsPillText.Width + cardConfig.PillHorizontalPadding),
                cardConfig.PillHeight);
            DetailsPillText.Parent = DetailsPill;

            y += cardConfig.PillHeight + cardConfig.ItemGap;

            DetailsBox = CreateRoundedNineSlice(cornerRadius, SkinV2Color.Parse(cardConfig.DetailBoxColor));
            DetailsBox.Parent = Panel;
            DetailsBox.Position = new ScalableVector2(cardConfig.Padding, y);
            DetailsBox.Size = new ScalableVector2(contentWidth, cardConfig.DetailBoxHeight);

            DetailsText = new SpriteTextPlus(FontManager.GetWobbleFont(cardConfig.DetailsFont),
                LatestProgress.Details, cardConfig.DetailsFontSize, false)
            {
                Parent = DetailsBox,
                Alignment = Alignment.MidLeft,
                X = 14,
                Tint = SkinV2Color.Parse(cardConfig.DetailsColor)
            };

            y += cardConfig.DetailBoxHeight + cardConfig.Padding;

            Panel.Height = y;
            DialogLayout.SetItemOptions(Panel, new FlexItemOptions { Basis = Panel.Height, Shrink = 0 });
            DialogLayout.Height = cardConfig.TitleHeight + cardConfig.BannerHeight + Panel.Height + cardConfig.SectionGap * 2;
            DialogLayout.RefreshLayout();
        }

        private static NineSliceSprite CreateRoundedNineSlice(float cornerRadius, Color tint)
        {
            var radius = Math.Max(0, cornerRadius);
            var margin = (int) Math.Ceiling(radius) + 2;
            var textureSize = Math.Max(24, margin * 2 + 4);

            return new NineSliceSprite(
                RoundedRectTextureCache.Get(textureSize, textureSize, radius),
                new SliceMargins(margin))
            {
                Tint = tint
            };
        }

        private void PlayEntryAnimation()
        {
            if (EntryAnimationPlayed || OverlayScrim == null || DialogLayout == null)
                return;

            EntryAnimationPlayed = true;
            var duration = Config.Overlay.AnimationDurationMilliseconds;

            OverlayScrim.ClearAnimations();
            OverlayScrim.Alpha = 0;
            OverlayScrim.FadeTo(Config.Overlay.Opacity, Easing.OutQuint, duration);

            DialogLayout.ClearAnimations();
            DialogLayout.Y = DialogSlideInOffset;
            DialogLayout.MoveToY(0, Easing.OutQuint, duration);
        }

        private void ApplyProgress(ImportProgressEventArgs progress, bool snapBar = false)
        {
            LatestProgress = progress;

            if (Panel == null || PhaseText == null || DetailsText == null)
                return;

            var cardConfig = Config.Card;
            var contentWidth = Math.Max(160, Panel.Width - cardConfig.Padding * 2);

            if (progress.HasProgress)
            {
                IsIndeterminate = false;
                TargetProgressRatio = (float) Math.Clamp(progress.Percentage / 100d, 0, 1);

                if (snapBar || TargetProgressRatio < DisplayedProgressRatio)
                    DisplayedProgressRatio = TargetProgressRatio;

                ProgressReadoutText.Text = $"{progress.Completed:n0} / {progress.Total:n0}  ({progress.Percentage:0}%)";
            }
            else
            {
                IsIndeterminate = true;
                TargetProgressRatio = 0;
                DisplayedProgressRatio = 0;
                ProgressReadoutText.Text = string.Empty;
            }

            var maxPhasePillWidth = Math.Max(120, contentWidth - ProgressReadoutText.Width - (ProgressReadoutText.Width > 0 ? 16 : 0));
            var maxPhaseTextWidth = Math.Max(60, (int) (maxPhasePillWidth - cardConfig.PillHorizontalPadding));
            SetTextAndTruncate(PhaseText, progress.Status ?? string.Empty, maxPhaseTextWidth);
            PhasePill.Width = Math.Min(maxPhasePillWidth, PhaseText.Width + cardConfig.PillHorizontalPadding);

            var detailsMaxWidth = Math.Max(80, (int) (contentWidth - 28));
            SetTextAndTruncate(DetailsText, progress.Details ?? string.Empty, detailsMaxWidth);

            var bannerMaxWidth = Math.Max(100, (int) (BannerContainer.Width - 40));
            SetTextAndTruncate(BannerText, "Please wait while your maps are being processed.", bannerMaxWidth);

            if (snapBar)
                UpdateProgressFillGeometry();
        }

        private void QueueBannerBackgroundLoad(string path)
        {
            lock (BannerLoadLock)
            {
                if (IsViewDestroyed ||
                    string.Equals(path, LastLoadedBackgroundPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(path, PendingBackgroundPath, StringComparison.OrdinalIgnoreCase))
                    return;

                PendingBackgroundPath = path;
            }
        }

        private void MaybeStartPendingBannerDecode()
        {
            string pathToDecode = null;

            lock (BannerLoadLock)
            {
                if (IsViewDestroyed || IsDecodingBanner || string.IsNullOrWhiteSpace(PendingBackgroundPath))
                    return;

                var now = Environment.TickCount64;
                if (LastBannerDecodeStartedMs > 0 && now - LastBannerDecodeStartedMs < BannerDecodeThrottleMs)
                    return;

                pathToDecode = PendingBackgroundPath;
                PendingBackgroundPath = null;
                IsDecodingBanner = true;
                LastBannerDecodeStartedMs = now;
            }

            if (pathToDecode == null)
                return;

            var targetWidth = Math.Max(1, (int) Math.Ceiling(BannerContainer?.Width ?? Config.Card.Width));
            var targetHeight = Math.Max(1, (int) Math.Ceiling(BannerContainer?.Height ?? Config.Card.BannerHeight));

            ThreadScheduler.Run(() =>
            {
                byte[] pixels = null;
                try
                {
                    if (File.Exists(pathToDecode))
                        pixels = DecodeBannerPixels(pathToDecode, targetWidth, targetHeight);
                }
                catch (Exception e)
                {
                    Logger.Warning($"Failed to decode importing map background `{pathToDecode}`: {e.Message}", LogType.Runtime);
                }

                if (pixels == null)
                {
                    lock (BannerLoadLock)
                        IsDecodingBanner = false;
                    return;
                }

                GameBase.Game.ScheduleRenderTargetDraw(() =>
                    ApplyDecodedBanner(pathToDecode, pixels, targetWidth, targetHeight));
            });
        }

        private void ApplyDecodedBanner(string path, byte[] pixels, int width, int height)
        {
            try
            {
                lock (BannerLoadLock)
                {
                    if (IsViewDestroyed)
                        return;
                }

                if (BannerTextureCache == null || BannerBack == null || BannerFront == null)
                    return;

                var device = GameBase.Game.GraphicsDevice;
                if (device == null || device.IsDisposed)
                    return;

                var texture = new Texture2D(device, width, height, false, SurfaceFormat.Color);
                texture.SetData(pixels);

                // Shift the previously active banner behind the incoming banner before crossfading
                if (ActiveBannerTexture != null && !ActiveBannerTexture.IsDisposed)
                {
                    var obsolete = PreviousBannerTexture;
                    PreviousBannerTexture = ActiveBannerTexture;
                    BannerTextureCache.Bind(BannerBack, PreviousBannerTexture);

                    if (obsolete != null && !ReferenceEquals(obsolete, PreviousBannerTexture) && !obsolete.IsDisposed)
                        obsolete.Dispose();
                }

                ActiveBannerTexture = texture;
                BannerTextureCache.Bind(BannerFront, ActiveBannerTexture);
                BannerFront.ClearAnimations();
                BannerFront.Alpha = 0;
                BannerFront.FadeTo(1, Easing.OutQuint, BannerCrossfadeMs);

                lock (BannerLoadLock)
                    LastLoadedBackgroundPath = path;
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to apply importing map background: {e.Message}", LogType.Runtime);
            }
            finally
            {
                lock (BannerLoadLock)
                    IsDecodingBanner = false;
            }
        }

        private static byte[] DecodeBannerPixels(string path, int width, int height)
        {
            using var source = SKImage.FromEncodedData(path);
            using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
            using var paint = new SKPaint { IsAntialias = true };

            if (source == null || surface == null || source.Width <= 0 || source.Height <= 0)
                return null;

            var targetRatio = width / (float) height;
            var sourceRatio = source.Width / (float) source.Height;
            SKRect sourceRect;

            if (sourceRatio > targetRatio)
            {
                var cropWidth = source.Height * targetRatio;
                var left = (source.Width - cropWidth) / 2f;
                sourceRect = new SKRect(left, 0, left + cropWidth, source.Height);
            }
            else
            {
                var cropHeight = source.Width / targetRatio;
                var top = (source.Height - cropHeight) / 2f;
                sourceRect = new SKRect(0, top, source.Width, top + cropHeight);
            }

            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.DrawImage(source, sourceRect, new SKRect(0, 0, width, height),
                new SKSamplingOptions(SKFilterMode.Linear), paint);
            surface.Canvas.Flush();

            var pixels = new byte[width * height * 4];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                var dstInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
                if (!surface.ReadPixels(dstInfo, handle.AddrOfPinnedObject(), width * 4, 0, 0))
                    return null;
            }
            finally
            {
                handle.Free();
            }

            return pixels;
        }

        private void DisposeBannerCacheOnly()
        {
            if (BannerTextureCache != null)
            {
                if (BannerBack != null)
                    BannerTextureCache.Unbind(BannerBack);
                if (BannerFront != null)
                    BannerTextureCache.Unbind(BannerFront);

                BannerTextureCache.Dispose();
                BannerTextureCache = null;
            }
        }

        private void DisposeBannerResources()
        {
            DisposeBannerCacheOnly();

            if (ActiveBannerTexture != null && !ActiveBannerTexture.IsDisposed)
                ActiveBannerTexture.Dispose();
            ActiveBannerTexture = null;

            if (PreviousBannerTexture != null && !PreviousBannerTexture.IsDisposed)
                PreviousBannerTexture.Dispose();
            PreviousBannerTexture = null;
        }

        private void UpdateProgressBarAnimation(GameTime gameTime)
        {
            if (ProgressTrack == null || ProgressFill == null)
                return;

            var dt = gameTime.ElapsedGameTime.TotalMilliseconds;

            if (IsIndeterminate)
            {
                IndeterminateElapsedMs = (IndeterminateElapsedMs + dt) % IndeterminateSweepDurationMs;
                var phase = (float) (IndeterminateElapsedMs / IndeterminateSweepDurationMs);
                var barWidth = Math.Max(ProgressTrack.Height, ProgressTrack.Width * Config.ProgressBar.IndeterminateWidthRatio);
                var travel = ProgressTrack.Width - barWidth;
                var eased = 0.5f - 0.5f * MathF.Cos(phase * MathF.Tau);

                ProgressFill.Width = barWidth;
                ProgressFill.X = travel * eased;
                return;
            }

            var step = (float) Math.Min(1.0, dt * ProgressSmoothingRate / 16.667);
            DisplayedProgressRatio = MathHelper.Lerp(DisplayedProgressRatio, TargetProgressRatio, step);
            if (MathF.Abs(TargetProgressRatio - DisplayedProgressRatio) < 0.002f)
                DisplayedProgressRatio = TargetProgressRatio;

            UpdateProgressFillGeometry();
        }

        private void UpdateProgressFillGeometry()
        {
            if (ProgressTrack == null || ProgressFill == null || IsIndeterminate)
                return;

            ProgressFill.X = 0;
            ProgressFill.Width = DisplayedProgressRatio <= 0.001f
                ? 0
                : Math.Max(ProgressTrack.Height, ProgressTrack.Width * DisplayedProgressRatio);
        }

        private static void SetTextAndTruncate(SpriteTextPlus text, string value, int maxWidth)
        {
            text.Text = value;

            if (!string.IsNullOrEmpty(text.Text) && text.Width > maxWidth)
                text.TruncateWithEllipsis(maxWidth);
        }

        private void UpdateResponsiveLayout(bool force = false)
        {
            var width = WindowManager.Width;
            var height = WindowManager.Height;

            if (!force && Math.Abs(width - LastWindowWidth) < 0.001f &&
                Math.Abs(height - LastWindowHeight) < 0.001f)
                return;

            LastWindowWidth = width;
            LastWindowHeight = height;

            Container.Size = new ScalableVector2(width, height);
            PreviewRoot.Size = new ScalableVector2(width, height);
            ContentRoot.Size = new ScalableVector2(width, height);
            FallbackBackground.Size = new ScalableVector2(width, height);
            BackdropSprite.Size = new ScalableVector2(width, height);
            OverlayScrim.Size = new ScalableVector2(width, height);

            var dialogWidth = Math.Min(Config.Card.Width, Math.Max(360, width - 64));
            if (Math.Abs(DialogLayout.Width - dialogWidth) > 0.5f)
            {
                var contentWidth = Math.Max(160, dialogWidth - Config.Card.Padding * 2);
                DialogLayout.Width = dialogWidth;
                BannerContainer.Width = dialogWidth;
                BannerBack.Width = dialogWidth;
                BannerFront.Width = dialogWidth;
                BannerShade.Width = dialogWidth;
                Panel.Width = dialogWidth;
                ProgressTrack.Width = contentWidth;
                DetailsBox.Width = contentWidth;
                DialogLayout.RefreshLayout();
                ApplyProgress(LatestProgress, snapBar: true);
            }

            UpdateEditorLayout();
        }

        private void UpdateEditorLayout()
        {
            Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            EditorRoot.Size = Container.Size;

            if (!EditorLayoutActive)
            {
                PreviewRoot.Position = new ScalableVector2(0, 0);
                PreviewRoot.Scale = Vector2.One;
                return;
            }

            const float margin = 16;
            var availableWidth = Math.Max(1,
                WindowManager.Width - EditorLeftWidth - EditorRightWidth - margin * 2);
            var availableHeight = Math.Max(1,
                WindowManager.Height - EditorBottomHeight - margin * 2);
            var scale = Math.Min(availableWidth / WindowManager.Width,
                availableHeight / WindowManager.Height);
            PreviewRoot.Scale = new Vector2(scale);
            PreviewRoot.Position = new ScalableVector2(
                EditorLeftWidth + margin + (availableWidth - WindowManager.Width * scale) / 2f,
                margin + (availableHeight - WindowManager.Height * scale) / 2f);
        }
    }
}
