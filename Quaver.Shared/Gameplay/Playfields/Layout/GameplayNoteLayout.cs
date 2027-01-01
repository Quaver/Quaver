using Quaver.Shared.Screens.V2.Gameplay;

namespace Quaver.Shared.Gameplay.Playfields.Layout;

internal readonly record struct GameplayNoteLayout(
    GameplaySpritePlacement Head,
    GameplaySpritePlacement Body,
    GameplaySpritePlacement Tail,
    bool DrawLongNoteEnd,
    bool ShrinkOnHold)
{
    public GameplayNoteLayout(SkinV2GameplayHitObjectConfig? local,
        SkinV2GameplayHitObjectConfig? defaults)
        : this(GameplaySpritePlacement.Resolve(local?.Head, defaults?.Head),
            GameplaySpritePlacement.Resolve(local?.Body, defaults?.Body),
            GameplaySpritePlacement.Resolve(local?.Tail, defaults?.Tail),
            local?.DrawLongNoteEnd ?? defaults?.DrawLongNoteEnd ?? true,
            local?.ShrinkOnHold ?? defaults?.ShrinkOnHold ?? true)
    {
    }
}