using System;
using Quaver.API.Enums;

namespace Quaver.Shared.Gameplay.Rulesets;

internal readonly record struct JudgementResult(
    GameplayHitObject HitObject,
    JudgementType JudgementType,
    Judgement Judgement,
    double? HitTime)
{
    public double? HitError => JudgementType switch
    {
        JudgementType.Hit or JudgementType.Press or JudgementType.Whole
            or JudgementType.MineTrigger =>
            HitObject.Info.StartTime - HitTime,
        JudgementType.Release => HitObject.Info.EndTime - HitTime,
        _ => throw new ArgumentOutOfRangeException()
    };
}