using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;
using Quaver.Shared.Gameplay.Rulesets;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayScrollSettingsTests
{
    [Theory]
    [InlineData(false, false, 200, 2, 1, 200)]
    [InlineData(true, true, 200, 2, 1, 200)]
    [InlineData(true, false, 200, 2, 0.5, 300)]
    [InlineData(true, false, 800, 2, 1, 1000)]
    [InlineData(true, false, 50, 0.5, 1, 50)]
    public void MatchesLegacySpeed(bool sv, bool disabled, double speed, double rate, double normalization,
        double adjusted)
    {
        var map = new Qua { Mode = GameMode.Keys4 };
        map.SliderVelocities.Add(new() { StartTime = 100, Multiplier = sv ? -1 : 1 });
        var scroll = new GameplayScrollSettings(new GameplayMap(map), speed, rate, normalization, disabled);
        Assert.Equal(adjusted / 10 / (20 * rate) * (1920f / 1366), scroll.PixelsPerMsx, 7);
    }

    [Fact]
    public void RateUpdatesAndInvalidInputsDoNotCorruptSettings()
    {
        var scroll = new GameplayScrollSettings(new GameplayMap(new Qua { Mode = GameMode.Keys4 }));
        var initial = scroll.PixelsPerMsx;
        scroll.Update(150, 2, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.Update(150, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.Update(double.NaN, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.Update(150, 1, 1.1));
        Assert.Equal(initial / 2, scroll.PixelsPerMsx);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NotesAndLinesUseSameSignedDistanceWithoutDoubleScaling(bool legacy)
    {
        var qua = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        qua.DefaultScrollGroup.ScrollSpeedFactors.Add(new() { StartTime = 0, Multiplier = -0.5f });
        qua.TimingPoints.Add(new() { StartTime = 0, Bpm = 120, Signature = TimeSignature.Quadruple });
        qua.HitObjects.Add(new() { Lane = 1, StartTime = 0 });
        qua.HitObjects.Add(new() { Lane = 1, StartTime = 500 });
        var map = new GameplayMap(qua);
        var tracker = new PlayfieldVisibilityIndex(map, legacy ? SvIntegrationMode.Legacy : SvIntegrationMode.Standard)
            .CreateTracker();
        tracker.AdvanceTo(100, 1000);
        var distance = tracker.GetPosition(new(0)).Start;
        Assert.Equal(50, distance);
        Assert.Equal(distance, tracker.GetTimingLinePosition(Assert.Single(tracker.VisibleTimingLines.ToArray())));
        var layout = new GameplayPlayfieldLayout(new(), [new(), new()], ScrollDirection.Split);
        Assert.Equal(-100, layout.Lanes[0].MsxToPixel(distance, 2));
        Assert.Equal(100, layout.Lanes[1].MsxToPixel(distance, 2));
        Assert.Equal(0, layout.Lanes[0].MsxToPixel(0, 2));
    }
}
