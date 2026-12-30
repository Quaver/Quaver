using System.ComponentModel.DataAnnotations;
using Wobble.Graphics;

namespace Quaver.Shared.Skinning.V2
{
    /// <summary>
    ///     Reusable 9-point anchor and offset configuration for placing top-level Skin V2 components.
    /// </summary>
    public sealed class SkinV2PlacementConfig
    {
        [EnumDataType(typeof(Alignment))]
        public Alignment Anchor { get; set; } = Alignment.TopLeft;

        [Range(-4096, 4096)]
        public float OffsetX { get; set; }

        [Range(-4096, 4096)]
        public float OffsetY { get; set; }

        public SkinV2PlacementConfig()
        {
        }

        public SkinV2PlacementConfig(Alignment anchor, float offsetX = 0, float offsetY = 0)
        {
            Anchor = anchor;
            OffsetX = offsetX;
            OffsetY = offsetY;
        }

        /// <summary>
        ///     Applies this anchor and offset to a drawable, optionally adding a layout-computed base offset.
        /// </summary>
        public void Apply(Drawable drawable, float baseOffsetX = 0, float baseOffsetY = 0)
        {
            drawable.Alignment = Anchor;
            drawable.Position = new ScalableVector2(baseOffsetX + OffsetX, baseOffsetY + OffsetY);
        }
    }
}
