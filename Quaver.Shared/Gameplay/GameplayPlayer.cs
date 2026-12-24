using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Gameplay.Clocks;
using Quaver.Shared.Gameplay.Inputs;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay;

internal sealed class GameplayPlayer
{
    public GameplayTime Time { get; private set; }
    public IGameplayInputSource Input { get; }
    public GameplayRuleset Ruleset { get; }

    public ReplayRecorder? Recorder { get; }

    public IGameplayOffsetProvider Offsets { get; set; }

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