namespace Quaver.Shared.Gameplay.Clocks;

public interface IGameplayPlayback
{
    void Play();

    void Pause();

    void Seek(double time);

    void SetRate(double rate);
}