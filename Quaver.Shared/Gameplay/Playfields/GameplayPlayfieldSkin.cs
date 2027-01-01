using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.V2.Gameplay;
using Quaver.Shared.Skinning.V2;
using Wobble.Assets;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>
///     Resolves the selected mode once. The screen owns the texture lease.
/// </summary>
internal sealed class GameplayPlayfieldSkin
{
    public Color TimingLineColor { get; }
    public GameplayLaneSkin[] Lanes { get; }

    public static SkinV2GameplayLaneConfig[] ResolvePresets(GameplayMap map,
        SkinV2GameplayConfig config)
    {
        var regular = map.LaneCountWithoutScratch;
        var mode = $"{regular}K";
        config.Modes.TryGetValue(mode, out var normal);
        config.Modes.TryGetValue(mode + "+Scratch", out var scratch);
        // Use scratch iff map is scratch, and there is a scratch config defined
        var selected = map.HasScratchKey ? scratch ?? normal : normal;
        var lanes = new SkinV2GameplayLaneConfig[map.LaneCount];
        for (var i = 0; i < lanes.Length; i++)
        {
            // Scratch name or one of lane
            var name = i == regular ? selected?.Scratch : null;
            // Finds in selected one first
            if (string.IsNullOrEmpty(name) && selected?.Lanes != null && i < selected.Lanes.Count)
                name = selected.Lanes[i];
            // Selected one doesn't specify Lanes, so use normal mode
            if (string.IsNullOrEmpty(name) && i < regular && normal?.Lanes != null &&
                i < normal.Lanes.Count)
                name = normal.Lanes[i];

            // If anything we have default lane as fallback
            lanes[i] = name != null && config.LanePresets.TryGetValue(name, out var preset)
                ? preset
                : config.DefaultLane;
        }

        return lanes;
    }

    public GameplayPlayfieldSkin(SkinV2GameplayLaneConfig[] presets, SkinStoreV2Lease skin)
        : this(presets, skin.Config.Screens.Gameplay,
            path => TextureRegion.From(skin.LoadTexture(path, WobbleAssets.WhiteBox)))
    {
    }

    internal GameplayPlayfieldSkin(SkinV2GameplayLaneConfig[] presets, SkinV2GameplayConfig config,
        Func<string, TextureRegion> load)
    {
        TimingLineColor = SkinV2Color.Parse(config.Playfield.TimingLine.Color);
        var textures = new Dictionary<string, TextureRegion>();

        var rows = new Dictionary<GameplayTextureRow, GameplayTexture>();
        var resolved = new Dictionary<SkinV2GameplayLaneConfig, GameplayLaneSkin>();
        Lanes = new GameplayLaneSkin[presets.Length];
        for (var i = 0; i < presets.Length; i++)
        {
            var preset = presets[i];
            if (!resolved.TryGetValue(preset, out var lane))
            {
                lane = new GameplayLaneSkin(preset, config, LoadOnce);
                resolved.Add(preset, lane);
            }

            Lanes[i] = lane;
        }

        return;

        GameplayTexture LoadOnce(GameplayTextureRow row)
        {
            if (rows.TryGetValue(row, out var cached))
                return cached;

            var texture = row.Slice(LoadRegion(row.Path));
            rows.Add(row, texture);
            return texture;
        }

        TextureRegion LoadRegion(string path)
        {
            if (textures.TryGetValue(path, out var region))
                return region;

            region = load(path);
            textures.Add(path, region);
            return region;
        }
    }
}