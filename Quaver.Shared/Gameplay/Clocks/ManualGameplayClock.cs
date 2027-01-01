using System;
using Microsoft.Xna.Framework;

namespace Quaver.Shared.Gameplay.Clocks;

/// <summary>
///     Explicit map timestamps for simulations. No elapsed time or rate is applied implicitly.
/// </summary>
internal sealed class ManualGameplayClock : IGameplayClock
{
    public double RawTime { get; private set; }

    public double Rate
    {
        get;
        set
        {
            if (!double.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
        }
    } = 1;

    public void AdvanceTo(double time)
    {
        if (!double.IsFinite(time))
            throw new ArgumentOutOfRangeException(nameof(time));
        RawTime = time;
    }

    public void Update(GameTime gameTime) { }
}
