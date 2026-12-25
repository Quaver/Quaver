using System.Runtime.InteropServices;
using ManagedBass;
using ManagedBass.Fx;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Clocks;
using Quaver.Shared.Gameplay.Clocks.Audio;
using Xunit;
using LinuxLibrary = Wobble.Platform.Linux.NativeLibrary;

namespace Quaver.Shared.Tests;

public sealed class PaddedAudioGameplayClockTests : IClassFixture<PaddedAudioGameplayClockTests.Device>
{
    private const int BytesPerMs = 48 * 2 * sizeof(short);
    private readonly Device device;

    public PaddedAudioGameplayClockTests(Device device) => this.device = device;

    /// <summary>
    ///     Exercise the native decoder without opening a speaker. The source is a one-second
    ///     PCM test buffer with byte markers at the beginning, middle and end.
    /// </summary>
    public sealed class Device : IDisposable
    {
        public string Path { get; } = System.IO.Path.GetTempFileName();
        public byte[] Data { get; } = new byte[BytesPerMs * 1000];

        public Device()
        {
            if (!OperatingSystem.IsMacOS())
            {
                var dir = System.IO.Path.Combine(AppContext.BaseDirectory, "x64");
                if (OperatingSystem.IsLinux())
                    LinuxLibrary.Load(System.IO.Path.Combine(dir, "libbass.so"),
                        LinuxLibrary.LoadFlags.RTLD_LAZY | LinuxLibrary.LoadFlags.RTLD_GLOBAL);

                foreach (var assembly in new[] { typeof(Bass).Assembly, typeof(BassFx).Assembly })
                    NativeLibrary.SetDllImportResolver(assembly, (name, _, _) =>
                    {
                        if (name is not ("bass" or "bass_fx"))
                            return IntPtr.Zero;
                        var file = OperatingSystem.IsWindows() ? name + ".dll" : "lib" + name + ".so";
                        return NativeLibrary.Load(System.IO.Path.Combine(dir, file));
                    });
            }

            Data[0] = 1;
            Data[BytesPerMs * 500] = 2;
            Data[^1] = 3;
            using var writer = new BinaryWriter(File.Create(Path));
            writer.Write("RIFF"u8);
            writer.Write(Data.Length + 36);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)2);
            writer.Write(48000);
            writer.Write(BytesPerMs * 1000);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(Data.Length);
            writer.Write(Data);
            Assert.True(Bass.Init(0, 48000), Bass.LastError.ToString());
        }

        public void Dispose()
        {
            Bass.Free();
            File.Delete(Path);
        }
    }

    [Theory]
    [InlineData(100, 250)]
    [InlineData(0, 0)]
    public void VirtualWavePreservesEverySourceByte(int prefix, int suffix)
    {
        using var wave = new PaddedWaveStream(device.Path, prefix, suffix);
        var expected = new byte[(prefix + 1000 + suffix) * BytesPerMs];
        device.Data.CopyTo(expected, prefix * BytesPerMs);
        Assert.Equal(expected.Length, Bass.ChannelGetLength(wave.Stream));
        var actual = new byte[expected.Length];
        Assert.Equal(actual.Length, Bass.ChannelGetData(wave.Stream, actual, actual.Length));
        Assert.Equal(expected, actual);

        var slice = new byte[BytesPerMs];
        foreach (var time in new[] { prefix + 999, prefix, prefix + 500, 0 })
        {
            Assert.True(Bass.ChannelSetPosition(wave.Stream, time * BytesPerMs));
            Assert.Equal(slice.Length, Bass.ChannelGetData(wave.Stream, slice, slice.Length));
            Assert.True(slice.AsSpan().SequenceEqual(expected.AsSpan(time * BytesPerMs, slice.Length)));
        }
    }

    [Theory]
    [InlineData(0.75)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TempoAndSeeksUseMapMilliseconds(double rate)
    {
        using var clock = new PaddedAudioGameplayClock(device.Path, -3000 * rate, rate,
            false, 5000, 5000, BassFlags.Decode);
        Assert.Equal(-5000, clock.StartTime);
        Assert.Equal(1000, clock.SongLength);
        Assert.Equal(6000, clock.EndTime);
        Assert.Equal(rate, clock.Rate);
        Read(clock, 3000);
        Assert.Equal(0, clock.RawTime, 5);

        foreach (var time in new[] { 500, 1200, -2000, 0, -5000 })
        {
            clock.Seek(time);
            Assert.Equal(time * BytesPerMs + 5000L * BytesPerMs, Bass.ChannelGetPosition(clock.Stream));
            Read(clock, 100);
            Assert.Equal(time + 100 * rate, clock.RawTime, 5);
        }

        clock.SetRate(1);
        clock.Seek(-100);
        Read(clock, 200);
        Assert.Equal(100, clock.RawTime, 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Seek(-5001));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Seek(6001));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetRate(0));
    }

    [Fact]
    public void RateChangesKeepCurrentPositionAndSeekCanReachBothEnds()
    {
        using var clock = new PaddedAudioGameplayClock(device.Path, -2000, 1, false, 2000, 1000, BassFlags.Decode);
        Read(clock, 500);
        clock.SetRate(1.5);
        clock.Update(new GameTime());
        Assert.Equal(-1500, clock.RawTime, 5);
        Read(clock, 1000);
        Assert.Equal(0, clock.RawTime, 5);
        clock.SetRate(0.75);
        Read(clock, 1000);
        Assert.Equal(750, clock.RawTime, 5);
        clock.Seek(clock.EndTime - 1000d / 48000);
        Assert.Equal(4000L * BytesPerMs - 4, Bass.ChannelGetPosition(clock.Stream));
        clock.Seek(clock.EndTime);
        clock.Update(new GameTime());
        Assert.Equal(clock.EndTime, clock.RawTime);
        clock.Seek(clock.StartTime);
        Read(clock, 100);
        Assert.Equal(-1925, clock.RawTime, 5);
    }

    [Fact]
    public void PitchModeChangesFrequencyWithoutMovingOrigin()
    {
        using var clock = new PaddedAudioGameplayClock(device.Path, -500, 1, true, 2000, 1000, BassFlags.Decode);
        clock.SetRate(1.5);
        Assert.Equal(72000, Bass.ChannelGetAttribute(clock.Stream, ChannelAttribute.Frequency));
        Assert.Equal(0, Bass.ChannelGetAttribute(clock.Stream, ChannelAttribute.Tempo));
        clock.Update(new GameTime());
        Assert.Equal(-500, clock.RawTime, 5);
        clock.Seek(1250);
        Assert.Equal(3250L * BytesPerMs, Bass.ChannelGetPosition(clock.Stream));
    }

    private static void Read(PaddedAudioGameplayClock clock, int milliseconds)
    {
        var block = new byte[100 * BytesPerMs];
        for (var i = 0; i < milliseconds; i += 100)
            Assert.Equal(block.Length, Bass.ChannelGetData(clock.Stream, block, block.Length));
        clock.Update(new GameTime());
    }
}
