using System.Collections.Generic;
using System.Diagnostics;
using Quaver.API.Replays;
using Wobble.Bindables;
using Wobble.Input;

namespace Quaver.Shared.Gameplay.Inputs;

internal sealed class RealTimeInputSource(List<Bindable<GenericKey>> bindingStore)
    : IGameplayInputSource
{
    /// <summary>
    ///     The list of button containers for these keys.
    /// </summary>
    private List<Bindable<GenericKey>> BindingStore { get; set; } = bindingStore;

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
        Debug.Assert(!PendingFrame.HasValue);
        ReplayKeyPressState newState = 0;
        for (var lane = 0; lane < BindingStore.Count; lane++)
        {
            if (GenericKeyManager.IsDown(BindingStore[lane].Value))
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
        PendingFrame = null;
        LastState = default;
    }
}