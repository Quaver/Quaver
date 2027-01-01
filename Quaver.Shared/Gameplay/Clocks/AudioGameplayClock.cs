using System;
using Microsoft.Xna.Framework;
using Wobble.Audio;
using Wobble.Audio.Tracks;

namespace Quaver.Shared.Gameplay.Clocks;

/// <summary>
///     Drives a dedicated track. The caller loads and disposes it. Starts paused at startTime.
///     Only an explicit seek can move RawTime backwards.
/// </summary>
internal sealed class AudioGameplayClock : IGameplayClock, IGameplayPlayback
{
    private enum Phase { LeadIn, Synchronizing, Playing, LeadOut }

    private const double MaxPrestartMs = 100;
    private const double CorrectionDurationMs = 100;
    private const double MaxCorrectionRate = 0.1;
    private const double MaxPredictionMs = 16;

    private readonly IAudioTrack track;
    private readonly double latencyMs;
    private readonly bool smoothTiming;
    private Phase CurrentPhase { get; set; }
    private bool Running { get; set; }
    private double StartupPosition { get; set; }

    public double RawTime { get; private set; }
    public double Rate => track.Rate;

    public AudioGameplayClock(IAudioTrack track, double startTime = 0,
        bool smoothTiming = false, double? outputLatencyMs = null)
    {
        this.track = track;
        this.smoothTiming = smoothTiming;
        var latency = outputLatencyMs ?? (track is AudioTrack ? AudioManager.OutputLatency : 0);
        if (!double.IsFinite(latency))
            throw new ArgumentOutOfRangeException(nameof(outputLatencyMs));
        latencyMs = Math.Clamp(latency, 0, MaxPrestartMs);
        Seek(startTime);
    }

    public void Play()
    {
        if (Running)
            return;

        if (CurrentPhase == Phase.LeadIn && RawTime >= -latencyMs * Rate)
            CurrentPhase = Phase.Synchronizing;
        if (CurrentPhase is Phase.Synchronizing or Phase.Playing)
            StartTrack();
        Running = true;
    }

    private void StartTrack()
    {
        StartupPosition = track.Time;
        track.Play();
        CurrentPhase = Phase.Synchronizing;
    }

    public void Pause()
    {
        if (!Running)
            return;

        if (track.IsPlaying)
            track.Pause();
        Running = false;
    }

    public void Seek(double time)
    {
        if (!double.IsFinite(time))
            throw new ArgumentOutOfRangeException(nameof(time));

        var resume = Running;
        if (track.IsPlaying)
            track.Pause();
        Running = false;
        RawTime = time;
        CurrentPhase = time < 0 ? Phase.LeadIn
            : time >= track.Length ? Phase.LeadOut : Phase.Synchronizing;

        track.Seek(Math.Clamp(time, 0, track.Length));
        if (CurrentPhase != Phase.LeadOut && track is AudioTrack audio)
            audio.PrepareForPlayback();

        if (resume)
            Play();
    }

    public void SetRate(double rate)
    {
        if (!float.IsFinite((float)rate) || (float)rate <= 0)
            throw new ArgumentOutOfRangeException(nameof(rate));
        track.Rate = (float)rate;
    }

    public void Update(GameTime gameTime)
    {
        if (!Running)
            return;

        var elapsed = gameTime.ElapsedGameTime.TotalMilliseconds;
        if (elapsed <= 0)
            return;

        var delta = elapsed * Rate;
        switch (CurrentPhase)
        {
            case Phase.LeadIn:
                RawTime += delta;
                if (RawTime >= -latencyMs * Rate)
                {
                    // A long frame may have crossed the start of the song.
                    if (RawTime >= track.Length)
                    {
                        CurrentPhase = Phase.LeadOut;
                        return;
                    }
                    if (RawTime > 0)
                        track.Seek(RawTime);
                    StartTrack();
                }
                break;
            case Phase.Synchronizing:
            case Phase.Playing:
                FollowTrack(elapsed, delta);
                break;
            case Phase.LeadOut:
                RawTime += delta;
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void FollowTrack(double elapsed, double delta)
    {
        var audioTime = track.Time;
        // Virtual tracks may continue past Length. A pause or a stall is not an ending.
        if (audioTime >= track.Length || (track.IsStopped && track.HasPlayed && audioTime >= track.Length - 1))
        {
            if (track.IsPlaying)
                track.Pause();
            CurrentPhase = Phase.LeadOut;
            RawTime = Math.Max(RawTime + delta, Math.Max(track.Length, audioTime));
            return;
        }

        if (!track.IsPlaying)
            return;

        var predicted = RawTime + delta;
        if (CurrentPhase == Phase.Synchronizing)
        {
            if (audioTime <= StartupPosition)
            {
                RawTime = Math.Max(RawTime, Math.Min(audioTime, predicted));
                return;
            }
            StartupPosition = audioTime;

            // Ease the startup error away without sudden jumps in scroll speed.
            var error = audioTime - predicted;
            var limit = delta * MaxCorrectionRate;
            var correction = Math.Clamp(error * elapsed / CorrectionDurationMs, -limit, limit);
            RawTime = Math.Max(RawTime, predicted + correction);
            if (Math.Abs(error) > Math.Min(Rate, limit))
                return;
            CurrentPhase = Phase.Playing;
        }

        var next = smoothTiming
            ? Math.Clamp(predicted, audioTime, audioTime + MaxPredictionMs * Rate)
            : audioTime;
        RawTime = Math.Max(RawTime, next);
    }
}
