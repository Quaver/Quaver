using Quaver.API.Maps.Structures;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class GameplayHitObject(HitObjectInfo info)
{
    public HitObjectInfo Info { get; } = info;

    public HitObjectState State { get; internal set; }

}

internal enum HitObjectState
{
    Pending,
    Holding,
    Complete,
    Missed,
}