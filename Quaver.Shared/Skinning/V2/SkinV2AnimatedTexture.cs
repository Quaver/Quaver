using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SkiaSharp;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Skinning.V2
{
    internal sealed class SkinV2DecodedAtlas
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] PixelsRgba { get; }

        public SkinV2DecodedAtlas(int width, int height, byte[] pixelsRgba)
        {
            Width = width;
            Height = height;
            PixelsRgba = pixelsRgba;
        }
    }

    internal readonly struct SkinV2DecodedFrame
    {
        public int AtlasIndex { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public double DurationMs { get; }

        public SkinV2DecodedFrame(int atlasIndex, int x, int y, int width, int height, double durationMs)
        {
            AtlasIndex = atlasIndex;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            DurationMs = durationMs;
        }
    }

    internal sealed class SkinV2DecodedImage
    {
        public int FrameWidth { get; }
        public int FrameHeight { get; }
        public int RepetitionCount { get; }
        public IReadOnlyList<SkinV2DecodedAtlas> Atlases { get; }
        public IReadOnlyList<SkinV2DecodedFrame> Frames { get; }
        public bool IsAnimated => Frames.Count > 1;

        public SkinV2DecodedImage(
            int frameWidth,
            int frameHeight,
            int repetitionCount,
            IReadOnlyList<SkinV2DecodedAtlas> atlases,
            IReadOnlyList<SkinV2DecodedFrame> frames)
        {
            FrameWidth = frameWidth;
            FrameHeight = frameHeight;
            RepetitionCount = repetitionCount;
            Atlases = atlases;
            Frames = frames;
        }
    }

    /// <summary>
    ///     Decodes static and animated WebP images via SkiaSharp into straight-alpha RGBA8888 atlas buffers
    ///     compatible with MonoGame's <see cref="BlendState.NonPremultiplied"/> pipeline.
    /// </summary>
    internal static class SkinV2ImageDecoder
    {
        public const int MaxAtlasDimension = 4096;
        public const int MaxAtlases = 2;
        public const int MaxFrames = 512;
        public const long MaxTotalPixels = 32L * 1024 * 1024;
        public const int CellPadding = 1;
        public const double DefaultFrameDurationMs = 100.0;

        public static bool IsWebpPath(string path) =>
            !string.IsNullOrWhiteSpace(path) &&
            string.Equals(Path.GetExtension(path), ".webp", StringComparison.OrdinalIgnoreCase);

        public static bool HasWebpHeader(byte[] bytes) =>
            bytes != null &&
            bytes.Length >= 12 &&
            bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' &&
            bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P';

        public static bool TryDecodeWebpFile(string path, bool firstFrameOnly,
            out SkinV2DecodedImage decoded, out string error)
        {
            decoded = null;
            error = null;

            try
            {
                var bytes = File.ReadAllBytes(path);
                return TryDecodeWebp(bytes, firstFrameOnly, out decoded, out error);
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        public static bool TryDecodeWebp(byte[] bytes, bool firstFrameOnly,
            out SkinV2DecodedImage decoded, out string error)
        {
            decoded = null;
            error = null;

            if (bytes == null || bytes.Length == 0)
            {
                error = "the WebP data is empty";
                return false;
            }

            try
            {
                using var data = SKData.CreateCopy(bytes);
                using var codec = SKCodec.Create(data);
                if (codec == null)
                {
                    error = "the file could not be decoded as WebP";
                    return false;
                }

                var width = codec.Info.Width;
                var height = codec.Info.Height;
                if (width <= 0 || height <= 0)
                {
                    error = "the image has invalid dimensions";
                    return false;
                }

                if (width > MaxAtlasDimension || height > MaxAtlasDimension)
                {
                    error = $"the image dimensions ({width}x{height}) exceed the {MaxAtlasDimension}x{MaxAtlasDimension} limit";
                    return false;
                }

                var frameCount = Math.Max(1, codec.FrameCount);
                if (firstFrameOnly || frameCount <= 1)
                    return TryDecodeFirstFrame(codec, width, height, out decoded, out error);

                if (frameCount > MaxFrames)
                {
                    error = $"the animation has {frameCount} frames (maximum supported is {MaxFrames})";
                    return false;
                }

                var frameInfos = codec.FrameInfo;
                if (frameInfos == null || frameInfos.Length < frameCount)
                {
                    frameInfos = new SKCodecFrameInfo[frameCount];
                    for (var i = 0; i < frameCount; i++)
                    {
                        if (!codec.GetFrameInfo(i, out frameInfos[i]))
                        {
                            error = $"failed to read metadata for frame {i}";
                            return false;
                        }
                    }
                }

                var repetitionCount = codec.RepetitionCount;
                return TryDecodeAnimatedFrames(codec, width, height, frameCount, frameInfos,
                    repetitionCount, out decoded, out error);
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        private static bool TryDecodeFirstFrame(SKCodec codec, int width, int height,
            out SkinV2DecodedImage decoded, out string error)
        {
            decoded = null;
            error = null;

            var alphaType = codec.Info.AlphaType == SKAlphaType.Opaque
                ? SKAlphaType.Opaque
                : SKAlphaType.Premul;
            var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, alphaType);
            var rowBytes = width * 4;
            var pixels = new byte[checked(rowBytes * height)];

            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                var result = codec.GetPixels(decodeInfo, handle.AddrOfPinnedObject(), rowBytes, new SKCodecOptions(0));
                if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                {
                    error = $"WebP decode failed ({result})";
                    return false;
                }
            }
            finally
            {
                handle.Free();
            }

            if (alphaType == SKAlphaType.Premul)
                UnpremultiplyRgba(pixels);

            var atlas = new SkinV2DecodedAtlas(width, height, pixels);
            var frame = new SkinV2DecodedFrame(0, 0, 0, width, height, DefaultFrameDurationMs);
            decoded = new SkinV2DecodedImage(width, height, 0, new[] { atlas }, new[] { frame });
            return true;
        }

        private static bool TryDecodeAnimatedFrames(
            SKCodec codec,
            int width,
            int height,
            int frameCount,
            SKCodecFrameInfo[] frameInfos,
            int repetitionCount,
            out SkinV2DecodedImage decoded,
            out string error)
        {
            decoded = null;
            error = null;

            var cellWidth = width + CellPadding * 2;
            var cellHeight = height + CellPadding * 2;
            if (cellWidth > MaxAtlasDimension || cellHeight > MaxAtlasDimension)
            {
                error = $"the padded frame dimensions ({cellWidth}x{cellHeight}) exceed the {MaxAtlasDimension}x{MaxAtlasDimension} atlas limit";
                return false;
            }

            var totalPixels = (long)cellWidth * cellHeight * frameCount;
            if (totalPixels > MaxTotalPixels)
            {
                error = $"the animation exceeds the decoded pixel budget ({frameCount} frames of {width}x{height})";
                return false;
            }

            var maxColumns = Math.Max(1, MaxAtlasDimension / cellWidth);
            var maxRowsPerAtlas = Math.Max(1, MaxAtlasDimension / cellHeight);
            var maxFramesPerAtlas = maxColumns * maxRowsPerAtlas;
            var atlasCount = (frameCount + maxFramesPerAtlas - 1) / maxFramesPerAtlas;
            if (atlasCount > MaxAtlases)
            {
                error = $"the animation requires {atlasCount} atlases (maximum supported is {MaxAtlases})";
                return false;
            }

            var atlases = new List<SkinV2DecodedAtlas>(atlasCount);
            var placements = new (int AtlasIndex, int CellX, int CellY)[frameCount];
            var remainingFrames = frameCount;
            var placementIndex = 0;

            for (var atlasIndex = 0; atlasIndex < atlasCount; atlasIndex++)
            {
                var framesInAtlas = Math.Min(remainingFrames, maxFramesPerAtlas);
                var columns = Math.Min(maxColumns, (int)Math.Ceiling(Math.Sqrt(framesInAtlas)));
                var rows = (framesInAtlas + columns - 1) / columns;

                // Keep atlas close to square while respecting the maximum atlas dimension.
                while (columns < maxColumns && (long)rows * cellHeight > MaxAtlasDimension)
                {
                    columns++;
                    rows = (framesInAtlas + columns - 1) / columns;
                }

                var atlasWidth = columns * cellWidth;
                var atlasHeight = rows * cellHeight;
                var atlasPixels = new byte[checked(atlasWidth * atlasHeight * 4)];
                atlases.Add(new SkinV2DecodedAtlas(atlasWidth, atlasHeight, atlasPixels));

                for (var localIndex = 0; localIndex < framesInAtlas; localIndex++)
                {
                    var col = localIndex % columns;
                    var row = localIndex / columns;
                    placements[placementIndex++] = (atlasIndex, col * cellWidth, row * cellHeight);
                }

                remainingFrames -= framesInAtlas;
            }

            // Track the last frame index that requires each prior frame so we only retain needed buffers.
            var lastNeededBy = new Dictionary<int, int>();
            for (var i = 0; i < frameCount; i++)
            {
                var required = frameInfos[i].RequiredFrame;
                if (required >= 0 && required < i)
                    lastNeededBy[required] = i;
            }

            var hasAlpha = codec.Info.AlphaType != SKAlphaType.Opaque;
            if (!hasAlpha)
            {
                for (var i = 0; i < frameCount; i++)
                {
                    if (frameInfos[i].AlphaType != SKAlphaType.Opaque)
                    {
                        hasAlpha = true;
                        break;
                    }
                }
            }

            var alphaType = hasAlpha ? SKAlphaType.Premul : SKAlphaType.Opaque;
            var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, alphaType);
            var rowBytes = width * 4;
            var frameBytesLength = checked(rowBytes * height);
            var workBuffer = new byte[frameBytesLength];
            var straightBuffer = alphaType == SKAlphaType.Premul ? new byte[frameBytesLength] : workBuffer;
            var savedPremulFrames = new Dictionary<int, byte[]>();
            var decodedFrames = new SkinV2DecodedFrame[frameCount];

            for (var i = 0; i < frameCount; i++)
            {
                var required = frameInfos[i].RequiredFrame;
                SKCodecOptions options;

                if (required >= 0 && required < i && savedPremulFrames.TryGetValue(required, out var priorBuffer))
                {
                    Buffer.BlockCopy(priorBuffer, 0, workBuffer, 0, frameBytesLength);
                    options = new SKCodecOptions(i, required);
                }
                else
                {
                    Array.Clear(workBuffer, 0, frameBytesLength);
                    options = new SKCodecOptions(i);
                }

                var handle = GCHandle.Alloc(workBuffer, GCHandleType.Pinned);
                try
                {
                    var result = codec.GetPixels(decodeInfo, handle.AddrOfPinnedObject(), rowBytes, options);
                    if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                    {
                        error = $"WebP decode failed at frame {i} ({result})";
                        return false;
                    }
                }
                finally
                {
                    handle.Free();
                }

                if (lastNeededBy.ContainsKey(i))
                {
                    var snapshot = new byte[frameBytesLength];
                    Buffer.BlockCopy(workBuffer, 0, snapshot, 0, frameBytesLength);
                    savedPremulFrames[i] = snapshot;
                }

                if (required >= 0 && lastNeededBy.TryGetValue(required, out var lastUser) && lastUser == i)
                    savedPremulFrames.Remove(required);

                if (alphaType == SKAlphaType.Premul)
                {
                    Buffer.BlockCopy(workBuffer, 0, straightBuffer, 0, frameBytesLength);
                    UnpremultiplyRgba(straightBuffer);
                }

                var (atlasIndex, cellX, cellY) = placements[i];
                var atlas = atlases[atlasIndex];
                var frameX = cellX + CellPadding;
                var frameY = cellY + CellPadding;
                CopyFrameToAtlasWithPadding(straightBuffer, width, height, atlas.PixelsRgba, atlas.Width, frameX, frameY);

                var durationMs = frameInfos[i].Duration > 0
                    ? frameInfos[i].Duration
                    : DefaultFrameDurationMs;
                decodedFrames[i] = new SkinV2DecodedFrame(atlasIndex, frameX, frameY, width, height, durationMs);
            }

            decoded = new SkinV2DecodedImage(width, height, repetitionCount, atlases, decodedFrames);
            return true;
        }

        internal static void UnpremultiplyRgba(byte[] rgba)
        {
            for (var i = 0; i < rgba.Length; i += 4)
            {
                var a = rgba[i + 3];
                if (a == 0)
                {
                    rgba[i] = 0;
                    rgba[i + 1] = 0;
                    rgba[i + 2] = 0;
                }
                else if (a < 255)
                {
                    var half = a / 2;
                    rgba[i] = (byte)Math.Min(255, (rgba[i] * 255 + half) / a);
                    rgba[i + 1] = (byte)Math.Min(255, (rgba[i + 1] * 255 + half) / a);
                    rgba[i + 2] = (byte)Math.Min(255, (rgba[i + 2] * 255 + half) / a);
                }
            }
        }

        private static void CopyFrameToAtlasWithPadding(
            byte[] source,
            int width,
            int height,
            byte[] atlas,
            int atlasWidth,
            int destX,
            int destY)
        {
            var srcRowBytes = width * 4;
            var atlasRowBytes = atlasWidth * 4;

            for (var y = 0; y < height; y++)
            {
                var srcOffset = y * srcRowBytes;
                var dstOffset = (destY + y) * atlasRowBytes + destX * 4;
                Buffer.BlockCopy(source, srcOffset, atlas, dstOffset, srcRowBytes);

                // Duplicate left and right edge pixels into the 1px gutter.
                Buffer.BlockCopy(source, srcOffset, atlas, dstOffset - 4, 4);
                Buffer.BlockCopy(source, srcOffset + srcRowBytes - 4, atlas, dstOffset + srcRowBytes, 4);
            }

            // Duplicate top and bottom edge rows (including corner pixels) into the 1px gutter.
            var firstRowDst = destY * atlasRowBytes + (destX - 1) * 4;
            var lastRowDst = (destY + height - 1) * atlasRowBytes + (destX - 1) * 4;
            var paddedRowBytes = (width + 2) * 4;
            Buffer.BlockCopy(atlas, firstRowDst, atlas, firstRowDst - atlasRowBytes, paddedRowBytes);
            Buffer.BlockCopy(atlas, lastRowDst, atlas, lastRowDst + atlasRowBytes, paddedRowBytes);
        }
    }

    /// <summary>
    ///     GPU-backed frame sequence owned by a <see cref="SkinStoreV2"/> generation.
    /// </summary>
    public sealed class SkinV2AnimatedTexture : IDisposable
    {
        private readonly bool ownsAtlases;
        private readonly object lifecycleSync = new();
        private int activeRefCount;
        private bool retired;
        private bool disposed;
        private Action<SkinV2AnimatedTexture> onRetiredDisposed;

        public IReadOnlyList<Texture2D> Atlases { get; }

        public IReadOnlyList<TextureRegion> Frames { get; }

        public IReadOnlyList<double> FrameDurationsMs { get; }

        public int FrameWidth { get; }

        public int FrameHeight { get; }

        public int RepetitionCount { get; }

        public bool IsAnimated => Frames.Count > 1;

        public TextureRegion FirstFrame => Frames[0];

        public Texture2D FirstAtlas => Atlases[0];

        private SkinV2AnimatedTexture(
            Texture2D[] atlases,
            TextureRegion[] frames,
            double[] frameDurationsMs,
            int frameWidth,
            int frameHeight,
            int repetitionCount,
            bool ownsAtlases)
        {
            Atlases = atlases;
            Frames = frames;
            FrameDurationsMs = frameDurationsMs;
            FrameWidth = frameWidth;
            FrameHeight = frameHeight;
            RepetitionCount = repetitionCount;
            this.ownsAtlases = ownsAtlases;
        }

        internal static SkinV2AnimatedTexture FromDecoded(GraphicsDevice graphicsDevice, SkinV2DecodedImage decoded)
        {
            var atlases = new Texture2D[decoded.Atlases.Count];
            try
            {
                for (var i = 0; i < decoded.Atlases.Count; i++)
                {
                    var atlasData = decoded.Atlases[i];
                    var texture = new Texture2D(graphicsDevice, atlasData.Width, atlasData.Height, false, SurfaceFormat.Color);
                    texture.SetData(atlasData.PixelsRgba);
                    atlases[i] = texture;
                }
            }
            catch
            {
                foreach (var texture in atlases)
                {
                    if (texture != null && !texture.IsDisposed)
                        texture.Dispose();
                }

                throw;
            }

            var frames = new TextureRegion[decoded.Frames.Count];
            var durations = new double[decoded.Frames.Count];
            for (var i = 0; i < decoded.Frames.Count; i++)
            {
                var frame = decoded.Frames[i];
                frames[i] = new TextureRegion(atlases[frame.AtlasIndex],
                    new Rectangle(frame.X, frame.Y, frame.Width, frame.Height));
                durations[i] = frame.DurationMs;
            }

            return new SkinV2AnimatedTexture(atlases, frames, durations,
                decoded.FrameWidth, decoded.FrameHeight, decoded.RepetitionCount, ownsAtlases: true);
        }

        internal static SkinV2AnimatedTexture FromSingleTexture(Texture2D texture)
        {
            var rect = new Rectangle(0, 0, Math.Max(1, texture.Width), Math.Max(1, texture.Height));
            return new SkinV2AnimatedTexture(
                new[] { texture },
                new[] { new TextureRegion(texture, rect) },
                new[] { SkinV2ImageDecoder.DefaultFrameDurationMs },
                rect.Width,
                rect.Height,
                repetitionCount: 0,
                ownsAtlases: false);
        }

        internal int ActiveRefCount
        {
            get
            {
                lock (lifecycleSync)
                    return activeRefCount;
            }
        }

        internal bool IsDisposed
        {
            get
            {
                lock (lifecycleSync)
                    return disposed;
            }
        }

        internal bool IsRetired
        {
            get
            {
                lock (lifecycleSync)
                    return retired;
            }
        }

        internal void AddRef()
        {
            if (!ownsAtlases)
                return;

            lock (lifecycleSync)
            {
                if (!disposed)
                    activeRefCount++;
            }
        }

        internal void Release()
        {
            if (!ownsAtlases)
                return;

            Action<SkinV2AnimatedTexture> callback = null;
            lock (lifecycleSync)
            {
                if (activeRefCount > 0)
                    activeRefCount--;

                if (!disposed && retired && activeRefCount == 0)
                {
                    DisposeLocked();
                    callback = onRetiredDisposed;
                    onRetiredDisposed = null;
                }
            }

            callback?.Invoke(this);
        }

        /// <summary>
        ///     Marks this sequence retired. Disposes immediately if no sprites currently reference it;
        ///     otherwise disposes when the last referencing sprite is destroyed.
        /// </summary>
        internal bool Retire(Action<SkinV2AnimatedTexture> onDisposed = null)
        {
            if (!ownsAtlases)
                return true;

            lock (lifecycleSync)
            {
                retired = true;
                if (disposed)
                    return true;

                if (activeRefCount == 0)
                {
                    DisposeLocked();
                    onRetiredDisposed = null;
                    return true;
                }

                onRetiredDisposed = onDisposed;
                return false;
            }
        }

        public void Dispose()
        {
            if (!ownsAtlases)
                return;

            lock (lifecycleSync)
            {
                onRetiredDisposed = null;
                DisposeLocked();
            }
        }

        private void DisposeLocked()
        {
            if (disposed)
                return;

            disposed = true;
            foreach (var atlas in Atlases)
            {
                if (atlas != null && !atlas.IsDisposed)
                    atlas.Dispose();
            }
        }
    }

    /// <summary>
    ///     A <see cref="Sprite"/> that advances through a <see cref="SkinV2AnimatedTexture"/> using time-based playback.
    /// </summary>
    internal sealed class SkinV2AnimatedSprite : Sprite
    {
        private bool released;

        public SkinV2AnimatedTexture Sequence { get; }

        public SkinV2AnimationPlayback Playback { get; } = new();

        public SkinV2AnimatedSprite(SkinV2AnimatedTexture sequence, SkinV2AnimationConfig animationConfig)
        {
            Sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
            Sequence.AddRef();
            Playback.Configure(sequence.FrameDurationsMs, sequence.RepetitionCount, animationConfig);
            Region = sequence.Frames[Playback.CurrentFrame];
        }

        public void ApplyAnimationConfig(SkinV2AnimationConfig animationConfig)
        {
            Playback.ApplyConfig(animationConfig);
            if (Sequence.Frames.Count > 0)
                Region = Sequence.Frames[Playback.CurrentFrame];
        }

        public override void Update(GameTime gameTime)
        {
            if (!Sequence.IsDisposed && Sequence.IsAnimated && gameTime != null &&
                Playback.Update(gameTime.ElapsedGameTime.TotalMilliseconds))
            {
                var nextRegion = Sequence.Frames[Playback.CurrentFrame];
                if (nextRegion.Texture != null && !nextRegion.Texture.IsDisposed)
                    Region = nextRegion;
            }

            base.Update(gameTime);
        }

        public override void Destroy()
        {
            if (!released)
            {
                released = true;
                Sequence.Release();
            }

            base.Destroy();
        }
    }
}
