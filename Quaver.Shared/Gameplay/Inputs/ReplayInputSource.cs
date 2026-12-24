using System.Collections.Generic;
using Quaver.API.Replays;

namespace Quaver.Shared.Gameplay.Inputs;

internal sealed class ReplayInputSource(Replay replay) : IGameplayInputSource
{
    public Replay Replay { get; } = replay;

    /// <inheritdoc />
    public bool TryReadFrame(out GameplayInputFrame frame)
    {
        throw new System.NotImplementedException();
    }

    /// <inheritdoc />
    public void Update(double time)
    {
        throw new System.NotImplementedException();
    }

    /// <inheritdoc />
    public void Reset()
    {
        throw new System.NotImplementedException();
    }
}