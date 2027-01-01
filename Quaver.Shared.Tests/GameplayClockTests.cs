using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Clocks;
using Wobble.Audio.Tracks;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayClockTests
{
    private static GameTime Frame(double ms) => new(TimeSpan.Zero, TimeSpan.FromMilliseconds(ms));

    [Fact]
    public void ManualTimeOnlyChangesWhenExplicitlyAdvanced()
    {
        var clock = new ManualGameplayClock { Rate = 1.5 };
        clock.AdvanceTo(-500);
        clock.Update(Frame(200));
        Assert.Equal(-500, clock.RawTime);
        clock.AdvanceTo(1234.5);
        clock.Update(Frame(20));
        Assert.Equal(1234.5, clock.RawTime);
        clock.AdvanceTo(0);
        Assert.Equal(0, clock.RawTime);
    }

    [Fact]
    public void CountdownAndPrestartUseRateAndRespectPause()
    {
        var track = new TestTrack { Rate = 1.5f };
        var clock = new AudioGameplayClock(track, -300, outputLatencyMs: 50);
        clock.Update(Frame(100));
        Assert.Equal(-300, clock.RawTime);
        clock.Play();
        clock.Update(Frame(100));
        Assert.Equal(-150, clock.RawTime);
        clock.Pause();
        clock.Update(Frame(100));
        Assert.Equal(-150, clock.RawTime);
        clock.Play();
        clock.Update(Frame(49));
        Assert.Equal(0, track.Plays);
        clock.Update(Frame(1));
        Assert.Equal(-75, clock.RawTime);
        clock.Play();
        Assert.Equal(1, track.Plays);
        clock.Update(Frame(50));
        Assert.Equal(0, clock.RawTime);
        clock.Update(Frame(20));
        Assert.Equal(0, clock.RawTime);
    }

    [Fact]
    public void StartupCorrectionIsBoundedAndConverges()
    {
        var track = new TestTrack();
        var clock = new AudioGameplayClock(track, -100, outputLatencyMs: 500);
        clock.Play();
        Assert.True(track.IsPlaying);
        for (var i = 0; i < 150; i++)
        {
            var previous = clock.RawTime;
            track.Time += 10;
            clock.Update(Frame(10));
            Assert.InRange(clock.RawTime - previous, 9, 11);
        }
        Assert.Equal(track.Time, clock.RawTime);
    }

    [Theory]
    [InlineData(false, 10)]
    [InlineData(true, 26)]
    public void FollowingTrackNeverRewindsAndLimitsPrediction(bool smooth, double expected)
    {
        var track = new TestTrack();
        var clock = new AudioGameplayClock(track, smoothTiming: smooth);
        clock.Play();
        track.Time = 10;
        clock.Update(Frame(10));
        clock.Update(Frame(50));
        Assert.Equal(expected, clock.RawTime);
        track.Time = 5;
        clock.Update(Frame(10));
        Assert.Equal(expected, clock.RawTime);
        track.Time = 100;
        clock.Update(Frame(10));
        Assert.Equal(100, clock.RawTime);
    }

    [Fact]
    public void SeekPreservesTransportStateAcrossAllPhases()
    {
        var track = new TestTrack();
        var clock = new AudioGameplayClock(track, 1000);
        Assert.Equal(1000, track.Time);
        clock.Play();
        clock.Update(Frame(20));
        Assert.Equal(1000, clock.RawTime);
        clock.Seek(500);
        Assert.True(track.IsPlaying);
        Assert.Equal(500, track.Time);
        clock.Pause();
        clock.Pause();
        clock.Seek(-100);
        Assert.Equal(0, track.Time);
        clock.Update(Frame(200));
        Assert.Equal(-100, clock.RawTime);
        clock.SetRate(2);
        clock.Play();
        clock.Update(Frame(60));
        Assert.Equal(20, track.Time);
        Assert.Equal(20, clock.RawTime);
        Assert.True(track.IsPlaying);
        clock.Seek(6000);
        Assert.False(track.IsPlaying);
        clock.Update(Frame(10));
        Assert.Equal(6020, clock.RawTime);
        clock.Seek(200);
        Assert.True(track.IsPlaying);
        Assert.Equal(200, clock.RawTime);
        Assert.Equal(200, track.Time);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyTrackEndStartsLeadOut(bool stopped)
    {
        var track = new TestTrack();
        var clock = new AudioGameplayClock(track, 4980);
        clock.Play();
        track.Time = 4990;
        clock.Update(Frame(10));
        track.Pause();
        clock.Update(Frame(500));
        Assert.Equal(4990, clock.RawTime);
        track.Play();
        track.Time = track.Length;
        if (stopped)
            track.Stop();
        clock.Update(Frame(10));
        Assert.Equal(5000, clock.RawTime);
        Assert.False(track.IsPlaying);
        clock.SetRate(1.5);
        clock.Update(Frame(10));
        Assert.Equal(5015, clock.RawTime);
        clock.Pause();
        clock.Update(Frame(10));
        clock.Play();
        Assert.False(track.IsPlaying);
        Assert.Equal(5015, clock.RawTime);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidRatesAreRejected(double rate)
    {
        var manual = new ManualGameplayClock();
        var audio = new AudioGameplayClock(new TestTrack());
        Assert.Throws<ArgumentOutOfRangeException>(() => manual.Rate = rate);
        Assert.Throws<ArgumentOutOfRangeException>(() => audio.SetRate(rate));
    }

    // Audio progresses independently from GameTime, including during startup and stalls.
    private sealed class TestTrack : IAudioTrack
    {
        public double Time { get; set; }
        public double Length { get; set; } = 5000;
        public float Rate { get; set; } = 1;
        public bool IsPlaying { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsStopped => !IsPlaying && !IsPaused;
        public bool HasPlayed => Plays > 0;
        public int Plays { get; private set; }

        public void Play()
        {
            Assert.False(IsPlaying);
            IsPlaying = true;
            IsPaused = false;
            Plays++;
        }

        public void Pause()
        {
            Assert.True(IsPlaying);
            IsPlaying = false;
            IsPaused = true;
        }

        public void Stop() => IsPlaying = IsPaused = false;

        public void Seek(double position)
        {
            Assert.InRange(position, 0, Length);
            Time = position;
        }

        public int Stream => -1;
        public double Position => Time;
        public double Volume { get; set; }
        public bool IsDisposed { get; private set; }
        public void Dispose() => IsDisposed = true;
        public event EventHandler<TrackSeekedEventArgs> Seeked { add { } remove { } }
        public event EventHandler<TrackRateChangedEventArgs> RateChanged { add { } remove { } }
        public void ApplyRate(bool shouldPitch) => throw new NotSupportedException();
        public void Fade(float to, int time) => throw new NotSupportedException();
        public void FadeSpeed(float rate, int time) => throw new NotSupportedException();
    }
}
