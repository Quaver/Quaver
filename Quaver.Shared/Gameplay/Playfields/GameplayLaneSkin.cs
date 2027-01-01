using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.Shared.Skinning.V2;
using Quaver.Shared.Screens.V2.Gameplay;
using static Quaver.Shared.Gameplay.Playfields.GameplayTextureRow;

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
    internal const int SnapCount = 9;
    private static readonly SkinColorAttribute ColorValidator = new();

    private readonly GameplayHitObjectOptions[,] options =
        new GameplayHitObjectOptions[4, SnapCount];

    public Color MissedTint { get; }
    public GameplayTexture ReceptorIdle { get; }
    public GameplayTexture ReceptorPressed { get; }
    public GameplayTexture? Lighting { get; }

    internal GameplayLaneSkin(SkinV2GameplayLaneConfig lane, SkinV2GameplayConfig config,
        Func<GameplayTextureRow, GameplayTexture> load)
    {
        var defaults = config.DefaultLane;
        // Dictionary entries can bypass individual YAML property validation.
        MissedTint = ParseTint(lane.MissedTint) ?? ParseTint(defaults.MissedTint) ?? Color.Gray;

        var empty = new GameplayTextureRow("");
        var idle = Receptor(lane.Receptor, false) ?? Receptor(defaults.Receptor, false) ?? empty;
        ReceptorIdle = load(idle);
        ReceptorPressed =
            load(Receptor(lane.Receptor, true) ?? Receptor(defaults.Receptor, true) ?? idle);
        if ((Select(lane.Lighting, 0) ?? Select(defaults.Lighting, 0)) is { } lighting)
            Lighting = load(lighting);

        var shared =
            new Dictionary<(GameplayTextureRow, GameplayTextureRow, GameplayTextureRow),
                GameplayHitObjectOptions>();
        for (var snap = 0; snap < SnapCount; snap++)
        {
            var note = Select(lane.Note?.Head, snap) ?? Select(defaults.Note?.Head, snap) ??
                Select(config.HitObject, snap) ?? empty;
            var mine = Select(lane.Mine?.Head, snap) ?? Select(defaults.Mine?.Head, snap) ?? note;
            var body = Select(lane.LongNote?.Body, snap) ??
                       Select(defaults.LongNote?.Body, snap) ?? empty;
            var tail = Select(lane.LongNote?.Tail, snap) ??
                       Select(defaults.LongNote?.Tail, snap) ?? empty;

            options[(int)HitObjectVisualType.Note, snap] = Resolve(note, empty, empty);
            options[(int)HitObjectVisualType.Mine, snap] = Resolve(mine, empty, empty);
            options[(int)HitObjectVisualType.LongNote, snap] = Resolve(
                Select(lane.LongNote?.Head, snap) ?? Select(defaults.LongNote?.Head, snap) ?? note,
                body, tail);
            options[(int)HitObjectVisualType.LongMine, snap] = Resolve(
                Select(lane.LongMine?.Head, snap) ?? Select(defaults.LongMine?.Head, snap) ?? mine,
                Select(lane.LongMine?.Body, snap) ?? Select(defaults.LongMine?.Body, snap) ?? body,
                Select(lane.LongMine?.Tail, snap) ?? Select(defaults.LongMine?.Tail, snap) ?? tail);
        }

        GameplayHitObjectOptions Resolve(GameplayTextureRow head, GameplayTextureRow body,
            GameplayTextureRow tail)
        {
            var key = (head, body, tail);
            if (shared.TryGetValue(key, out var value))
                return value;

            value = new GameplayHitObjectOptions(load(head), load(body), load(tail));
            shared.Add(key, value);
            return value;
        }
    }

    private static GameplayTextureRow? Receptor(SkinV2GameplayReceptorConfig? config, bool pressed)
    {
        if (config == null)
            return null;
        var path = pressed ? config.Pressed : config.Idle;
        return string.IsNullOrWhiteSpace(path)
            ? null
            : new GameplayTextureRow(path, config.Frames, Fps: config.Fps);
    }

    private static Color? ParseTint(string? value) =>
        value != null && ColorValidator.IsValid(value) ? SkinV2Color.Parse(value) : null;

    public GameplayHitObjectOptions GetHitObjectOptions(int snap, HitObjectVisualType type) =>
        options[(int)type, snap];

    public static HitObjectVisualType VisualType(HitObjectType type, bool isLongNote) => type switch
    {
        HitObjectType.Normal =>
            isLongNote ? HitObjectVisualType.LongNote : HitObjectVisualType.Note,
        HitObjectType.Mine => isLongNote ? HitObjectVisualType.LongMine : HitObjectVisualType.Mine,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}

internal sealed record GameplayHitObjectOptions(
    GameplayTexture Head,
    GameplayTexture Body,
    GameplayTexture Tail);
