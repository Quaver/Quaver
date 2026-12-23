namespace Quaver.Shared.Gameplay.Clocks;

internal interface IGameplayOffsetProvider
{
    GameplayTime Calculate(double time, double rate);
}