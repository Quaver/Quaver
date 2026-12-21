using Quaver.API.Maps;

namespace Quaver.Shared.Gameplay.Rulesets.Keys;

public class HitObjectManagerKeys(Qua map)
{
    public Qua Map { get; } = map;
    public bool Complete { get; }
}