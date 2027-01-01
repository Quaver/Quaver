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
        public const int MaxFrames = 10000;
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
            decoded = null!;
            error = null!;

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
            decoded = null!;
            error = null!;

            if (bytes == null || bytes.Length == 0)
            {
                error = "the WebP data is empty";
                return false;
            }

            try
            {
                using var data = SKData.CreateCopy(bytes);
                using var codec = SKCodec.Create(data);
                if (!TryValidateCodec(codec, out var width, out var height, out error))
                    return false;

                var frameCount = Math.Max(1, codec.FrameCount);
                if (firstFrameOnly || frameCount <= 1)
                    return TryDecodeFirstFrame(codec, width, height, out decoded, out error);

                if (!TryReadFrameMetadata(codec, frameCount, out var frameInfos, out error))
                    return false;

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

        public static bool TryLoadAnimatedWebpFile(
            string path,
            out SkinV2DecodedImage decoded,
            out SkinV2StreamingWebpSource streamingSource,
            out byte[] initialFramePixels,
            out string error)
        {
            decoded = null!;
            streamingSource = null!;
            initialFramePixels = null!;
            error = null!;

            SKData data = null!;
            SKCodec codec = null!;
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0)
                {
                    error = "the WebP data is empty";
                    return false;
                }

                data = SKData.CreateCopy(bytes);
                codec = SKCodec.Create(data);
                if (!TryValidateCodec(codec, out var width, out var height, out error))
                    return false;

                var frameCount = Math.Max(1, codec.FrameCount);
                if (frameCount <= 1)
                    return TryDecodeFirstFrame(codec, width, height, out decoded, out error);

                if (!TryReadFrameMetadata(codec, frameCount, out var frameInfos, out error))
                    return false;

                var repetitionCount = codec.RepetitionCount;
                if (ExceedsAtlasBudget(width, height, frameCount))
                {
                    var hasAlpha = HasAnyAlpha(codec, frameInfos);
                    if (!TryDecodeFrameZeroPixels(codec, width, height, hasAlpha, out initialFramePixels, out error))
                        return false;

                    streamingSource = new SkinV2StreamingWebpSource(
                        data, width, height, frameInfos, repetitionCount, hasAlpha);
                    // Ownership transferred to streamingSource.
                    data = null!;
                    return true;
                }

                return TryDecodeAnimatedFrames(codec, width, height, frameCount, frameInfos,
                    repetitionCount, out decoded, out error);
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
            finally
            {
                codec?.Dispose();
                data?.Dispose();
            }
        }

        private static bool TryValidateCodec(SKCodec codec, out int width, out int height, out string error)
        {
            width = 0;
            height = 0;
            error = null!;

            if (codec == null)
            {
                error = "the file could not be decoded as WebP";
                return false;
            }

            width = codec.Info.Width;
            height = codec.Info.Height;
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

            return true;
        }

        private static bool TryReadFrameMetadata(
            SKCodec codec,
            int frameCount,
            out SKCodecFrameInfo[] frameInfos,
            out string error)
        {
            frameInfos = null!;
            error = null!;

            if (frameCount > MaxFrames)
            {
                error = $"the animation has {frameCount} frames (maximum supported is {MaxFrames})";
                return false;
            }

            frameInfos = codec.FrameInfo;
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

            return true;
        }

        private static bool ExceedsAtlasBudget(int width, int height, int frameCount)
        {
            var cellWidth = width + CellPadding * 2;
            var cellHeight = height + CellPadding * 2;
            if (cellWidth > MaxAtlasDimension || cellHeight > MaxAtlasDimension)
                return true;

            var totalPixels = (long)cellWidth * cellHeight * frameCount;
            if (totalPixels > MaxTotalPixels)
                return true;

            var maxColumns = Math.Max(1, MaxAtlasDimension / cellWidth);
            var maxRowsPerAtlas = Math.Max(1, MaxAtlasDimension / cellHeight);
            var maxFramesPerAtlas = (long)maxColumns * maxRowsPerAtlas;
            var atlasCount = (frameCount + maxFramesPerAtlas - 1) / maxFramesPerAtlas;
            return atlasCount > MaxAtlases;
        }

        internal static bool HasAnyAlpha(SKCodec codec, SKCodecFrameInfo[] frameInfos)
        {
            if (codec.Info.AlphaType != SKAlphaType.Opaque)
                return true;

            for (var i = 0; i < frameInfos.Length; i++)
            {
                if (frameInfos[i].AlphaType != SKAlphaType.Opaque)
                    return true;
            }

            return false;
        }

        private static bool TryDecodeFrameZeroPixels(
            SKCodec codec,
            int width,
            int height,
            bool hasAlpha,
            out byte[] pixels,
            out string error)
        {
            pixels = null!;
            error = null!;

            var alphaType = hasAlpha ? SKAlphaType.Premul : SKAlphaType.Opaque;
            var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, alphaType);
            var rowBytes = width * 4;
            var buffer = new byte[checked(rowBytes * height)];

            var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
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

            if (hasAlpha)
                UnpremultiplyRgba(buffer);

            pixels = buffer;
            return true;
        }

        private static bool TryDecodeFirstFrame(SKCodec codec, int width, int height,
            out SkinV2DecodedImage decoded, out string error)
        {
            decoded = null!;
            var hasAlpha = codec.Info.AlphaType != SKAlphaType.Opaque;
            if (!TryDecodeFrameZeroPixels(codec, width, height, hasAlpha, out var pixels, out error))
                return false;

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
            decoded = null!;
            error = null!;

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
    ///     Shared immutable compressed WebP payload used to spawn independent streaming decoders
    ///     so multiple playback instances do not contend on a single decoder cursor or GPU texture.
    /// </summary>
    internal sealed class SkinV2StreamingWebpSource : IDisposable
    {
        private readonly object sync = new();
        private readonly SKCodecFrameInfo[] frameInfos;
        private SKData data;
        private int refCount = 1;
        private bool disposed;

        public int Width { get; }

        public int Height { get; }

        public int FrameCount => frameInfos.Length;

        public int RepetitionCount { get; }

        public double[] FrameDurationsMs { get; }

        public bool HasAlpha { get; }

        public SkinV2StreamingWebpSource(
            SKData data,
            int width,
            int height,
            SKCodecFrameInfo[] frameInfos,
            int repetitionCount,
            bool hasAlpha)
        {
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            this.frameInfos = frameInfos ?? throw new ArgumentNullException(nameof(frameInfos));
            Width = width;
            Height = height;
            RepetitionCount = repetitionCount;
            HasAlpha = hasAlpha;
            FrameDurationsMs = new double[frameInfos.Length];

            for (var i = 0; i < frameInfos.Length; i++)
            {
                FrameDurationsMs[i] = frameInfos[i].Duration > 0
                    ? frameInfos[i].Duration
                    : SkinV2ImageDecoder.DefaultFrameDurationMs;
            }
        }

        public SkinV2StreamingWebpDecoder CreateDecoder()
        {
            SKData retainedData;
            lock (sync)
            {
                if (disposed || data == null)
                    return null!;

                refCount++;
                retainedData = data;
            }

            SKCodec codec = null!;
            try
            {
                codec = SKCodec.Create(retainedData);
                if (codec == null)
                {
                    Release();
                    return null!;
                }

                return new SkinV2StreamingWebpDecoder(
                    this, codec, Width, Height, frameInfos, RepetitionCount, HasAlpha, FrameDurationsMs);
            }
            catch
            {
                codec?.Dispose();
                Release();
                throw;
            }
        }

        public void Release()
        {
            SKData toDispose = null!;
            lock (sync)
            {
                if (refCount > 0)
                    refCount--;

                if (!disposed && refCount == 0)
                {
                    disposed = true;
                    toDispose = data;
                    data = null!;
                }
            }

            toDispose?.Dispose();
        }

        public void Dispose() => Release();
    }

    /// <summary>
    ///     Streams animated WebP frames on demand from an <see cref="SKCodec"/> with bounded
    ///     dependency checkpoints so reverse and ping-pong playback avoid O(N²) chain rebuilds.
    /// </summary>
    internal sealed class SkinV2StreamingWebpDecoder : IDisposable
    {
        public const long MaxCheckpointBudgetBytes = 64L * 1024 * 1024;
        public const int MaxCheckpoints = 64;

        private readonly SKCodecFrameInfo[] frameInfos;
        private readonly SKImageInfo decodeInfo;
        private readonly int rowBytes;
        private readonly byte[] workBuffer;
        private readonly byte[] straightBuffer;
        private readonly bool hasAlpha;
        private readonly bool[] isCheckpointFrame;
        private readonly Dictionary<int, byte[]> checkpoints = new();
        private readonly List<int> decodeChain = new();
        private SkinV2StreamingWebpSource sharedSource;
        private SKData ownedData;
        private SKCodec codec;
        private int decodedFrameIndex = -1;
        private bool disposed;

        public int Width { get; }

        public int Height { get; }

        public int FrameCount { get; }

        public int RepetitionCount { get; }

        public double[] FrameDurationsMs { get; }

        public byte[] CurrentFramePixels => hasAlpha ? straightBuffer : workBuffer;

        public string LastError { get; private set; } = null!;

        internal int CheckpointCount => checkpoints.Count;

        public SkinV2StreamingWebpDecoder(
            SKData data,
            SKCodec codec,
            int width,
            int height,
            SKCodecFrameInfo[] frameInfos,
            int repetitionCount)
            : this(
                ownedData: data ?? throw new ArgumentNullException(nameof(data)),
                sharedSource: null!,
                codec: codec ?? throw new ArgumentNullException(nameof(codec)),
                width: width,
                height: height,
                frameInfos: frameInfos,
                repetitionCount: repetitionCount,
                hasAlpha: SkinV2ImageDecoder.HasAnyAlpha(codec, frameInfos),
                frameDurationsMs: null!)
        {
        }

        internal SkinV2StreamingWebpDecoder(
            SkinV2StreamingWebpSource sharedSource,
            SKCodec codec,
            int width,
            int height,
            SKCodecFrameInfo[] frameInfos,
            int repetitionCount,
            bool hasAlpha,
            double[] frameDurationsMs)
            : this(
                ownedData: null!,
                sharedSource: sharedSource ?? throw new ArgumentNullException(nameof(sharedSource)),
                codec: codec ?? throw new ArgumentNullException(nameof(codec)),
                width: width,
                height: height,
                frameInfos: frameInfos,
                repetitionCount: repetitionCount,
                hasAlpha: hasAlpha,
                frameDurationsMs: frameDurationsMs)
        {
        }

        private SkinV2StreamingWebpDecoder(
            SKData ownedData,
            SkinV2StreamingWebpSource sharedSource,
            SKCodec codec,
            int width,
            int height,
            SKCodecFrameInfo[] frameInfos,
            int repetitionCount,
            bool hasAlpha,
            double[] frameDurationsMs)
        {
            this.ownedData = ownedData;
            this.sharedSource = sharedSource;
            this.codec = codec;
            Width = width;
            Height = height;
            FrameCount = frameInfos.Length;
            RepetitionCount = repetitionCount;
            this.frameInfos = frameInfos;
            this.hasAlpha = hasAlpha;

            if (frameDurationsMs != null)
            {
                FrameDurationsMs = frameDurationsMs;
            }
            else
            {
                FrameDurationsMs = new double[FrameCount];
                for (var i = 0; i < FrameCount; i++)
                {
                    FrameDurationsMs[i] = frameInfos[i].Duration > 0
                        ? frameInfos[i].Duration
                        : SkinV2ImageDecoder.DefaultFrameDurationMs;
                }
            }

            var alphaType = hasAlpha ? SKAlphaType.Premul : SKAlphaType.Opaque;
            decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, alphaType);
            rowBytes = width * 4;
            var frameBytesLength = checked(rowBytes * height);
            workBuffer = new byte[frameBytesLength];
            straightBuffer = hasAlpha ? new byte[frameBytesLength] : workBuffer;
            isCheckpointFrame = BuildCheckpointPlan(frameInfos, frameBytesLength);
        }

        private static bool[] BuildCheckpointPlan(SKCodecFrameInfo[] frameInfos, int frameBytesLength)
        {
            if (frameInfos.Length <= 2 || frameBytesLength <= 0)
                return null!;

            var maxCheckpoints = (int)Math.Min(MaxCheckpoints, MaxCheckpointBudgetBytes / frameBytesLength);
            if (maxCheckpoints <= 0)
                return null!;

            var requiredByLater = new bool[frameInfos.Length];
            for (var i = 0; i < frameInfos.Length; i++)
            {
                var required = frameInfos[i].RequiredFrame;
                if (required >= 0 && required < i)
                    requiredByLater[required] = true;
            }

            // ceil(FrameCount / maxCheckpoints) guarantees at most maxCheckpoints marked indices.
            var interval = Math.Max(1, (frameInfos.Length + maxCheckpoints - 1) / maxCheckpoints);
            var plan = new bool[frameInfos.Length];
            var any = false;
            for (var i = 0; i < frameInfos.Length; i += interval)
            {
                if (requiredByLater[i])
                {
                    plan[i] = true;
                    any = true;
                }
            }

            return any ? plan : null!;
        }

        public bool TryDecodeFrame(int targetFrame, out byte[] pixels)
        {
            pixels = null!;
            if (disposed || codec == null || targetFrame < 0 || targetFrame >= FrameCount)
                return false;

            if (targetFrame == decodedFrameIndex)
            {
                pixels = CurrentFramePixels;
                return true;
            }

            if (checkpoints.TryGetValue(targetFrame, out var exactCheckpoint))
            {
                Buffer.BlockCopy(exactCheckpoint, 0, workBuffer, 0, workBuffer.Length);
                decodedFrameIndex = targetFrame;
                if (hasAlpha)
                {
                    Buffer.BlockCopy(workBuffer, 0, straightBuffer, 0, workBuffer.Length);
                    SkinV2ImageDecoder.UnpremultiplyRgba(straightBuffer);
                }

                LastError = null!;
                pixels = CurrentFramePixels;
                return true;
            }

            decodeChain.Clear();
            var cursor = targetFrame;
            byte[] restoreCheckpoint = null!;
            var restoreFrameIndex = -1;

            while (cursor >= 0)
            {
                if (cursor == decodedFrameIndex)
                    break;

                if (checkpoints.TryGetValue(cursor, out var checkpoint))
                {
                    restoreCheckpoint = checkpoint;
                    restoreFrameIndex = cursor;
                    break;
                }

                decodeChain.Add(cursor);
                var required = frameInfos[cursor].RequiredFrame;
                if (required < 0 || required >= cursor)
                    break;

                cursor = required;
            }

            if (restoreCheckpoint != null)
            {
                Buffer.BlockCopy(restoreCheckpoint, 0, workBuffer, 0, workBuffer.Length);
                decodedFrameIndex = restoreFrameIndex;
            }

            var handle = GCHandle.Alloc(workBuffer, GCHandleType.Pinned);
            try
            {
                var bufferPtr = handle.AddrOfPinnedObject();
                for (var idx = decodeChain.Count - 1; idx >= 0; idx--)
                {
                    var frameIndex = decodeChain[idx];
                    var required = frameInfos[frameIndex].RequiredFrame;
                    SKCodecOptions options;

                    if (required >= 0 && required < frameIndex && required == decodedFrameIndex)
                    {
                        options = new SKCodecOptions(frameIndex, required);
                    }
                    else
                    {
                        Array.Clear(workBuffer, 0, workBuffer.Length);
                        options = new SKCodecOptions(frameIndex);
                    }

                    var result = codec.GetPixels(decodeInfo, bufferPtr, rowBytes, options);
                    if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                    {
                        decodedFrameIndex = -1;
                        LastError = $"WebP decode failed at frame {frameIndex} ({result})";
                        return false;
                    }

                    decodedFrameIndex = frameIndex;
                    MaybeSaveCheckpoint(frameIndex);
                }
            }
            catch (Exception e)
            {
                decodedFrameIndex = -1;
                LastError = e.Message;
                return false;
            }
            finally
            {
                handle.Free();
            }

            if (hasAlpha)
            {
                Buffer.BlockCopy(workBuffer, 0, straightBuffer, 0, workBuffer.Length);
                SkinV2ImageDecoder.UnpremultiplyRgba(straightBuffer);
            }

            LastError = null!;
            pixels = CurrentFramePixels;
            return true;
        }

        private void MaybeSaveCheckpoint(int frameIndex)
        {
            if (isCheckpointFrame == null || !isCheckpointFrame[frameIndex] || checkpoints.ContainsKey(frameIndex))
                return;

            var snapshot = new byte[workBuffer.Length];
            Buffer.BlockCopy(workBuffer, 0, snapshot, 0, workBuffer.Length);
            checkpoints[frameIndex] = snapshot;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            checkpoints.Clear();
            codec?.Dispose();
            codec = null!;
            ownedData?.Dispose();
            ownedData = null!;
            sharedSource?.Release();
            sharedSource = null!;
        }
    }

    /// <summary>
    ///     Per-playback-instance streaming decoder and independent GPU output texture so multiple
    ///     sprites or backgrounds using the same streaming WebP never overwrite each other.
    /// </summary>
    internal sealed class SkinV2StreamingPlayback : IDisposable
    {
        private readonly GraphicsDevice graphicsDevice;
        private readonly object sync = new();
        private SkinV2StreamingWebpDecoder decoder;
        private Texture2D texture = null!;
        private TextureRegion region;
        private int uploadedFrameIndex = -1;
        private bool disposed;

        public Texture2D Texture
        {
            get
            {
                lock (sync)
                    return texture;
            }
        }

        public SkinV2StreamingPlayback(GraphicsDevice graphicsDevice, SkinV2StreamingWebpDecoder decoder)
        {
            this.graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
            this.decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        }

        public bool TryGetFrame(int frameIndex, out TextureRegion frameRegion)
        {
            frameRegion = default;
            lock (sync)
            {
                if (disposed || decoder == null || frameIndex < 0 || frameIndex >= decoder.FrameCount)
                    return false;

                if (frameIndex == uploadedFrameIndex && texture != null && !texture.IsDisposed)
                {
                    frameRegion = region;
                    return true;
                }

                if (!decoder.TryDecodeFrame(frameIndex, out var pixels))
                    return false;

                if (texture == null || texture.IsDisposed)
                {
                    var created = new Texture2D(graphicsDevice, decoder.Width, decoder.Height, false, SurfaceFormat.Color);
                    try
                    {
                        created.SetData(pixels);
                    }
                    catch
                    {
                        created.Dispose();
                        throw;
                    }

                    texture = created;
                    region = new TextureRegion(texture, new Rectangle(0, 0, decoder.Width, decoder.Height));
                }
                else
                {
                    texture.SetData(pixels);
                }

                uploadedFrameIndex = frameIndex;
                frameRegion = region;
                return true;
            }
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (disposed)
                    return;

                disposed = true;
                decoder?.Dispose();
                decoder = null!;
                if (texture != null && !texture.IsDisposed)
                    texture.Dispose();
                texture = null!;
            }
        }
    }

    /// <summary>
    ///     GPU-backed frame sequence owned by a <see cref="SkinStoreV2"/> generation.
    /// </summary>
    public sealed class SkinV2AnimatedTexture : IDisposable
    {
        private readonly bool ownsAtlases;
        private readonly object lifecycleSync = new();
        private readonly GraphicsDevice graphicsDevice;
        private SkinV2StreamingWebpSource streamingSource;
        private int activeRefCount;
        private bool retired;
        private bool disposed;
        private Action<SkinV2AnimatedTexture> onRetiredDisposed = null!;

        public IReadOnlyList<Texture2D> Atlases { get; }

        public IReadOnlyList<TextureRegion> Frames { get; }

        public IReadOnlyList<double> FrameDurationsMs { get; }

        public int FrameWidth { get; }

        public int FrameHeight { get; }

        public int RepetitionCount { get; }

        public bool IsAnimated => Frames.Count > 1;

        public bool IsStreaming => streamingSource != null;

        public TextureRegion FirstFrame => Frames[0];

        public Texture2D FirstAtlas => Atlases[0];

        private SkinV2AnimatedTexture(
            Texture2D[] atlases,
            TextureRegion[] frames,
            double[] frameDurationsMs,
            int frameWidth,
            int frameHeight,
            int repetitionCount,
            bool ownsAtlases,
            GraphicsDevice graphicsDevice = null!,
            SkinV2StreamingWebpSource streamingSource = null!)
        {
            Atlases = atlases;
            Frames = frames;
            FrameDurationsMs = frameDurationsMs;
            FrameWidth = frameWidth;
            FrameHeight = frameHeight;
            RepetitionCount = repetitionCount;
            this.ownsAtlases = ownsAtlases;
            this.graphicsDevice = graphicsDevice;
            this.streamingSource = streamingSource;
        }

        internal static SkinV2AnimatedTexture FromStreaming(
            GraphicsDevice graphicsDevice,
            SkinV2StreamingWebpSource streamingSource,
            byte[] initialFramePixels)
        {
            if (graphicsDevice == null)
                throw new ArgumentNullException(nameof(graphicsDevice));
            if (streamingSource == null)
                throw new ArgumentNullException(nameof(streamingSource));
            if (initialFramePixels == null)
                throw new ArgumentNullException(nameof(initialFramePixels));

            Texture2D texture = null!;
            try
            {
                texture = new Texture2D(
                    graphicsDevice, streamingSource.Width, streamingSource.Height, false, SurfaceFormat.Color);
                texture.SetData(initialFramePixels);
            }
            catch
            {
                if (texture != null && !texture.IsDisposed)
                    texture.Dispose();
                streamingSource.Dispose();
                throw;
            }

            var region = new TextureRegion(texture, new Rectangle(0, 0, streamingSource.Width, streamingSource.Height));
            var frames = new TextureRegion[streamingSource.FrameCount];
            for (var i = 0; i < frames.Length; i++)
                frames[i] = region;

            return new SkinV2AnimatedTexture(
                new[] { texture },
                frames,
                streamingSource.FrameDurationsMs,
                streamingSource.Width,
                streamingSource.Height,
                streamingSource.RepetitionCount,
                ownsAtlases: true,
                graphicsDevice: graphicsDevice,
                streamingSource: streamingSource);
        }

        internal SkinV2StreamingPlayback CreateStreamingPlayback()
        {
            SkinV2StreamingWebpDecoder decoder;
            GraphicsDevice device;
            lock (lifecycleSync)
            {
                if (disposed || streamingSource == null || graphicsDevice == null)
                    return null!;

                decoder = streamingSource.CreateDecoder();
                if (decoder == null)
                    return null!;

                device = graphicsDevice;
            }

            return new SkinV2StreamingPlayback(device, decoder);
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
            if (texture == null)
                throw new ArgumentNullException(nameof(texture));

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

            Action<SkinV2AnimatedTexture> callback = null!;
            lock (lifecycleSync)
            {
                if (activeRefCount > 0)
                    activeRefCount--;

                if (!disposed && retired && activeRefCount == 0)
                {
                    DisposeLocked();
                    callback = onRetiredDisposed;
                    onRetiredDisposed = null!;
                }
            }

            callback?.Invoke(this);
        }

        /// <summary>
        ///     Marks this sequence retired. Disposes immediately if no sprites currently reference it;
        ///     otherwise disposes when the last referencing sprite is destroyed.
        /// </summary>
        internal bool Retire(Action<SkinV2AnimatedTexture> onDisposed = null!)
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
                    onRetiredDisposed = null!;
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
                onRetiredDisposed = null!;
                DisposeLocked();
            }
        }

        private void DisposeLocked()
        {
            if (disposed)
                return;

            disposed = true;
            streamingSource?.Release();
            streamingSource = null!;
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
        private SkinV2StreamingPlayback streamingPlayback;
        private bool released;

        public SkinV2AnimatedTexture Sequence { get; }

        public SkinV2AnimationPlayback Playback { get; } = new();

        public SkinV2AnimatedSprite(SkinV2AnimatedTexture sequence, SkinV2AnimationConfig animationConfig)
        {
            Sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
            Sequence.AddRef();
            streamingPlayback = Sequence.CreateStreamingPlayback();
            Playback.Configure(sequence.FrameDurationsMs, sequence.RepetitionCount, animationConfig);
            ApplyCurrentFrame();
        }

        private void ApplyCurrentFrame()
        {
            if (Sequence.IsDisposed || Sequence.Frames.Count == 0)
                return;

            if (streamingPlayback != null)
            {
                if (streamingPlayback.TryGetFrame(Playback.CurrentFrame, out var streamedRegion) &&
                    streamedRegion.Texture != null && !streamedRegion.Texture.IsDisposed)
                {
                    Region = streamedRegion;
                }
                else if (Image == null)
                {
                    var fallbackRegion = Sequence.Frames[Playback.CurrentFrame];
                    if (fallbackRegion.Texture != null && !fallbackRegion.Texture.IsDisposed)
                        Region = fallbackRegion;
                }

                return;
            }

            var nextRegion = Sequence.Frames[Playback.CurrentFrame];
            if (nextRegion.Texture != null && !nextRegion.Texture.IsDisposed)
                Region = nextRegion;
        }

        public void ApplyAnimationConfig(SkinV2AnimationConfig animationConfig)
        {
            Playback.ApplyConfig(animationConfig);
            ApplyCurrentFrame();
        }

        public override void Update(GameTime gameTime)
        {
            if (!Sequence.IsDisposed && Sequence.IsAnimated && gameTime != null &&
                Playback.Update(gameTime.ElapsedGameTime.TotalMilliseconds))
            {
                ApplyCurrentFrame();
            }

            base.Update(gameTime);
        }

        public override void Destroy()
        {
            if (!released)
            {
                released = true;
                streamingPlayback?.Dispose();
                streamingPlayback = null!;
                Sequence.Release();
            }

            base.Destroy();
        }
    }
}
