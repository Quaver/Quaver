using System;
using System.IO;
using ManagedBass;
using ManagedBass.Fx;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Clocks.Audio;

namespace Quaver.Shared.Gameplay.Clocks;

/// <summary>
///     Owns a dedicated BASS stream including silent lead-in and lead-out. All public
///     times are in map milliseconds, with zero at the start of the original audio.
///     Create after BASS initialization and dispose before shutting down the device.
/// </summary>
internal sealed class PaddedAudioGameplayClock : IGameplayClock, IGameplayPlayback, IDisposable
{
    private readonly PaddedWaveStream wave;
    private readonly bool pitchWithRate;
    private bool playing;
    private bool disposed;

    internal int Stream { get; }
    public double RawTime { get; private set; }
    public double Rate { get; private set; }
    public double StartTime => -wave.PrefixMs;
    public double EndTime => wave.EndTimeMs;
    public double SongLength => wave.SongLengthMs;

    public PaddedAudioGameplayClock(string path, double startTime = 0, double rate = 1,
        bool pitchWithRate = true, double prefixMs = 10000, double suffixMs = 10000)
        : this(path, startTime, rate, pitchWithRate, prefixMs, suffixMs, BassFlags.Default) { }

    // Decode-only output also allows deterministic, device-free timing checks.
    internal PaddedAudioGameplayClock(string path, double startTime, double rate,
        bool pitchWithRate, double prefixMs, double suffixMs, BassFlags outputFlags)
    {
        this.pitchWithRate = pitchWithRate;
        wave = new PaddedWaveStream(path, prefixMs, suffixMs);
        try
        {
            Stream = BassFx.TempoCreate(wave.Stream, outputFlags);
            if (Stream == 0)
                throw new IOException($"Cannot create tempo stream: {Bass.LastError}");

            // Match Wobble's AudioTrack tempo settings.
            SetAttribute(ChannelAttribute.TempoUseQuickAlgorithm, 1);
            SetAttribute(ChannelAttribute.TempoOverlapMilliseconds, 4);
            SetAttribute(ChannelAttribute.TempoSequenceMilliseconds, 30);
            SetRate(rate);
            Seek(startTime);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Play()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (playing || RawTime >= EndTime)
            return;
        if (!Bass.ChannelPlay(Stream))
            throw new IOException($"Cannot play padded track: {Bass.LastError}");
        playing = true;
    }

    public void Pause()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        PauseStream();
        playing = false;
    }

    private void PauseStream()
    {
        if (playing && Bass.ChannelIsActive(Stream) == PlaybackState.Playing && !Bass.ChannelPause(Stream))
            throw new IOException($"Cannot pause padded track: {Bass.LastError}");
    }

    public void Seek(double time)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!double.IsFinite(time) || time < StartTime || time > EndTime)
            throw new ArgumentOutOfRangeException(nameof(time));

        // BASS rejects a seek one frame beyond the last sample (BASS_ERROR_POSITION).
        if (time == EndTime)
        {
            PauseStream();
            RawTime = EndTime;
            return;
        }

        var bytes = wave.PositionBytes(time);
        if (!Bass.ChannelSetPosition(Stream, bytes))
            throw new IOException($"Cannot seek padded track: {Bass.LastError}");
        if (playing && Bass.ChannelIsActive(Stream) != PlaybackState.Playing && !Bass.ChannelPlay(Stream))
            throw new IOException($"Cannot resume padded track: {Bass.LastError}");
        RawTime = time;
    }

    public void SetRate(double rate)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var value = (float)rate;
        if (!float.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(nameof(rate));

        if (Rate == value)
            return;

        // Tempo processing reads ahead. Discard samples processed at the previous
        // rate by re-anchoring to the exact output byte position, including mid-song.
        var reanchor = Rate != 0 && !pitchWithRate && RawTime < EndTime;
        var position = reanchor ? GetPosition() : 0;
        if (pitchWithRate)
            SetAttribute(ChannelAttribute.Frequency, wave.Frequency * value);
        else
            SetAttribute(ChannelAttribute.Tempo, value * 100 - 100);
        Rate = value;
        if (reanchor && !Bass.ChannelSetPosition(Stream, position))
            throw new IOException($"Cannot reset tempo buffer: {Bass.LastError}");
    }

    private void SetAttribute(ChannelAttribute attribute, float value)
    {
        if (!Bass.ChannelSetAttribute(Stream, attribute, value))
            throw new IOException($"Cannot set {attribute}: {Bass.LastError}");
    }

    private long GetPosition()
    {
        // The source decoder reads ahead. Only the outer tempo channel tracks playback.
        var bytes = Bass.ChannelGetPosition(Stream);
        if (bytes < 0)
            throw new IOException($"Cannot read padded track position: {Bass.LastError}");
        return bytes;
    }

    public void Update(GameTime gameTime)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (RawTime >= EndTime)
            return;
        var time = Bass.ChannelBytes2Seconds(Stream, GetPosition()) * 1000 - wave.PrefixMs;
        RawTime = Math.Clamp(time, RawTime, EndTime);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (Stream != 0)
            Bass.StreamFree(Stream);
        wave.Dispose();
    }
}
