using Quaver.API.Maps;
using Quaver.Shared.Online;

namespace Quaver.Shared.Screens.V2.Gameplay;

internal union GameplayScreenInfo(
    GameplayScreenInfo.Normal,
    GameplayScreenInfo.Coop,
    GameplayScreenInfo.Playtest,
    GameplayScreenInfo.Calibration,
    GameplayScreenInfo.Replay,
    GameplayScreenInfo.Spectate)
{
    internal record Normal(Qua Map);
    internal record Coop(Qua Map);

    internal record Playtest(Qua Map, double StartTime);

    internal record Calibration;

    internal record Replay(Qua Map, Replay ReplayData);

    internal record Spectate(SpectatorClient Client);
}