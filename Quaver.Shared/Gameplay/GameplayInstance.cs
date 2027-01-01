using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Clocks;

namespace Quaver.Shared.Gameplay;

internal sealed class GameplayInstance(
    IGameplayClock clock,
    IReadOnlyList<GameplayPlayer> players)
{
    private IGameplayClock Clock { get; } = clock;
    private IReadOnlyList<GameplayPlayer> Players { get; } = players;
    public GameplayState State { get; private set; }

    public void Update(GameTime gameTime)
    {
        if (State != GameplayState.Running)
            return;
        Clock.Update(gameTime);
        foreach (var player in Players)
        {
            player.Update(Clock.RawTime, Clock.Rate);
        }
    }
}