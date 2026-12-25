using System;
using System.Buffers.Binary;
using System.IO;
using ManagedBass;

namespace Quaver.Shared.Gameplay.Clocks.Audio;

/// <summary>
///     Presents a seekable 16-bit PCM WAV to BASS. Only the header and one block of
///     decoded data are resident. The native file callbacks run on BASS threads.
/// </summary>
internal sealed class PaddedWaveStream : IDisposable
{
    private readonly byte[] header = new byte[44];
    private readonly byte[] block = new byte[65536];
    private readonly int frameSize;
    private readonly int decoder;
    private readonly long sourceStart;
    private readonly long sourceEnd;
    private readonly long fileLength;
    private readonly FileProcedures procedures;
    private long position;
    private long blockStart;
    private int blockLength;
    private int disposed;

    public int Stream { get; }
    public int Frequency { get; }
    public double PrefixMs { get; }
    public double SongLengthMs { get; }
    public double EndTimeMs { get; }

    public PaddedWaveStream(string path, double prefixMs, double suffixMs)
    {
        if (!double.IsFinite(prefixMs) || prefixMs < 0)
            throw new ArgumentOutOfRangeException(nameof(prefixMs));
        if (!double.IsFinite(suffixMs) || suffixMs < 0)
            throw new ArgumentOutOfRangeException(nameof(suffixMs));

        decoder = Bass.CreateStream(path, Flags: BassFlags.Decode | BassFlags.Prescan);
        if (decoder == 0)
            throw new IOException($"Cannot open audio source: {Bass.LastError}");

        try
        {
            var info = Bass.ChannelGetInfo(decoder);
            Frequency = info.Frequency;
            frameSize = info.Channels * sizeof(short);
            var length = Bass.ChannelGetLength(decoder);
            if (Frequency <= 0 || info.Channels is < 1 or > 2 || length < 0 || length % frameSize != 0)
                throw new NotSupportedException("Expected a seekable mono or stereo PCM decoder.");

            sourceStart = checked(header.Length + PaddingBytes(prefixMs));
            sourceEnd = checked(sourceStart + length);
            fileLength = checked(sourceEnd + PaddingBytes(suffixMs));
            if (fileLength - 8 > uint.MaxValue)
                throw new NotSupportedException("Padded audio exceeds the RIFF size limit.");

            PrefixMs = Milliseconds(sourceStart - header.Length);
            SongLengthMs = Milliseconds(length);
            EndTimeMs = Milliseconds(fileLength - sourceStart);
            WriteHeader(info.Channels);
            procedures = new FileProcedures
            {
                Length = _ => fileLength,
                Close = _ => { },
                Seek = Seek,
                Read = Read
            };
            Stream = Bass.CreateStream(StreamSystem.NoBuffer, BassFlags.Decode, procedures, IntPtr.Zero);
            if (Stream == 0)
                throw new IOException($"Cannot open virtual WAV: {Bass.LastError}");
        }
        catch
        {
            Bass.StreamFree(decoder);
            throw;
        }
    }

    private long PaddingBytes(double ms) => checked((long)Math.Round(ms * Frequency / 1000) * frameSize);

    private double Milliseconds(long bytes) => bytes / frameSize * 1000d / Frequency;

    public long PositionBytes(double time) =>
        Math.Clamp(sourceStart - header.Length + PaddingBytes(time), 0, fileLength - header.Length - frameSize);

    private void WriteHeader(int channels)
    {
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), (uint)(fileLength - 8));
        "WAVEfmt "u8.CopyTo(header.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(22), (short)channels);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(24), Frequency);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(28), checked(Frequency * frameSize));
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(32), (short)frameSize);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(34), 16);
        "data"u8.CopyTo(header.AsSpan(36));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), (uint)(fileLength - header.Length));
    }

    private bool Seek(long offset, IntPtr user)
    {
        if (offset < 0 || offset > fileLength)
            return false;
        position = offset;
        return true;
    }

    private unsafe int Read(IntPtr buffer, int length, IntPtr user)
    {
        var count = (int)Math.Min(length, fileLength - position);
        if (count <= 0)
            return -1;

        var output = new Span<byte>((void*)buffer, count);
        while (!output.IsEmpty)
        {
            int size;
            if (position < header.Length)
            {
                size = Math.Min(output.Length, header.Length - (int)position);
                header.AsSpan((int)position, size).CopyTo(output);
            }
            else if (position < sourceStart || position >= sourceEnd)
            {
                size = position < sourceStart ? (int)Math.Min(output.Length, sourceStart - position) : output.Length;
                output[..size].Clear();
            }
            else
            {
                // File probes need arbitrary bytes, but ChannelGetData only returns whole PCM frames.
                var offset = position - sourceStart;
                if (offset < blockStart || offset >= blockStart + blockLength)
                {
                    var aligned = offset - offset % frameSize;
                    if (aligned != blockStart + blockLength && !Bass.ChannelSetPosition(decoder, aligned))
                        return -1;
                    blockStart = aligned;
                    var remaining = sourceEnd - sourceStart - aligned;
                    blockLength = Bass.ChannelGetData(decoder, block, (int)Math.Min(block.Length, remaining));
                    if (blockLength <= 0)
                        return -1;
                }

                var index = (int)(offset - blockStart);
                size = Math.Min(output.Length, blockLength - index);
                block.AsSpan(index, size).CopyTo(output);
            }
            position += size;
            output = output[size..];
        }
        return count;
    }

    public void Dispose()
    {
        if (System.Threading.Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        Bass.StreamFree(Stream);
        GC.KeepAlive(procedures);
        Bass.StreamFree(decoder);
    }
}
