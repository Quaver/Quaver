using Quaver.API.Maps;
using Quaver.Shared.Online;

namespace Quaver.Shared.Screens.V2.Gameplay;

internal interface IGameplayScreenInfo
{
    internal record Normal(Qua Map) : IGameplayScreenInfo;

    internal record Coop(Qua Map) : IGameplayScreenInfo;

    internal record Playtest(Qua Map, double StartTime) : IGameplayScreenInfo;

    internal record Calibration : IGameplayScreenInfo;

    internal record Replay(Qua Map, Replay ReplayData) : IGameplayScreenInfo;

    internal record Spectate(SpectatorClient Client) : IGameplayScreenInfo;
}