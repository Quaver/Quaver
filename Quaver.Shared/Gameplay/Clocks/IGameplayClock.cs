using Microsoft.Xna.Framework;

namespace Quaver.Shared.Gameplay.Clocks;

internal interface IGameplayClock
{
    double RawTime { get; }
    double Rate { get; }
    void Update(GameTime gameTime);
}