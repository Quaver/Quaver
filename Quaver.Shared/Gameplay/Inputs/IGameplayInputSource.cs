namespace Quaver.Shared.Gameplay.Inputs;

internal interface IGameplayInputSource
{
    GameplayInputState CurrentState { get; }
    void Update(double time);
}