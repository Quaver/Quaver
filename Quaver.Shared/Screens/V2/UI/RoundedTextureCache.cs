using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Wobble;
using Wobble.Assets;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Logging;

namespace Quaver.Shared.Screens.V2.UI
{
    /// <summary>
    ///     Caches rounded render-target copies so repeated images can use the normal sprite batch
    /// </summary>
    internal sealed class RoundedTextureCache(int width, int height, float radius, bool cropToFill = false, int contentLeftInset = 0) : IDisposable
    {
        private const int MaximumCachedTextures = 64;
        private const int MaximumPooledTargets = 32;

        private int Width { get; } = width;
        private int Height { get; } = height;

        private float Radius { get; } = radius;
        private bool CropToFill { get; } = cropToFill;
        private int ContentLeftInset { get; } = Math.Max(0, Math.Min(width - 1, contentLeftInset));
        private object SyncRoot { get; } = new();
        private Dictionary<TextureKey, CachedTexture> Textures { get; } = new();
        private Dictionary<Sprite, CachedTexture> Bindings { get; } = new();
        private Stack<RenderTarget2D> PooledTargets { get; } = new();
        private RenderTarget2D CombinedScratchTarget { get; set; }
        private Shader Shader { get; set; }
        private long LastUsed { get; set; }
        private bool IsDisposed { get; set; }

        public void Bind(Sprite sprite, Texture2D source, Texture2D overlay = null, Color? leftStripColor = null)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || sprite.IsDisposed)
                    return;

                var key = new TextureKey(source, overlay, leftStripColor ?? Color.Transparent);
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
                    GameBase.Game.ScheduleBudgetedRenderTargetDraw(() => CreateTexture(pending));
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

        private void CreateTexture(CachedTexture cached)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || !Textures.TryGetValue(cached.Key, out var current) || current != cached)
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
                    cached.Texture = RenderTexture(cached.Key.Source, cached.Key.Overlay, cached.Key.LeftStripColor);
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

        private RenderTarget2D RenderTexture(Texture2D source, Texture2D overlay, Color leftStripColor)
        {
            var game = GameBase.Game;
            var device = game.GraphicsDevice;

            var previousTargets = device.GetRenderTargets();
            var viewport = device.Viewport;
            var scissor = device.ScissorRectangle;

            var target = AcquireTarget(device);
            var usedCombined = false;

            try
            {
                game.TryEndBatch();

                if (Shader == null)
                {
                    Shader = RoundedRectShader.Create(Radius);
                    RoundedRectShader.UpdateSize(Shader, new Vector2(Width, Height));
                }

                var roundedSource = source;
                if (overlay != null || ContentLeftInset > 0)
                {
                    if (CombinedScratchTarget == null || CombinedScratchTarget.IsDisposed)
                        CombinedScratchTarget = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color,
                            DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

                    device.SetRenderTarget(CombinedScratchTarget);
                    device.Clear(Color.Transparent);

                    var contentWidth = Width - ContentLeftInset;
                    var contentBounds = new Rectangle(ContentLeftInset, 0, contentWidth, Height);

                    game.BeginBatch(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);

                    if (ContentLeftInset > 0)
                        game.SpriteBatch.Draw(WobbleAssets.WhiteBox, new Rectangle(0, 0, ContentLeftInset, Height), leftStripColor);

                    game.SpriteBatch.Draw(source, contentBounds, CropToFill ? GetFillSourceRectangle(source, contentWidth, Height) : null, Color.White);
                    game.TryEndBatch();

                    if (overlay != null)
                    {
                        game.BeginBatch(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
                        game.SpriteBatch.Draw(overlay, contentBounds, Color.White);
                        game.TryEndBatch();
                    }

                    roundedSource = CombinedScratchTarget;
                    usedCombined = true;
                }

                device.SetRenderTarget(target);
                device.Clear(Color.Transparent);

                // Preserve straight alpha so the ordinary sprite applies blending only once
                game.BeginBatch(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, Shader.ShaderEffect, Matrix.Identity);
                game.SpriteBatch.Draw(roundedSource, new Rectangle(0, 0, Width, Height),
                    !usedCombined && CropToFill ? GetFillSourceRectangle(source, Width, Height) : null, Color.White);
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
            }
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
                CachedTexture oldest = null;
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
        private readonly record struct TextureKey(Texture2D Source, Texture2D Overlay, Color LeftStripColor);

        private sealed class CachedTexture(TextureKey key)
        {
            public TextureKey Key { get; } = key;
            public RenderTarget2D Texture { get; set; }
            public HashSet<Sprite> Users { get; } = new();
            public long LastUsed { get; set; }
        }
    }
}
