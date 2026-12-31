using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

internal sealed class PlayfieldPresentation(int noteCount)
{
    private NotePresentation[] Notes { get; } = new NotePresentation[noteCount];

    public ref readonly NotePresentation GetNote(
        GameplayHitObjectId id)
        => ref Notes[id.Value];

    public void Apply(JudgementResult result)
    {
        // Update visual state.
    }
}

internal struct NotePresentation
{
    public HitObjectState State;
    public double? HeldMsx;
}