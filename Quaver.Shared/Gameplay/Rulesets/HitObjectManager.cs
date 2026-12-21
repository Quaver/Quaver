using Quaver.API.Maps;

namespace Quaver.Shared.Gameplay.Rulesets;

public class HitObjectManager(Qua map)
{
    public Qua Map { get; } = map;
    public bool Complete { get; }
}