using Quaver.API.Replays;

namespace Quaver.Shared.Gameplay.Inputs;

internal readonly record struct GameplayInputState(ReplayKeyPressState Keys)
{
    public bool Pressed(int binding) => (Keys & (ReplayKeyPressState)(1 << binding)) != 0;
}