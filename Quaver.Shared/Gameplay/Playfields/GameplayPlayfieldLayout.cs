using System.Collections.Generic;
using Quaver.API.Enums;
using Quaver.Shared.Screens.V2.Gameplay;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

internal sealed class GameplayPlayfieldLayout(
    SkinStoreV2Lease skin,
    SkinV2GameplayPlayfieldConfig config)
{
    public SkinStoreV2Lease Skin { get; } = skin;
    public SkinV2GameplayPlayfieldConfig Config { get; } = config;

    public GameplayHitObjectOptions CreateHitObjectOptions(int keyCount, int lane, int snap,
        HitObjectType type)
    {
        throw new System.NotImplementedException();
    }
}

internal sealed record GameplayHitObjectOptions(
    GameplayHitObjectHeadOptions Head,
    GameplayHitObjectBodyOptions Body,
    GameplayHitObjectTailOptions Tail);

internal class GameplayHitObjectTailOptions
{
    public List<TextureRegion> Textures { get; }
}

internal class GameplayHitObjectBodyOptions
{
    public List<TextureRegion> Textures { get; }
}

internal class GameplayHitObjectHeadOptions
{
    public List<TextureRegion> Textures { get; }
}