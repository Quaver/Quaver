using System.Collections.Generic;
using System.Diagnostics;
using Quaver.API.Replays;

namespace Quaver.Shared.Gameplay.Inputs;

internal sealed class ReplayInputSource(Replay replay) : IGameplayInputSource
{
    private Replay Replay { get; } = replay;
    private int NextFrameIndex { get; set; }
    private double Time { get; set; } = double.MinValue;

    /// <inheritdoc />
    public bool TryReadFrame(out GameplayInputFrame frame)
    {
        if (NextFrameIndex >= Replay.Frames.Count || Replay.Frames[NextFrameIndex].Time > Time)
        {
            frame = default;
            return false;
        }

        var currentFrame = Replay.Frames[NextFrameIndex++];
        frame = new GameplayInputFrame(currentFrame.Time,
            new GameplayInputState(currentFrame.Keys));
        return true;
    }

    /// <inheritdoc />
    public void Update(double time)
    {
        Debug.Assert(Time <= time);
        Time = time;
    }

    /// <inheritdoc />
    public void Reset()
    {
        NextFrameIndex = 0;
        Time = double.MinValue;
    }
}