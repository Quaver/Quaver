using Microsoft.Xna.Framework;

namespace Quaver.Shared.Gameplay.Clocks;

internal interface IGameplayClock
{
    double Time { get; }
    double Rate { get; }
    void Update(GameTime gameTime);
}