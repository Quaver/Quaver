using System;
using System.Collections.Generic;
using Quaver.API.Replays;
using Quaver.Shared.Screens.Gameplay.Rulesets.Input;
using Wobble.Input;

namespace Quaver.Shared.Gameplay.Inputs;

internal sealed class RealTimeInputSource(List<InputBindingKeys> bindingStore)
    : IGameplayInputSource
{
    /// <summary>
    ///     The list of button containers for these keys.
    /// </summary>
    private List<InputBindingKeys> BindingStore { get; set; } = bindingStore;

    private GameplayInputFrame? PendingFrame { get; set; }
    private GameplayInputState LastState { get; set; }

    /// <inheritdoc />
    public bool TryReadFrame(out GameplayInputFrame frame)
    {
        var pending = PendingFrame;
        PendingFrame = null;

        frame = pending.GetValueOrDefault();
        return pending.HasValue;
    }

    /// <inheritdoc />
    public void Update(double time)
    {
        ReplayKeyPressState newState = 0;
        for (var lane = 0; lane < BindingStore.Count; lane++)
        {
            if (GenericKeyManager.IsDown(BindingStore[lane].Key.Value))
            {
                newState |= (ReplayKeyPressState)(1 << lane);
            }
        }

        var state = new GameplayInputState(newState);
        if (state == LastState)
            return;

        LastState = state;
        PendingFrame = new GameplayInputFrame((int)time, state);
    }

    /// <inheritdoc />
    public void Reset()
    {
        throw new InvalidOperationException("Why resetting a Real-time input source?");
    }
}