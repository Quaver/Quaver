namespace Quaver.Shared.Gameplay.Inputs;

internal interface IGameplayInputSource
{
    bool TryReadFrame(out GameplayInputFrame frame);
    void Update(double time);
    void Reset();
}