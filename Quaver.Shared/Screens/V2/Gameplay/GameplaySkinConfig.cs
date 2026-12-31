using System.ComponentModel.DataAnnotations;
using Quaver.Shared.Skinning.V2;

namespace Quaver.Shared.Screens.V2.Gameplay
{
    public sealed class SkinV2GameplayReceptorConfig
    {
        [Required, SkinAssetPath]
        public string Path { get; set; } = "";

        [Range(0, 1024)]
        public int Padding { get; set; } = 0;
    }
    public sealed class SkinV2GameplayHitObjectConfig
    {
        [SkinAssetPath]
        public string Path { get; set; } = "";

        [Range(0, 1024)]
        public int Padding { get; set; } = 0;
    }
    public sealed class SkinV2GameplayPlayfieldConfig
    {
        [Range(0, 1024)]
        public int Padding { get; set; } = 0;
    }

    public sealed class SkinV2GameplayConfig
    {
        [Required]
        public SkinV2GameplayPlayfieldConfig Playfield { get; set; } = new();

        [Required]
        public SkinV2GameplayHitObjectConfig HitObject { get; set; } = new();
    }
}
