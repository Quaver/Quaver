using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets.Keys;

internal sealed class GameplayRulesetKeys(Qua map, ScoreProcessor scoreProcessor)
    : GameplayRuleset(map)
{
    public HitObjectManagerKeys HitObjectManager { get; } = new(map);
    /// <inheritdoc />
    public override ScoreProcessor ScoreProcessor { get; } = scoreProcessor;

    /// <inheritdoc />
    public override bool Complete => HitObjectManager.Complete;

    /// <inheritdoc />
    public override bool Failed => ScoreProcessor.Health <= 0;

    /// <inheritdoc />
    public override void Update(double time, GameplayInputState currentState)
    {
        throw new System.NotImplementedException();
    }

    /// <inheritdoc />
    public override void Seek(double time)
    {
        throw new System.NotImplementedException();
    }
}