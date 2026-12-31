using Quaver.Shared.Screens.V2.Gameplay;

namespace Quaver.Shared.Gameplay.Playfields;

internal sealed class GameplayPlayfieldLayout(SkinV2GameplayPlayfieldConfig config)
{
    public int Padding { get; } = config.Padding;
}
