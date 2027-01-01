using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups;

/// <summary>Signed distances from the receptor, before screen scaling and scroll direction.</summary>
internal readonly record struct NotePosition(double Start, double End);

/// <summary>Remaining head and tail offsets and the ordered extent of the entire body.</summary>
internal readonly record struct LongNoteGeometry(double Start, double End, double Min, double Max,
    bool IsEndReversed = false);

internal interface ITimingGroupTracker
{
    void AdvanceTo(double visualTime, double baseRadius);

    /// <summary>Uses the last visual time. For a tap both endpoints coincide.</summary>
    NotePosition GetPosition(GameplayHitObjectId id);

    /// <summary>Clip the body at fromTime (map milliseconds), clamped to the note's lifetime.</summary>
    LongNoteGeometry GetLongNoteGeometry(GameplayHitObjectId id, double fromTime);
}
