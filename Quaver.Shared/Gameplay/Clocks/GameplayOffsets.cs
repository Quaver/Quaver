using Quaver.Shared.Config;
using Wobble.Bindables;

namespace Quaver.Shared.Gameplay.Clocks;

internal readonly record struct GameplayOffsets(
    BindableInt Global,
    BindableInt Local,
    BindableInt Online,
    BindableInt Visual) : IGameplayOffsetProvider
{
    public static GameplayOffsets Default(BindableInt localOffset, BindableInt onlineOffset) =>
        new(ConfigManager.GlobalAudioOffset, localOffset, onlineOffset, ConfigManager.VisualOffset);

    public GameplayTime Calculate(double time, double rate)
    {
        var audioTime = time + Global.Value * rate - Local.Value - Online.Value;
        var visualTime = audioTime + Visual.Value * rate;

        return new GameplayTime(time, audioTime, visualTime);
    }
}