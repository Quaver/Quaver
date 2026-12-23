using System;
using System.Collections.Generic;
using Quaver.API.Enums;

namespace Quaver.Shared.Gameplay.Rulesets;

internal readonly record struct JudgementResult(
    GameplayHitObject HitObject,
    JudgementType JudgementType,
    Judgement Judgement,
    double JudgementTime,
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

    private bool IsTimeout =>
        HitTime is null && JudgementType != JudgementType.MineTrigger;

    private sealed class JudgementOrderComparer : IComparer<JudgementResult>
    {
        public int Compare(JudgementResult x, JudgementResult y)
        {
            int comparison = x.JudgementTime.CompareTo(y.JudgementTime);
            if (comparison != 0)
            {
                return comparison;
            }

            comparison = x.IsTimeout.CompareTo(y.IsTimeout);

            if (comparison != 0)
                return comparison;

            comparison = x.HitObject.Id.Value.CompareTo(y.HitObject.Id.Value);
            if (comparison != 0)
            {
                return comparison;
            }

            return x.JudgementType.CompareTo(y.JudgementType);
        }
    }

    public static IComparer<JudgementResult> PendingJudgementComparer { get; } =
        new JudgementOrderComparer();
}