using Quaver.API.Replays;

namespace Quaver.Shared.Gameplay.Inputs;

internal readonly record struct GameplayInputState(ReplayKeyPressState Keys)
{
    public bool Pressed(int lane) => (Keys & (ReplayKeyPressState)(1 << lane)) != 0;
}