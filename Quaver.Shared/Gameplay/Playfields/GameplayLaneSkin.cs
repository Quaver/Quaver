using System;
using System.Collections.Generic;
using Quaver.API.Enums;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

internal enum HitObjectVisualType
{
    Note,
    LongNote,
    Mine,
    LongMine
}

/// <summary>
///     Shared by lanes using the same preset. Frame lists are read-only after loading.
/// </summary>
internal sealed class GameplayLaneSkin
{
    private const int SnapCount = 9;

    private readonly GameplayHitObjectOptions[,] options =
        new GameplayHitObjectOptions[4, SnapCount];

    public TextureRegion ReceptorIdle { get; }
    public TextureRegion ReceptorPressed { get; }
    public TextureRegion? Lighting { get; }

    internal GameplayLaneSkin(SkinV2GameplayLaneConfig lane, SkinV2GameplayConfig config,
        Func<string, TextureRegion> load)
    {
        var defaults = config.DefaultLane;
        var idle = First(lane.Receptor?.Idle, defaults.Receptor?.Idle);
        var pressed = First(lane.Receptor?.Pressed, defaults.Receptor?.Pressed, idle);
        ReceptorIdle = load(idle);
        ReceptorPressed = pressed == idle ? ReceptorIdle : load(pressed);
        var lighting = First(lane.Lighting?.Path, defaults.Lighting?.Path);
        if (lighting.Length > 0)
            Lighting = load(lighting);

        var shared =
            new Dictionary<(string Head, string Body, string Tail), GameplayHitObjectOptions>();
        for (var snap = 0; snap < SnapCount; snap++)
        {
            var note = First(Path(lane.Note?.Head, snap), Path(defaults.Note?.Head, snap),
                Path(config.HitObject, snap));
            var mine = First(Path(lane.Mine?.Head, snap), Path(defaults.Mine?.Head, snap), note);
            var body = First(Path(lane.LongNote?.Body, snap), Path(defaults.LongNote?.Body, snap));
            var tail = First(Path(lane.LongNote?.Tail, snap), Path(defaults.LongNote?.Tail, snap));

            options[(int)HitObjectVisualType.Note, snap] = Resolve(note);
            options[(int)HitObjectVisualType.Mine, snap] = Resolve(mine);
            options[(int)HitObjectVisualType.LongNote, snap] = Resolve(
                First(Path(lane.LongNote?.Head, snap), Path(defaults.LongNote?.Head, snap), note),
                body, tail);
            options[(int)HitObjectVisualType.LongMine, snap] = Resolve(
                First(Path(lane.LongMine?.Head, snap), Path(defaults.LongMine?.Head, snap), mine),
                First(Path(lane.LongMine?.Body, snap), Path(defaults.LongMine?.Body, snap), body),
                First(Path(lane.LongMine?.Tail, snap), Path(defaults.LongMine?.Tail, snap), tail));
        }

        return;

        GameplayHitObjectOptions Resolve(string head, string body = "", string tail = "")
        {
            var key = (head, body, tail);
            if (shared.TryGetValue(key, out var value))
                return value;

            value = new GameplayHitObjectOptions([load(head)], [load(body)], [load(tail)]);
            shared.Add(key, value);

            return value;
        }
    }

    public GameplayHitObjectOptions GetHitObjectOptions(int snap, HitObjectVisualType type) =>
        options[(int)type, snap];

    public static HitObjectVisualType VisualType(HitObjectType type, bool isLongNote) => type switch
    {
        HitObjectType.Normal =>
            isLongNote ? HitObjectVisualType.LongNote : HitObjectVisualType.Note,
        HitObjectType.Mine => isLongNote ? HitObjectVisualType.LongMine : HitObjectVisualType.Mine,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static string First(string? value, string? fallback, string last = "") =>
        !string.IsNullOrWhiteSpace(value) ? value :
        !string.IsNullOrWhiteSpace(fallback) ? fallback : last;

    private static string Path(SkinV2GameplayTextureConfig? texture, int snap)
    {
        var paths = texture?.Snaps;
        return paths is { Count: > 0 }
            ? First(paths[Math.Min(snap, paths.Count - 1)], texture?.Path)
            : texture?.Path ?? "";
    }
}

internal sealed record GameplayHitObjectOptions(
    List<TextureRegion> Head,
    List<TextureRegion> Body,
    List<TextureRegion> Tail);