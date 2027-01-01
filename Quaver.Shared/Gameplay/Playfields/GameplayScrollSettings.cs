using System;
using System.Linq;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>
///     Converts SSF-adjusted track distances to local playfield units.
///     The viewport scales the entire 1920x1080 playfield together.
/// </summary>
internal sealed class GameplayScrollSettings
{
    // V1 stores speed in tenths. At 1x, displayed speed 20 moves one legacy pixel per msx.
    private const double StoredUnitsPerSpeed = 10;
    private const double SpeedPerLegacyPixelPerMsx = 20;

    private readonly bool hasSignificantSVs;

    public double PixelsPerMsx { get; private set; }
    public double Speed { get; private set; }
    public double Rate { get; private set; }
    public double RateNormalization { get; private set; }

    public GameplayScrollSettings(GameplayMap map, double speed = 150, double rate = 1,
        double rateNormalization = 0, bool noSliderVelocity = false)
    {
        hasSignificantSVs = !noSliderVelocity && map.TimingGroups.Values.OfType<ScrollGroup>()
            .Any(group =>
                group.ScrollVelocities.Any(sv => sv.Multiplier > 1.01 || sv.Multiplier < 0.99));
        Update(speed, rate, rateNormalization);
    }

    /// <summary>
    ///     Speed uses the stored Quaver value (150 for 15.0). Normalization ranges from 0 to 1.
    /// </summary>
    public void Update(double speed, double rate, double rateNormalization)
    {
        if (!double.IsFinite(speed) || speed <= 0)
            throw new ArgumentOutOfRangeException(nameof(speed));
        if (!double.IsFinite(rate) || rate <= 0)
            throw new ArgumentOutOfRangeException(nameof(rate));
        if (!double.IsFinite(rateNormalization) || rateNormalization is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(rateNormalization));

        var adjusted = hasSignificantSVs
            ? Math.Clamp(speed * (1 + (rate - 1) * rateNormalization), 50, 1000)
            : speed;
        var displayedSpeed = adjusted / StoredUnitsPerSpeed;
        PixelsPerMsx = displayedSpeed / (SpeedPerLegacyPixelPerMsx * rate) *
                       QuaverGame.SkinScalingFactor;
        Speed = speed;
        Rate = rate;
        RateNormalization = rateNormalization;
    }
}