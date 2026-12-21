using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

internal class GameplayRuleset(Qua map, ScoreProcessor scoreProcessor)
{
    public Qua Map { get; } = map;
    public HitObjectManager HitObjectManager { get; } = new(map);

    public ScoreProcessor ScoreProcessor { get; } = scoreProcessor;

    public bool Complete => HitObjectManager.Complete;

    public bool Failed => ScoreProcessor.Health <= 0;

    public void Update(double time, GameplayInputState currentState)
    {
        throw new System.NotImplementedException();
    }

    public void Seek(double time)
    {
        throw new System.NotImplementedException();
    }
}