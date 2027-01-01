namespace Quaver.Shared.Gameplay.Clocks;

public readonly record struct GameplayTime(
    double RawTime,
    double AudioTime,
    double VisualTime
);