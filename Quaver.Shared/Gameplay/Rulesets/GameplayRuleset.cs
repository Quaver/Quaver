using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

internal abstract class GameplayRuleset(Qua map)
{
    public Qua Map { get; } = map;
    public abstract ScoreProcessor ScoreProcessor { get; }
    public abstract bool Complete { get; }
    public abstract bool Failed { get; }
    public abstract void Update(double time, GameplayInputState currentState);
    public abstract void Seek(double time);
}