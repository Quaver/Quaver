namespace Quaver.Shared.Gameplay.Clocks;

internal readonly record struct GameplayOffsets(
    double Global,
    double Local,
    double Online,
    double Visual) : IGameplayOffsetProvider
{
    public GameplayTime Calculate(double time, double rate)
    {
        var audioTime = time + Global * rate - Local - Online;
        var visualTime = audioTime + Visual * rate;

        return new GameplayTime(time, audioTime, visualTime);
    }
}