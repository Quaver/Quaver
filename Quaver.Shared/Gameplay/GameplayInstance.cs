using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.API.Maps;
using Quaver.Shared.Gameplay.Clocks;

namespace Quaver.Shared.Gameplay;

internal sealed class GameplayInstance(
    IGameplayClock clock,
    Qua map,
    IReadOnlyList<GameplayPlayer> players)
{
    public IGameplayClock Clock { get; } = clock;
    public Qua Map { get; } = map;
    public IReadOnlyList<GameplayPlayer> Players { get; } = players;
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