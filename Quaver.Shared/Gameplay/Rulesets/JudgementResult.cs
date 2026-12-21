using Quaver.API.Enums;
using Quaver.API.Maps.Structures;

namespace Quaver.Shared.Gameplay.Rulesets;

internal readonly record struct JudgementResult(
    HitObjectInfo HitObjectInfo,
    Judgement Judgement,
    double HitTime,
    double HitError);