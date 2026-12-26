namespace Quaver.Shared.Gameplay.Rulesets;

public enum JudgementType
{
    // Normal Note
    Hit,
    // LN press
    Press,
    // LN release
    Release,
    // LN press + release
    Whole,
    // Mine hit
    MineTrigger
}