using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        private readonly record struct CachedFileStamp(long Length, long LastWriteTicksUtc);

        private readonly object sync = new object();
        private readonly Dictionary<string, Texture2D> textures =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Texture2D> staleTextures = new HashSet<Texture2D>();
        private readonly HashSet<string> knownStaticWebps =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, (SkinV2AnimatedTexture Sequence, CachedFileStamp Stamp)> animatedImages =
            new Dictionary<string, (SkinV2AnimatedTexture, CachedFileStamp)>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<SkinV2AnimatedTexture> staleAnimatedImages = new HashSet<SkinV2AnimatedTexture>();
        private readonly HashSet<string> reportedAssetWarnings =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> warnings = new List<string>();
        private bool hasCustomElementLoadFailure;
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

            foreach (var warning in Source.Warnings)
            {
                var message = $"Skin V2 ({ConfigPath}): {warning}";
                warnings.Add(message);
                Logger.Warning(message, LogType.Runtime);
                if (IsCustomElementsLoadFailure(warning))
                    hasCustomElementLoadFailure = true;
            }

            SanitizeCustomElements(Config, logWarnings: true);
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
            TrySaveEditableConfig(Config, out errors);

        /// <summary>
        ///     Returns a detached configuration suitable for an in-game editing session.
        /// </summary>
        public SkinV2Config CreateEditableSnapshot()
        {
            var snapshot = Source.GetSnapshot();
            SanitizeCustomElements(snapshot, logWarnings: false);
            return snapshot;
        }

        private static bool IsCustomElementsLoadFailure(string warning) =>
            !string.IsNullOrWhiteSpace(warning) &&
            warning.Contains(".CustomElements", StringComparison.OrdinalIgnoreCase) &&
            warning.Contains("was ignored", StringComparison.OrdinalIgnoreCase);

        private void SanitizeCustomElements(SkinV2Config config, bool logWarnings)
        {
            if (config?.Screens == null)
                return;

            var localWarnings = logWarnings ? new List<string>() : null;
            SkinV2CustomElements.Sanitize(config.Screens.Main?.CustomElements, "Screens.Main.CustomElements", localWarnings);
            SkinV2CustomElements.Sanitize(config.Screens.Selection?.CustomElements, "Screens.Selection.CustomElements", localWarnings);
            SkinV2CustomElements.Sanitize(config.Screens.Downloading?.CustomElements, "Screens.Downloading.CustomElements", localWarnings);
            SkinV2CustomElements.Sanitize(config.Screens.MultiplayerLobby?.CustomElements, "Screens.MultiplayerLobby.CustomElements", localWarnings);
            SkinV2CustomElements.Sanitize(config.Screens.Importing?.CustomElements, "Screens.Importing.CustomElements", localWarnings);

            if (localWarnings == null || localWarnings.Count == 0)
                return;

            lock (sync)
            {
                foreach (var warning in localWarnings)
                {
                    var message = $"Skin V2 ({ConfigPath}): {warning}";
                    warnings.Add(message);
                    Logger.Warning(message, LogType.Runtime);
                }
            }
        }

        /// <summary>
        ///     Validates and writes an edited snapshot using the restricted Skin V2 YAML contract.
        /// </summary>
        public bool TrySaveEditableConfig(SkinV2Config editedConfig, out IReadOnlyList<string> errors)
        {
            if (hasCustomElementLoadFailure)
            {
                errors = new[]
                {
                    "Custom elements could not be loaded from skin.yml. Fix or remove the malformed CustomElements entry before saving to avoid erasing existing images."
                };
                return false;
            }

            if (editedConfig?.Screens != null)
            {
                var validationErrors = new List<string>();
                ValidateCustomElements((editedConfig.Screens.Main?.CustomElements)!, "Screens.Main.CustomElements", validationErrors);
                ValidateCustomElements((editedConfig.Screens.Selection?.CustomElements)!, "Screens.Selection.CustomElements", validationErrors);
                ValidateCustomElements((editedConfig.Screens.Downloading?.CustomElements)!, "Screens.Downloading.CustomElements", validationErrors);
                ValidateCustomElements((editedConfig.Screens.MultiplayerLobby?.CustomElements)!, "Screens.MultiplayerLobby.CustomElements", validationErrors);
                ValidateCustomElements((editedConfig.Screens.Importing?.CustomElements)!, "Screens.Importing.CustomElements", validationErrors);
                if (validationErrors.Count > 0)
                {
                    errors = validationErrors.AsReadOnly();
                    return false;
                }
            }

            return Source.TrySaveMain(editedConfig!, out errors);
        }

        private static void ValidateCustomElements(
            IReadOnlyList<SkinV2CustomImageConfig> elements, string path, ICollection<string> errors)
        {
            if (elements == null)
                return;

            var validator = new SkinV2CustomImagesAttribute();
            if (!validator.IsValid(elements))
                errors.Add($"Invalid configuration value '{path}': {validator.FormatErrorMessage(path)}");
        }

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

        internal SkinV2AnimatedTexture? LoadAnimatedTexture(string relativePath, Texture2D? fallback)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return WrapFallbackTexture(fallback);

            if (!TryResolveTexturePath(relativePath, out var fullPath, out var reason))
            {
                WarnAndFallback(relativePath, reason, fallback!);
                return WrapFallbackTexture(fallback);
            }

            if (!SkinV2ImageDecoder.IsWebpPath(fullPath))
                return WrapFallbackTexture(LoadTexture(relativePath, fallback!));

            lock (sync)
            {
                if (disposed)
                    return WrapFallbackTexture(fallback);

                if (animatedImages.TryGetValue(fullPath, out var cachedAnimated) && !cachedAnimated.Sequence.IsDisposed)
                    return cachedAnimated.Sequence;

                // Only reuse the textures cache for WebP files already confirmed to be single-frame;
                // a frame-0 thumbnail loaded by LoadTexture/LoadTextureFromBytes must not block animation decoding.
                if (knownStaticWebps.Contains(fullPath) &&
                    textures.TryGetValue(fullPath, out var cachedStatic) &&
                    !cachedStatic.IsDisposed)
                {
                    return SkinV2AnimatedTexture.FromSingleTexture(cachedStatic);
                }
            }

            if (!File.Exists(fullPath))
            {
                WarnAndFallback(relativePath, "the file does not exist", fallback!);
                return WrapFallbackTexture(fallback);
            }

            try
            {
                TryGetFileStamp(fullPath, out var stamp);
                if (!SkinV2ImageDecoder.TryLoadAnimatedWebpFile(fullPath, out var decoded, out var streamingSource, out var initialFramePixels, out var error))
                {
                    WarnAndFallback(relativePath, error, fallback!);
                    return WrapFallbackTexture(fallback);
                }

                if (streamingSource != null)
                {
                    var streamed = SkinV2AnimatedTexture.FromStreaming(
                        GameBase.Game.GraphicsDevice, streamingSource, initialFramePixels);
                    return CacheAnimatedTexture(fullPath, streamed, stamp, fallback);
                }

                if (!decoded.IsAnimated)
                {
                    var texture = CreateTextureFromDecodedAtlas(decoded.Atlases[0]);
                    var cached = CacheTexture(fullPath, texture, fallback!);
                    lock (sync)
                    {
                        if (!disposed)
                            knownStaticWebps.Add(fullPath);
                    }

                    return WrapFallbackTexture(cached);
                }

                var animated = SkinV2AnimatedTexture.FromDecoded(GameBase.Game.GraphicsDevice, decoded);
                return CacheAnimatedTexture(fullPath, animated, stamp, fallback);
            }
            catch (Exception e)
            {
                WarnAndFallback(relativePath, e.Message, fallback!);
                return WrapFallbackTexture(fallback);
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
            var retiredNow = new List<SkinV2AnimatedTexture>();
            lock (sync)
            {
                if (disposed)
                    return;

                foreach (var texture in textures.Values)
                    RetainStaleTexture(texture);
                textures.Clear();
                knownStaticWebps.Clear();

                foreach (var pair in animatedImages.ToArray())
                {
                    // Keep animated sequences whose underlying file has not changed to avoid redundant
                    // multi-megabyte GPU re-uploads on asset refreshes.
                    if (TryGetFileStamp(pair.Key, out var currentStamp) && currentStamp == pair.Value.Stamp)
                        continue;

                    animatedImages.Remove(pair.Key);
                    if (pair.Value.Sequence != null)
                        retiredNow.Add(pair.Value.Sequence);
                }
            }

            foreach (var sequence in retiredNow)
            {
                if (!sequence.Retire(RemoveStaleAnimatedImage))
                {
                    lock (sync)
                    {
                        if (disposed)
                            sequence.Dispose();
                        else if (!sequence.IsDisposed)
                            staleAnimatedImages.Add(sequence);
                    }
                }
            }
        }

        private void RemoveStaleAnimatedImage(SkinV2AnimatedTexture sequence)
        {
            lock (sync)
                staleAnimatedImages.Remove(sequence);
        }

        private static bool TryGetFileStamp(string fullPath, out CachedFileStamp stamp)
        {
            try
            {
                var info = new FileInfo(fullPath);
                if (!info.Exists)
                {
                    stamp = default;
                    return false;
                }

                stamp = new CachedFileStamp(info.Length, info.LastWriteTimeUtc.Ticks);
                return true;
            }
            catch (Exception)
            {
                stamp = default;
                return false;
            }
        }

        private static Texture2D CreateTextureFromDecodedAtlas(SkinV2DecodedAtlas atlas)
        {
            var texture = new Texture2D(GameBase.Game.GraphicsDevice, atlas.Width, atlas.Height, false, SurfaceFormat.Color);
            texture.SetData(atlas.PixelsRgba);
            return texture;
        }

        private static SkinV2AnimatedTexture? WrapFallbackTexture(Texture2D? fallback) =>
            fallback != null ? SkinV2AnimatedTexture.FromSingleTexture(fallback) : null;

        private SkinV2AnimatedTexture? CacheAnimatedTexture(
            string fullPath, SkinV2AnimatedTexture animated, CachedFileStamp stamp, Texture2D? fallback)
        {
            lock (sync)
            {
                if (disposed)
                {
                    animated.Dispose();
                    return WrapFallbackTexture(fallback);
                }

                if (animatedImages.TryGetValue(fullPath, out var cached) && !cached.Sequence.IsDisposed)
                {
                    animated.Dispose();
                    return cached.Sequence;
                }

                animatedImages[fullPath] = (animated, stamp);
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
            fullPath = null!;
            reason = null!;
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

            foreach (var entry in animatedImages.Values)
                entry.Sequence?.Dispose();

            foreach (var animated in staleAnimatedImages.ToArray())
                animated?.Dispose();

            textures.Clear();
            staleTextures.Clear();
            knownStaticWebps.Clear();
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

        public SkinV2AnimatedTexture? LoadAnimatedTexture(string relativePath, Texture2D? fallback) =>
            store != null
                ? store.LoadAnimatedTexture(relativePath, fallback)
                : (fallback != null ? SkinV2AnimatedTexture.FromSingleTexture(fallback) : null);

        internal Texture2D LoadTextureFromBytes(string relativePath, byte[] bytes, Texture2D fallback) =>
            store?.LoadTextureFromBytes(relativePath, bytes, fallback) ?? fallback;

        internal void InvalidateTextureCache() => store?.InvalidateTextureCache();

        public void Dispose()
        {
            ClearGradients();
            var oldStore = Interlocked.Exchange(ref store, null!);
            oldStore?.Release();
        }
    }
}
