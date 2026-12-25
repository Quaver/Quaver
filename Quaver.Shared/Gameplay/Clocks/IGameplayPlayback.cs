namespace Quaver.Shared.Gameplay.Clocks;

/// <summary>
///     Playback controls for a clock that owns the transport. Play also resumes after Pause.
/// </summary>
public interface IGameplayPlayback
{
    void Play();

    void Pause();

    /// <summary>
    ///     Set raw map time in milliseconds, preserving the current play/pause state.
    /// </summary>
    void Seek(double time);

    /// <summary>
    ///     Set a positive playback multiplier without changing the current map time.
    /// </summary>
    void SetRate(double rate);
}
