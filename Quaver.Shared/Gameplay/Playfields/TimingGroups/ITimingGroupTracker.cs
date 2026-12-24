using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups;

/// <summary>Signed distances from the receptor, before screen scaling and scroll direction.</summary>
internal readonly record struct NotePosition(double Start, double End);

internal interface ITimingGroupTracker
{
    void AdvanceTo(double visualTime, double baseRadius);

    /// <summary>Uses the last visual time. For a tap both endpoints coincide.</summary>
    NotePosition GetPosition(GameplayHitObjectId id);
}
