using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;

namespace Quaver.Shared.Screens.V2.Gameplay;

public sealed class SkinV2GameplayReceptorConfig
{
    [SkinAssetPath]
    public string Idle { get; set; } = "";

    [SkinAssetPath]
    public string Pressed { get; set; } = "";

    [Range(1, 1024)]
    public int Frames { get; set; } = 1;

    [Range(1, 1000)]
    public int Fps { get; set; } = 24;
}

public sealed class SkinV2GameplayTextureConfig
{
    [SkinAssetPath]
    public string Path { get; set; } = "";

    [Range(1, 1024)]
    public int Frames { get; set; } = 1;

    [Range(1, 9)]
    public int SnapRows { get; set; } = 1;

    [Range(1, 1000)]
    public int Fps { get; set; } = 24;

    /// <summary>
    ///     Optional texture paths in snap index order. Short lists repeat the last entry.
    /// </summary>
    public List<string> Snaps { get; set; } = [];
}

public sealed class SkinV2GameplayHitObjectConfig
{
    public SkinV2GameplayTextureConfig Head { get; set; } = new();
    public SkinV2GameplayTextureConfig Body { get; set; } = new();
    public SkinV2GameplayTextureConfig Tail { get; set; } = new();
}

public sealed class SkinV2GameplayLaneConfig
{
    [Range(1, QuaverGame.DesignWidth)]
    public int? Width { get; set; }

    [SkinColor]
    public string? MissedTint { get; set; }

    public SkinV2GameplayReceptorConfig Receptor { get; set; } = new();
    public SkinV2GameplayTextureConfig Lighting { get; set; } = new();
    public SkinV2GameplayHitObjectConfig Note { get; set; } = new();
    public SkinV2GameplayHitObjectConfig LongNote { get; set; } = new();
    public SkinV2GameplayHitObjectConfig Mine { get; set; } = new();
    public SkinV2GameplayHitObjectConfig LongMine { get; set; } = new();
}

public sealed class SkinV2GameplayModeConfig
{
    public List<string> Lanes { get; set; } = [];
    public string Scratch { get; set; } = "";
}

public sealed class SkinV2GameplayPlayfieldConfig
{
    [Range(0, 1024)]
    public int Padding { get; set; }

    [Range(1, QuaverGame.DesignWidth)]
    public int LaneWidth { get; set; } = 64;

    [Range(0, 1024)]
    public int LaneSpacing { get; set; }

    /// <summary>
    ///     Distance from the exit edge in 1080p design units.
    /// </summary>
    [Range(0, QuaverGame.DesignHeight)]
    public int HitPosition { get; set; } = 120;
}

public sealed class SkinV2GameplayConfig
{
    [Required, ConfigEditable]
    public SkinV2GameplayPlayfieldConfig Playfield { get; set; } = new();

    // Retain the original single head texture as the last fallback.
    [Required, ConfigEditable]
    public SkinV2GameplayTextureConfig HitObject { get; set; } = new();

    [Required, ConfigEditable]
    public SkinV2GameplayLaneConfig DefaultLane { get; set; } = new() { MissedTint = "#808080" };

    [Required, ConfigEditable]
    public Dictionary<string, SkinV2GameplayLaneConfig> LanePresets { get; set; } = new();

    [Required, ConfigEditable]
    public Dictionary<string, SkinV2GameplayModeConfig> Modes { get; set; } = new();
}