using Quaver.Shared.Gameplay.Clocks;
using Quaver.Shared.Gameplay.Inputs;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay;

internal sealed class GameplayPlayer(
    IGameplayInputSource input,
    GameplayRuleset ruleset,
    ReplayRecorder? recorder,
    IGameplayOffsetProvider offsets)
{
    private GameplayTime Time { get; set; }
    private IGameplayInputSource Input { get; } = input;
    private GameplayRuleset Ruleset { get; } = ruleset;

    private ReplayRecorder? Recorder { get; } = recorder;

    private IGameplayOffsetProvider Offsets { get; set; } = offsets;

    public void Update(double time, double rate)
    {
        Time = Offsets.Calculate(time, rate);
        Input.Update(Time.AudioTime);
        while (Input.TryReadFrame(out GameplayInputFrame frame))
        {
            Ruleset.AdvanceTo(frame.AudioTime);
            Ruleset.HandleInput(frame);
            Recorder?.Update(frame.AudioTime, frame.State);
        }

        Ruleset.AdvanceTo(Time.AudioTime);
    }
}