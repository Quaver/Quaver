using System;
using Quaver.API.Enums;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>
///     Per-view judgement state, independent of visibility and drawable lifetimes.
/// </summary>
internal sealed class GameplayPlayfieldPresentation(int noteCount)
{
    private readonly NotePresentation[] notes = new NotePresentation[noteCount];

    public ref readonly NotePresentation GetNote(GameplayHitObjectId id) => ref notes[id.Value];

    /// <summary>
    ///     Clear before replaying judgements from the beginning after a seek.
    /// </summary>
    public void Reset() => Array.Clear(notes);

    public void Apply(JudgementResult result)
    {
        ref var note = ref notes[result.HitObject.Id.Value];
        note = result.JudgementType switch
        {
            JudgementType.Press => new NotePresentation(HitObjectState.Holding),
            JudgementType.Whole => new NotePresentation(HitObjectState.Missed),
            JudgementType.Hit when result.IsTimeout => new NotePresentation(HitObjectState.Missed),
            JudgementType.Release when result is
                    { IsTimeout: false, Judgement: Judgement.Miss or Judgement.Okay } =>
                new NotePresentation(HitObjectState.Missed, result.JudgementTime),
            // A triggered mine, a tapped early miss and a timed-out release all disappear.
            JudgementType.Hit or JudgementType.Release or JudgementType.MineTrigger =>
                new NotePresentation(HitObjectState.Complete),
            _ => throw new ArgumentOutOfRangeException(nameof(result))
        };
    }

    /// <summary>
    ///     Avoided mines pass the receptor without producing a score judgement.
    /// </summary>
    public void ExpireMine(GameplayHitObjectId id) =>
        notes[id.Value] = new NotePresentation(HitObjectState.Missed);
}