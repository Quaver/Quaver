namespace Quaver.Shared.Gameplay.Playfields;

internal readonly record struct NotePresentation(HitObjectState State, double? HeldTime = null)
{
    /// <summary>
    ///     Clip a held LN at visual time. A dropped LN keeps its release position on the track.
    ///     The timing group clamps the result to the note's lifetime.
    /// </summary>
    public double GetBodyStartTime(double startTime, double visualTime, bool shrinkOnHold = true) =>
        !shrinkOnHold ? startTime :
        State is HitObjectState.Holding ? visualTime : HeldTime ?? startTime;
}