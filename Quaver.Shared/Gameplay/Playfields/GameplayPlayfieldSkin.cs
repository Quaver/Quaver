using System.Collections.Generic;
using Quaver.API.Enums;
using Quaver.Shared.Skinning.V2;
using Wobble.Assets;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

internal delegate GameplayHitObjectOptions HitObjectSkinResolver(int laneCountWithoutScratch,
    bool hasScratchKey, int lane, int snap, HitObjectType type);

/// <summary>
///     Caches shared frames for one skin and key count. The screen owns the skin lease.
/// </summary>
internal sealed class GameplayPlayfieldSkin(
    int laneCountWithoutScratch,
    bool hasScratchKey,
    HitObjectSkinResolver resolve)
{
    private readonly
        Dictionary<(int Lane, int Snap, HitObjectType Type),
            GameplayHitObjectOptions> cache = new();

    public GameplayPlayfieldSkin(int laneCountWithoutScratch, bool hasScratchKey,
        SkinStoreV2Lease skin)
        : this(laneCountWithoutScratch, hasScratchKey, CreateResolver(skin))
    {
    }

    public GameplayHitObjectOptions GetHitObjectOptions(int lane, int snap,
        HitObjectType type)
    {
        var key = (lane, snap, type);
        if (!cache.TryGetValue(key, out var options))
        {
            options = resolve(laneCountWithoutScratch, hasScratchKey, lane, snap, type);
            cache.Add(key, options);
        }

        return options;
    }

    private static HitObjectSkinResolver CreateResolver(SkinStoreV2Lease skin)
    {
        // The current config provides a single head texture for all lanes and snaps.
        var path = skin.Config.Screens.Gameplay.HitObject.Path;
        var head = TextureRegion.From(skin.LoadTexture(path, WobbleAssets.WhiteBox));
        var placeholder = TextureRegion.From(WobbleAssets.WhiteBox);
        var options =
            new GameplayHitObjectOptions(new([head]), new([placeholder]), new([placeholder]));
        return (_, _, _, _, _) => options;
    }
}

internal sealed record GameplayHitObjectOptions(
    GameplayHitObjectHeadOptions Head,
    GameplayHitObjectBodyOptions Body,
    GameplayHitObjectTailOptions Tail);

internal sealed record GameplayHitObjectHeadOptions(List<TextureRegion> Textures);

internal sealed record GameplayHitObjectBodyOptions(List<TextureRegion> Textures);

internal sealed record GameplayHitObjectTailOptions(List<TextureRegion> Textures);