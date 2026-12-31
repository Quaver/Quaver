using System;
using Quaver.API.Replays;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

/// <summary>
///     Distinguishes between a BINDING and a LANE:
///     A lane is the actual logical lane,
///     Multiple binding can map to one lane.
///     For example, there can be two bindings for the scratch lane.
/// </summary>
internal sealed class GameplayInputLayout
{
    private int[] BindingToLane { get; }
    private ReplayKeyPressState[] LaneMasks { get; }

    public int BindingCount => BindingToLane.Length;

    public GameplayInputLayout(GameplayMap map)
    {
        var laneCount = map.LaneCount;
        var bindingCount = laneCount
                           + (map.Source.HasScratchKey ? 1 : 0);

        BindingToLane = new int[bindingCount];
        LaneMasks = new ReplayKeyPressState[laneCount];

        for (var i = 0; i < bindingCount; i++)
        {
            var lane = Math.Min(i, laneCount - 1);

            BindingToLane[i] = lane;
            LaneMasks[lane] |= (ReplayKeyPressState)(1 << i);
        }
    }

    public int GetLane(int binding) => BindingToLane[binding];

    public bool IsLanePressed(GameplayInputState state, int lane)
        => (state.Keys & LaneMasks[lane]) != 0;
}