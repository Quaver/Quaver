using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Gameplay.Inputs;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay;

internal class GameplayPlayer
{
    public IGameplayInputSource Input { get; }
    public GameplayRuleset Ruleset { get; }

    public ReplayRecorder? Recorder { get; }

    public void Update(double time)
    {
        Input.Update(time);
        Ruleset.Update(time, Input.CurrentState);
        Recorder?.Update(time, Input.CurrentState);
    }
}