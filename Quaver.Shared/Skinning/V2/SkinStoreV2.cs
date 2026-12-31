using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Xna.Framework.Graphics;
using Wobble;
using Wobble.Assets;
using Wobble.Configuration;
using Wobble.Logging;
using Wobble.Graphics.UI.Navigation;

namespace Quaver.Shared.Skinning.V2
{
    /// <summary>
    ///     Owns one immutable generation of the selected skin's V2 configuration and custom image assets.
    /// </summary>
    public sealed class SkinStoreV2 : IDisposable
    {
        private static long nextGeneration;

        private readonly object sync = new object();
        private readonly Dictionary<string, Texture2D> textures =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Texture2D> staleTextures = new HashSet<Texture2D>();
        private readonly Dictionary<string, SkinV2AnimatedTexture> animatedImages =
            new Dictionary<string, SkinV2AnimatedTexture>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<SkinV2AnimatedTexture> staleAnimatedImages = new HashSet<SkinV2AnimatedTexture>();
        private readonly HashSet<string> reportedAssetWarnings =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> warnings = new List<string>();
        private int leaseCount;
        private bool retired;
        private bool disposed;

        public long Generation { get; } = Interlocked.Increment(ref nextGeneration);

        public string RootDirectory { get; }

        public string ConfigPath { get; }

        public YamlConfig<SkinV2Config> Source { get; }

        public SkinV2Config Config { get; }

        public IReadOnlyList<string> Warnings => warnings.AsReadOnly();

        public SkinStoreV2(string rootDirectory)
        {
            RootDirectory = Path.GetFullPath(string.IsNullOrWhiteSpace(rootDirectory) ? "." : rootDirectory);
            ConfigPath = Path.Combine(RootDirectory, "skin.yml");
            Source = YamlConfig<SkinV2Config>.LoadOptional(ConfigPath);
            Config = Source.GetSnapshot();
            NormalizeCustomElementIds(Config);

            foreach (var warning in Source.Warnings)
            {
                var message = $"Skin V2 ({ConfigPath}): {warning}";
                warnings.Add(message);
                Logger.Warning(message, LogType.Runtime);
            }
        }

        public SkinStoreV2Lease Acquire()
        {
            lock (sync)
            {
                if (disposed || retired)
                    throw new ObjectDisposedException(nameof(SkinStoreV2));

                leaseCount++;
                return new SkinStoreV2Lease(this);
            }
        }

        /// <summary>
        ///     Writes the required metadata and every property opted into skin-author editing.
        /// </summary>
        public bool TrySaveEditableConfig(out IReadOnlyList<string> errors) =>
            Source.TrySaveMain(Config, out errors);

        /// <summary>
        ///     Returns a detached configuration suitable for an in-game editing session.
        /// </summary>
        public SkinV2Config CreateEditableSnapshot()
        {
            var snapshot = Source.GetSnapshot();
            NormalizeCustomElementIds(snapshot);
            return snapshot;
        }

        private static void NormalizeCustomElementIds(SkinV2Config config)
        {
            if (config?.Screens == null)
                return;

            SkinV2CustomElements.EnsureUniqueIds(config.Screens.Main?.CustomElements);
            SkinV2CustomElements.EnsureUniqueIds(config.Screens.Selection?.CustomElements);
        }

        /// <summary>
        ///     Validates and writes an edited snapshot using the restricted Skin V2 YAML contract.
        /// </summary>
        public bool TrySaveEditableConfig(SkinV2Config editedConfig, out IReadOnlyList<string> errors) =>
            Source.TrySaveMain(editedConfig, out errors);

        internal Texture2D LoadTexture(string relativePath, Texture2D fallback)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return fallback;

            if (!TryResolveTexturePath(relativePath, out var fullPath, out var reason))
                return WarnAndFallback(relativePath, reason, fallback);

            lock (sync)
            {
                if (disposed)
                    return fallback;
                if (textures.TryGetValue(fullPath, out var cached) && !cached.IsDisposed)
                    return cached;
            }

            if (!File.Exists(fullPath))
                return WarnAndFallback(relativePath, "the file does not exist", fallback);

            try
            {
                Texture2D texture;
                if (SkinV2ImageDecoder.IsWebpPath(fullPath))
                {
                    if (!SkinV2ImageDecoder.TryDecodeWebpFile(fullPath, firstFrameOnly: true, out var decoded, out var error))
                        return WarnAndFallback(relativePath, error, fallback);

                    texture = CreateTextureFromDecodedAtlas(decoded.Atlases[0]);
                }
                else
                {
                    texture = AssetLoader.LoadTexture2DFromFile(fullPath);
                }

                return CacheTexture(fullPath, texture, fallback);
            }
            catch (Exception e)
            {
                return WarnAndFallback(relativePath, e.Message, fallback);
            }
        }

        internal SkinV2AnimatedTexture LoadAnimatedTexture(string relativePath, Texture2D fallback)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return SkinV2AnimatedTexture.FromSingleTexture(fallback);

            if (!TryResolveTexturePath(relativePath, out var fullPath, out var reason))
            {
                WarnAndFallback(relativePath, reason, fallback);
                return SkinV2AnimatedTexture.FromSingleTexture(fallback);
            }

            if (!SkinV2ImageDecoder.IsWebpPath(fullPath))
                return SkinV2AnimatedTexture.FromSingleTexture(LoadTexture(relativePath, fallback));

            lock (sync)
            {
                if (disposed)
                    return SkinV2AnimatedTexture.FromSingleTexture(fallback);

                if (animatedImages.TryGetValue(fullPath, out var cachedAnimated))
                    return cachedAnimated;

                if (textures.TryGetValue(fullPath, out var cachedStatic) && !cachedStatic.IsDisposed)
                    return SkinV2AnimatedTexture.FromSingleTexture(cachedStatic);
            }

            if (!File.Exists(fullPath))
            {
                WarnAndFallback(relativePath, "the file does not exist", fallback);
                return SkinV2AnimatedTexture.FromSingleTexture(fallback);
            }

            try
            {
                if (!SkinV2ImageDecoder.TryDecodeWebpFile(fullPath, firstFrameOnly: false, out var decoded, out var error))
                {
                    WarnAndFallback(relativePath, error, fallback);
                    return SkinV2AnimatedTexture.FromSingleTexture(fallback);
                }

                if (!decoded.IsAnimated)
                {
                    var texture = CreateTextureFromDecodedAtlas(decoded.Atlases[0]);
                    return SkinV2AnimatedTexture.FromSingleTexture(CacheTexture(fullPath, texture, fallback));
                }

                var animated = SkinV2AnimatedTexture.FromDecoded(GameBase.Game.GraphicsDevice, decoded);
                return CacheAnimatedTexture(fullPath, animated, fallback);
            }
            catch (Exception e)
            {
                WarnAndFallback(relativePath, e.Message, fallback);
                return SkinV2AnimatedTexture.FromSingleTexture(fallback);
            }
        }

        internal Texture2D LoadTextureFromBytes(string relativePath, byte[] bytes, Texture2D fallback)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || bytes == null || bytes.Length == 0)
                return fallback;

            if (!TryResolveTexturePath(relativePath, out var fullPath, out var reason))
                return WarnAndFallback(relativePath, reason, fallback);

            lock (sync)
            {
                if (disposed)
                    return fallback;
                if (textures.TryGetValue(fullPath, out var cached) && !cached.IsDisposed)
                    return cached;
            }

            try
            {
                Texture2D texture;
                if (SkinV2ImageDecoder.IsWebpPath(fullPath) || SkinV2ImageDecoder.HasWebpHeader(bytes))
                {
                    if (!SkinV2ImageDecoder.TryDecodeWebp(bytes, firstFrameOnly: true, out var decoded, out var error))
                        return WarnAndFallback(relativePath, error, fallback);

                    texture = CreateTextureFromDecodedAtlas(decoded.Atlases[0]);
                }
                else
                {
                    using var stream = new MemoryStream(bytes);
                    texture = AssetLoader.LoadTexture2D(stream);
                }

                return CacheTexture(fullPath, texture, fallback);
            }
            catch (Exception e)
            {
                return WarnAndFallback(relativePath, e.Message, fallback);
            }
        }

        internal void InvalidateTextureCache()
        {
            lock (sync)
            {
                if (disposed)
                    return;

                foreach (var texture in textures.Values)
                    RetainStaleTexture(texture);
                textures.Clear();

                foreach (var animated in animatedImages.Values)
                {
                    if (animated != null)
                        staleAnimatedImages.Add(animated);
                }

                animatedImages.Clear();
            }
        }

        private static Texture2D CreateTextureFromDecodedAtlas(SkinV2DecodedAtlas atlas)
        {
            var texture = new Texture2D(GameBase.Game.GraphicsDevice, atlas.Width, atlas.Height, false, SurfaceFormat.Color);
            texture.SetData(atlas.PixelsRgba);
            return texture;
        }

        private SkinV2AnimatedTexture CacheAnimatedTexture(string fullPath, SkinV2AnimatedTexture animated, Texture2D fallback)
        {
            lock (sync)
            {
                if (disposed)
                {
                    animated.Dispose();
                    return SkinV2AnimatedTexture.FromSingleTexture(fallback);
                }

                if (animatedImages.TryGetValue(fullPath, out var cached))
                {
                    animated.Dispose();
                    return cached;
                }

                animatedImages[fullPath] = animated;
                return animated;
            }
        }

        private Texture2D CacheTexture(string fullPath, Texture2D texture, Texture2D fallback)
        {
            lock (sync)
            {
                if (disposed)
                {
                    texture.Dispose();
                    return fallback;
                }

                if (textures.TryGetValue(fullPath, out var cached) && !cached.IsDisposed)
                {
                    texture.Dispose();
                    return cached;
                }

                textures[fullPath] = texture;
                return texture;
            }
        }

        private void RetainStaleTexture(Texture2D texture)
        {
            if (texture != null && !texture.IsDisposed)
                staleTextures.Add(texture);
        }

        private bool TryResolveTexturePath(string relativePath, out string fullPath, out string reason)
        {
            fullPath = null;
            reason = null;
            try
            {
                if (Path.IsPathRooted(relativePath) || Uri.TryCreate(relativePath, UriKind.Absolute, out _))
                {
                    reason = "absolute paths and URLs are not allowed";
                    return false;
                }

                fullPath = Path.GetFullPath(Path.Combine(RootDirectory, relativePath));
                var rootWithSeparator = RootDirectory.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                {
                    reason = "the path leaves the skin directory";
                    return false;
                }

                return true;
            }
            catch (Exception e)
            {
                reason = e.Message;
                return false;
            }
        }

        internal void Release()
        {
            lock (sync)
            {
                if (leaseCount > 0)
                    leaseCount--;
                if (retired && leaseCount == 0)
                    DisposeOwnedTextures();
            }
        }

        public void Retire()
        {
            lock (sync)
            {
                retired = true;
                if (leaseCount == 0)
                    DisposeOwnedTextures();
            }
        }

        public void Dispose()
        {
            lock (sync)
            {
                retired = true;
                if (leaseCount == 0)
                    DisposeOwnedTextures();
            }
        }

        private Texture2D WarnAndFallback(string relativePath, string reason, Texture2D fallback)
        {
            lock (sync)
            {
                var key = relativePath + "\0" + reason;
                if (reportedAssetWarnings.Add(key))
                {
                    var message = $"Skin V2 asset '{relativePath}' was ignored because {reason}.";
                    warnings.Add(message);
                    Logger.Warning(message, LogType.Runtime);
                }
            }

            return fallback;
        }

        private void DisposeOwnedTextures()
        {
            if (disposed)
                return;

            disposed = true;
            foreach (var texture in textures.Values)
            {
                if (texture != null && !texture.IsDisposed)
                    texture.Dispose();
            }

            foreach (var texture in staleTextures)
            {
                if (texture != null && !texture.IsDisposed)
                    texture.Dispose();
            }

            foreach (var animated in animatedImages.Values)
                animated?.Dispose();

            foreach (var animated in staleAnimatedImages)
                animated?.Dispose();

            textures.Clear();
            staleTextures.Clear();
            animatedImages.Clear();
            staleAnimatedImages.Clear();
        }
    }

    public sealed class SkinStoreV2Lease : IDisposable
    {
        private SkinStoreV2 store;
        private readonly Dictionary<SkinV2BackgroundGradientConfig, Texture2D> gradients = new();

        internal Texture2D GetGradient(SkinV2BackgroundGradientConfig config)
        {
            if (!gradients.TryGetValue(config, out var texture))
            {
                texture = GradientTexture.Create(config.ToOptions(), 256, 256);
                gradients.Add(config, texture);
            }

            return texture;
        }

        internal void ClearGradients()
        {
            foreach (var texture in gradients.Values)
                texture?.Dispose();
            
            gradients.Clear();
        }

        public long Generation => store?.Generation ?? -1;

        public SkinV2Config Config => store?.Config ?? throw new ObjectDisposedException(nameof(SkinStoreV2Lease));

        internal SkinStoreV2Lease(SkinStoreV2 store) => this.store = store;

        public Texture2D LoadTexture(string relativePath, Texture2D fallback) =>
            store?.LoadTexture(relativePath, fallback) ?? fallback;

        public SkinV2AnimatedTexture LoadAnimatedTexture(string relativePath, Texture2D fallback) =>
            store?.LoadAnimatedTexture(relativePath, fallback) ?? SkinV2AnimatedTexture.FromSingleTexture(fallback);

        internal Texture2D LoadTextureFromBytes(string relativePath, byte[] bytes, Texture2D fallback) =>
            store?.LoadTextureFromBytes(relativePath, bytes, fallback) ?? fallback;

        internal void InvalidateTextureCache() => store?.InvalidateTextureCache();

        public void Dispose()
        {
            ClearGradients();
            var oldStore = Interlocked.Exchange(ref store, null);
            oldStore?.Release();
        }
    }
}
