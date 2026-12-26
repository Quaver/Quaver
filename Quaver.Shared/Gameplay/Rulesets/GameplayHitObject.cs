using Quaver.API.Maps.Structures;

namespace Quaver.Shared.Gameplay.Rulesets;

internal readonly record struct GameplayHitObjectId(uint Value);
internal sealed record GameplayHitObject(GameplayHitObjectId Id, HitObjectInfo Info);
