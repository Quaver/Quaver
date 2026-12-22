namespace Quaver.Shared.Gameplay.Inputs;

internal interface IGameplayInputSource
{
    GameplayInputFrame? ConsumeFrame();
    void Update(double time);
}