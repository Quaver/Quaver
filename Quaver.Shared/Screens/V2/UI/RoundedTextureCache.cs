using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Assets;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Logging;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.UI
{
    /// <summary>
    ///     Caches rounded render-target copies so repeated images can use the normal sprite batch
    /// </summary>
    internal sealed class RoundedTextureCache : IDisposable
    {
        private const int MaximumCachedTextures = 64;
        private const int MaximumPooledTargets = 32;

        /// <summary>
        ///     Composites straight-alpha overlays onto an opaque surface while keeping destination alpha opaque.
        /// </summary>
        private static readonly BlendState StraightAlphaOverlayBlend = new()
        {
            ColorSourceBlend = Blend.SourceAlpha,
            ColorDestinationBlend = Blend.InverseSourceAlpha,
            ColorBlendFunction = BlendFunction.Add,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.InverseSourceAlpha,
            AlphaBlendFunction = BlendFunction.Add
        };

        private int LogicalWidth { get; }
        private int LogicalHeight { get; }
        private float LogicalRadius { get; }
        private bool CropToFill { get; }
        private int LogicalContentLeftInset { get; }

        private float RenderScale { get; set; }
        private int Width { get; set; }
        private int Height { get; set; }
        private float Radius { get; set; }
        private int ContentLeftInset { get; set; }
        private int ShaderWidth { get; set; }
        private int ShaderHeight { get; set; }
        private float ShaderRadius { get; set; }

        private object SyncRoot { get; } = new();
        private Dictionary<TextureKey, CachedTexture> Textures { get; } = new();
        private Dictionary<Sprite, CachedTexture> Bindings { get; } = new();
        private Stack<RenderTarget2D> PooledTargets { get; } = new();
        private RenderTarget2D? CombinedScratchTarget { get; set; }
        private Shader? Shader { get; set; }
        private long LastUsed { get; set; }
        private long Generation { get; set; }
        private bool IsDisposed { get; set; }

        internal RoundedTextureCache(int width, int height, float radius, bool cropToFill = false, int contentLeftInset = 0)
        {
            LogicalWidth = Math.Max(1, width);
            LogicalHeight = Math.Max(1, height);
            LogicalRadius = Math.Max(0, radius);
            CropToFill = cropToFill;
            LogicalContentLeftInset = Math.Max(0, Math.Min(LogicalWidth - 1, contentLeftInset));

            UpdateRenderDimensions();
            WindowManager.ResolutionChanged += OnResolutionChanged;
            WindowManager.VirtualScreenSizeChanged += OnVirtualScreenSizeChanged;
        }

        private static float GetRenderScale()
        {
            var graphics = GameBase.Game?.Graphics;
            var scale = graphics != null && WindowManager.VirtualScreen.X > 0 && WindowManager.VirtualScreen.Y > 0
                ? Math.Max(
                    graphics.PreferredBackBufferWidth / WindowManager.VirtualScreen.X,
                    graphics.PreferredBackBufferHeight / WindowManager.VirtualScreen.Y)
                : Math.Max(WindowManager.ScreenScale.X, WindowManager.ScreenScale.Y);
            return scale > 0 ? Math.Max(0.25f, scale) : 1f;
        }

        private void UpdateRenderDimensions()
        {
            RenderScale = GetRenderScale();
            Width = Math.Max(1, (int) Math.Ceiling(LogicalWidth * RenderScale));
            Height = Math.Max(1, (int) Math.Ceiling(LogicalHeight * RenderScale));
            Radius = LogicalRadius * RenderScale;
            ContentLeftInset = LogicalContentLeftInset > 0
                ? Math.Max(1, Math.Min(Width - 1, (int) Math.Round(LogicalContentLeftInset * RenderScale)))
                : 0;
        }

        private void OnResolutionChanged(object? sender, WindowResolutionChangedEventArgs e) =>
            InvalidateForScaleChange();

        private void OnVirtualScreenSizeChanged(object? sender, WindowVirtualScreenSizeChangedEventArgs e) =>
            InvalidateForScaleChange();

        private void InvalidateForScaleChange()
        {
            lock (SyncRoot)
            {
                if (IsDisposed)
                    return;

                var newScale = GetRenderScale();
                if (Math.Abs(newScale - RenderScale) <= 0.001f)
                    return;

                Generation++;
                var generation = Generation;

                var oldTextures = new List<RenderTarget2D>();
                var activeEntries = new List<CachedTexture>();
                var inactiveKeys = new List<TextureKey>();

                foreach (var pair in Textures)
                {
                    var cached = pair.Value;
                    if (cached.Texture != null)
                    {
                        oldTextures.Add(cached.Texture);
                        cached.Texture = null;
                    }

                    if (cached.Users.Count > 0)
                    {
                        foreach (var sprite in cached.Users)
                        {
                            if (!sprite.IsDisposed)
                                sprite.Visible = false;
                        }

                        activeEntries.Add(cached);
                    }
                    else
                    {
                        inactiveKeys.Add(pair.Key);
                    }
                }

                foreach (var key in inactiveKeys)
                    Textures.Remove(key);

                while (PooledTargets.Count > 0)
                    oldTextures.Add(PooledTargets.Pop());

                if (CombinedScratchTarget != null)
                {
                    oldTextures.Add(CombinedScratchTarget);
                    CombinedScratchTarget = null;
                }

                UpdateRenderDimensions();

                if (oldTextures.Count > 0)
                {
                    GameBase.Game.ScheduleRenderTargetDraw(() =>
                    {
                        GameBase.Game.TryEndBatch();
                        foreach (var target in oldTextures)
                        {
                            if (target != null && !target.IsDisposed)
                                target.Dispose();
                        }
                    });
                }

                foreach (var entry in activeEntries)
                {
                    var pending = entry;
                    GameBase.Game.ScheduleBudgetedRenderTargetDraw(() => CreateTexture(pending, generation));
                }
            }
        }

        public void Bind(Sprite sprite, Texture2D source, Texture2D? overlay = null, Color? leftStripColor = null, SkinV2ImageStyle? imageStyle = null)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || sprite.IsDisposed)
                    return;

                var key = new TextureKey(source, overlay, leftStripColor ?? Color.Transparent, imageStyle);
                if (Bindings.TryGetValue(sprite, out var previous) && previous.Key == key)
                    return;

                Unbind(sprite);
                if (source == null || source.IsDisposed || overlay?.IsDisposed == true)
                    return;

                if (!Textures.TryGetValue(key, out var cached))
                {
                    cached = new CachedTexture(key);
                    Textures.Add(key, cached);
                    var pending = cached;
                    var generation = Generation;
                    GameBase.Game.ScheduleBudgetedRenderTargetDraw(() => CreateTexture(pending, generation));
                }

                cached.LastUsed = ++LastUsed;
                cached.Users.Add(sprite);
                Bindings.Add(sprite, cached);
                ApplyTexture(sprite, cached);
                TrimCache();
            }
        }

        public void Unbind(Sprite sprite)
        {
            lock (SyncRoot)
            {
                if (Bindings.Remove(sprite, out var cached))
                {
                    cached.Users.Remove(sprite);
                    cached.LastUsed = ++LastUsed;
                }

                sprite.Visible = false;
                TrimCache();
            }
        }

        private static void ApplyTexture(Sprite sprite, CachedTexture cached)
        {
            sprite.Image = cached.Texture;
            sprite.Visible = cached.Texture != null && !cached.Texture.IsDisposed;
        }

        private void CreateTexture(CachedTexture cached, long generation)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || generation != Generation || !Textures.TryGetValue(cached.Key, out var current) || current != cached)
                    return;

                if (cached.Users.Count == 0)
                {
                    Textures.Remove(cached.Key);
                    return;
                }

                if (cached.Key.Source.IsDisposed || cached.Key.Overlay?.IsDisposed == true)
                    return;

                try
                {
                    cached.Texture = RenderTexture(cached.Key.Source, cached.Key.Overlay, cached.Key.LeftStripColor, cached.Key.ImageStyle);
                    foreach (var sprite in cached.Users)
                    {
                        if (!sprite.IsDisposed)
                            ApplyTexture(sprite, cached);
                    }
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, LogType.Runtime);
                }
            }
        }

        private RenderTarget2D AcquireTarget(GraphicsDevice device)
        {
            while (PooledTargets.Count > 0)
            {
                var pooled = PooledTargets.Pop();
                if (pooled != null && !pooled.IsDisposed)
                    return pooled;
            }

            return new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color,
                DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        private RenderTarget2D RenderTexture(Texture2D source, Texture2D? overlay, Color leftStripColor, SkinV2ImageStyle? imageStyle)
        {
            var game = GameBase.Game;
            var device = game.GraphicsDevice;

            var previousTargets = device.GetRenderTargets();
            var viewport = device.Viewport;
            var scissor = device.ScissorRectangle;

            var target = AcquireTarget(device);
            var intermediateTargets = new List<RenderTarget2D>();
            var usedCombined = false;

            try
            {
                game.TryEndBatch();

                if (Shader == null)
                {
                    Shader = RoundedRectShader.Create(Radius);
                    RoundedRectShader.UpdateSize(Shader, new Vector2(Width, Height));
                    ShaderWidth = Width;
                    ShaderHeight = Height;
                    ShaderRadius = Radius;
                }
                else if (ShaderWidth != Width || ShaderHeight != Height || Math.Abs(ShaderRadius - Radius) > 0.001f)
                {
                    RoundedRectShader.UpdateSize(Shader, new Vector2(Width, Height));
                    RoundedRectShader.UpdateRadius(Shader, Radius);
                    ShaderWidth = Width;
                    ShaderHeight = Height;
                    ShaderRadius = Radius;
                }

                var roundedSource = source;
                Rectangle? roundedSourceRect = null;

                // Cropped source coordinates are not 0..1, which makes the rounded shader mask the wrong corners
                if (overlay != null || ContentLeftInset > 0 || imageStyle != null || CropToFill && source.Width * Height != source.Height * Width)
                {
                    var contentWidth = Width - ContentLeftInset;
                    var contentBounds = new Rectangle(ContentLeftInset, 0, contentWidth, Height);
                    var initialSourceRect = CropToFill && imageStyle == null ? GetFillSourceRectangle(source, contentWidth, Height) : (Rectangle?) null;
                    var (sampledSource, sampledRect) = imageStyle == null
                        ? DownsampleIfNeeded(game, device, source, initialSourceRect, contentWidth, Height, intermediateTargets)
                        : (source, null);

                    if (CombinedScratchTarget == null || CombinedScratchTarget.IsDisposed)
                        CombinedScratchTarget = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color,
                            DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

                    device.SetRenderTarget(CombinedScratchTarget);
                    device.Clear(Color.Transparent);

                    game.BeginBatch(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);

                    if (ContentLeftInset > 0)
                        game.SpriteBatch.Draw(WobbleAssets.WhiteBox, new Rectangle(0, 0, ContentLeftInset, Height), leftStripColor);

                    if (imageStyle != null)
                        imageStyle.Draw(game.SpriteBatch, source, new MonoGame.Extended.RectangleF(contentBounds.X, 0, contentWidth, Height), Color.White, RenderScale);
                    else
                        game.SpriteBatch.Draw(sampledSource, contentBounds, sampledRect, Color.White);
                    game.TryEndBatch();

                    if (overlay != null)
                    {
                        game.BeginBatch(SpriteSortMode.Deferred, StraightAlphaOverlayBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
                        game.SpriteBatch.Draw(overlay, contentBounds, Color.White);
                        game.TryEndBatch();
                    }

                    roundedSource = CombinedScratchTarget;
                    usedCombined = true;
                }
                else
                {
                    var initialSourceRect = CropToFill ? GetFillSourceRectangle(source, Width, Height) : (Rectangle?) null;
                    (roundedSource, roundedSourceRect) = DownsampleIfNeeded(game, device, source, initialSourceRect, Width, Height, intermediateTargets);
                }

                device.SetRenderTarget(target);
                device.Clear(Color.Transparent);

                // Preserve straight alpha so the ordinary sprite applies blending only once
                game.BeginBatch(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, Shader.ShaderEffect, Matrix.Identity);
                game.SpriteBatch.Draw(roundedSource, new Rectangle(0, 0, Width, Height),
                    usedCombined ? null : roundedSourceRect, Color.White);
                game.TryEndBatch();

                return target;
            }
            catch
            {
                target.Dispose();
                throw;
            }
            finally
            {
                game.TryEndBatch();

                device.SetRenderTargets(previousTargets);
                device.Viewport = viewport;
                device.ScissorRectangle = scissor;

                foreach (var intermediate in intermediateTargets)
                    intermediate.Dispose();
            }
        }

        /// <summary>
        ///     Progressively halves textures that are more than 2x larger than the destination
        ///     so single-pass bilinear sampling does not alias or drop pixels.
        /// </summary>
        private static (Texture2D Texture, Rectangle? SourceRectangle) DownsampleIfNeeded(
            WobbleGame game, GraphicsDevice device, Texture2D source, Rectangle? sourceRect,
            int destinationWidth, int destinationHeight, List<RenderTarget2D> intermediateTargets)
        {
            var currentTexture = source;
            var currentRect = sourceRect;
            var currentWidth = currentRect?.Width ?? source.Width;
            var currentHeight = currentRect?.Height ?? source.Height;

            while (currentWidth > destinationWidth * 2 || currentHeight > destinationHeight * 2)
            {
                var nextWidth = Math.Max(destinationWidth, (currentWidth + 1) / 2);
                var nextHeight = Math.Max(destinationHeight, (currentHeight + 1) / 2);

                var stepTarget = new RenderTarget2D(device, nextWidth, nextHeight, false, SurfaceFormat.Color,
                    DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                intermediateTargets.Add(stepTarget);

                device.SetRenderTarget(stepTarget);
                device.Clear(Color.Transparent);
                game.BeginBatch(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
                game.SpriteBatch.Draw(currentTexture, new Rectangle(0, 0, nextWidth, nextHeight), currentRect, Color.White);
                game.TryEndBatch();

                currentTexture = stepTarget;
                currentRect = null;
                currentWidth = nextWidth;
                currentHeight = nextHeight;
            }

            return (currentTexture, currentRect);
        }

        private static Rectangle GetFillSourceRectangle(Texture2D source, int destinationWidth, int destinationHeight)
        {
            var targetRatio = destinationWidth / (float) destinationHeight;
            var sourceRatio = source.Width / (float) source.Height;

            if (sourceRatio > targetRatio)
            {
                var width = Math.Max(1, (int) Math.Round(source.Height * targetRatio));
                return new Rectangle((source.Width - width) / 2, 0, width, source.Height);
            }

            var height = Math.Max(1, (int) Math.Round(source.Width / targetRatio));
            return new Rectangle(0, (source.Height - height) / 2, source.Width, height);
        }

        private void TrimCache()
        {
            while (Textures.Count > MaximumCachedTextures)
            {
                CachedTexture? oldest = null;
                foreach (var cached in Textures.Values)
                {
                    if (cached.Users.Count == 0 && (oldest == null || cached.LastUsed < oldest.LastUsed))
                        oldest = cached;
                }

                // Textures displayed by pooled rows stay alive until these rows release them
                if (oldest == null)
                    return;

                Textures.Remove(oldest.Key);

                var texture = oldest.Texture;
                if (texture != null && !texture.IsDisposed)
                {
                    if (PooledTargets.Count < MaximumPooledTargets)
                        PooledTargets.Push(texture);
                    else
                        GameBase.Game.ScheduleRenderTargetDraw(() => texture.Dispose());
                }
            }
        }

        public void Dispose()
        {
            lock (SyncRoot)
            {
                if (IsDisposed)
                    return;

                IsDisposed = true;
                WindowManager.ResolutionChanged -= OnResolutionChanged;
                WindowManager.VirtualScreenSizeChanged -= OnVirtualScreenSizeChanged;

                var textures = new List<CachedTexture>(Textures.Values);
                var pooledTargets = new List<RenderTarget2D>(PooledTargets);
                var combinedScratch = CombinedScratchTarget;
                Textures.Clear();
                Bindings.Clear();
                PooledTargets.Clear();
                CombinedScratchTarget = null;
                GameBase.Game.ScheduleRenderTargetDraw(() =>
                {
                    GameBase.Game.TryEndBatch();
                    foreach (var cached in textures)
                        cached.Texture?.Dispose();

                    foreach (var pooled in pooledTargets)
                        pooled?.Dispose();

                    combinedScratch?.Dispose();
                    Shader?.Dispose();
                    Shader = null;
                });
            }
        }

        /// <summary>
        ///     Tracks one generated texture and every sprite currently using it
        /// </summary>
        private readonly record struct TextureKey(Texture2D Source, Texture2D? Overlay, Color LeftStripColor, SkinV2ImageStyle? ImageStyle);

        private sealed class CachedTexture(TextureKey key)
        {
            public TextureKey Key { get; } = key;
            public RenderTarget2D? Texture { get; set; }
            public HashSet<Sprite> Users { get; } = new();
            public long LastUsed { get; set; }
        }
    }
}
