using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;

namespace Quaver.Shared.Screens.V2.Gameplay;

public class SkinV2GameplayTransformConfig
{
    /// <summary>
    ///     Editable displacement limit on either axis, matching Skin V2 placement controls.
    ///     A sprite may be positioned outside the 1920 × 1080 design area.
    /// </summary>
    internal const int MaxOffset = 4096;

    /// <summary>
    ///     Positive values move the sprite to the right.
    /// </summary>
    [Range(-MaxOffset, MaxOffset)]
    public float? OffsetX { get; set; }

    /// <summary>
    ///     Positive values move the sprite down, including on upscroll lanes.
    /// </summary>
    [Range(-MaxOffset, MaxOffset)]
    public float? OffsetY { get; set; }
    /// <summary>
    ///     Fraction of the fitted width aligned with the lane center plus OffsetX.
    ///     Zero aligns the left edge, 0.5 the center and one the right edge.
    /// </summary>
    [Range(0, 1)]
    public float? OriginX { get; set; }

    /// <summary>
    ///     Fraction of the fitted image height aligned with the target plus OffsetY.
    ///     Zero aligns the top, 0.5 the center and one the bottom. Applies to receptors,
    ///     heads and tails. A long note body stretches between its track extrema.
    /// </summary>
    [Range(0, 1)]
    public float? OriginY { get; set; }

    [Range(0, 4096)]
    public float? ScaleX { get; set; }
    [Range(0, 4096)]
    public float? ScaleY { get; set; }

    /// <summary>Clockwise degrees around the origin.</summary>
    [Range(-360, 360)]
    public float? RotationDegree { get; set; }
}

public class SkinV2GameplaySpriteConfig : SkinV2GameplayTransformConfig
{
    public bool? FlipOnUpscroll { get; set; }
}

public sealed class SkinV2GameplayReceptorConfig : SkinV2GameplaySpriteConfig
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

public sealed class SkinV2GameplayTextureConfig : SkinV2GameplaySpriteConfig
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
    /// <summary>
    ///     Hide the tail independently of the held body's clipping behaviour.
    /// </summary>
    public bool? DrawLongNoteEnd { get; set; }
    public bool? ShrinkOnHold { get; set; }

    public SkinV2GameplayTextureConfig Head { get; set; } = new();
    public SkinV2GameplayTextureConfig Body { get; set; } = new();
    public SkinV2GameplayTextureConfig Tail { get; set; } = new();
}

public sealed class SkinV2GameplayLaneConfig : SkinV2GameplayTransformConfig
{
    [Range(1, QuaverGame.DesignWidth)]
    public int? Width { get; set; }

    [Range(0, 1024)]
    public float? NotePadding { get; set; }

    public SkinV2GameplayTransformConfig HitLighting { get; set; } = new();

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

public sealed class SkinV2GameplayTimingLineConfig
{
    [SkinColor]
    public string Color { get; set; } = "#FFFFFF80";

    [Range(0, 128)]
    public float Thickness { get; set; } = 2;

    /// <summary>
    ///     Vertical displacement of the line center from the judgement position.
    /// </summary>
    [Range(-SkinV2GameplayTransformConfig.MaxOffset, SkinV2GameplayTransformConfig.MaxOffset)]
    public float OffsetY { get; set; }

    /// <summary>
    ///     Extend each line halfway into the gap to an adjacent lane scrolling the same way.
    /// </summary>
    public bool FillLaneSpacing { get; set; } = true;
}

public sealed class SkinV2GameplayPlayfieldConfig : SkinV2GameplayTransformConfig
{
    [Required]
    public SkinV2GameplayTimingLineConfig TimingLine { get; set; } = new();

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