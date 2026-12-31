using System.ComponentModel.DataAnnotations;
using System.Linq;
using Wobble.Graphics;

namespace Quaver.Shared.Skinning.V2
{
    /// <summary>
    ///     Reusable 9-point anchor, offset, and layer configuration for placing top-level Skin V2 components.
    /// </summary>
    public sealed class SkinV2PlacementConfig
    {
        public const int MinLayer = -1000;
        public const int MaxLayer = 1000;

        [EnumDataType(typeof(Alignment))]
        public Alignment Anchor { get; set; } = Alignment.TopLeft;

        [Range(-4096, 4096)]
        public float OffsetX { get; set; }

        [Range(-4096, 4096)]
        public float OffsetY { get; set; }

        [Range(MinLayer, MaxLayer)]
        public int Layer { get; set; }

        public SkinV2PlacementConfig()
        {
        }

        public SkinV2PlacementConfig(Alignment anchor, float offsetX = 0, float offsetY = 0, int layer = 0)
        {
            Anchor = anchor;
            OffsetX = offsetX;
            OffsetY = offsetY;
            Layer = layer;
        }

        /// <summary>
        ///     Applies this anchor and offset to a drawable, optionally adding a layout-computed base offset.
        /// </summary>
        public void Apply(Drawable drawable, float baseOffsetX = 0, float baseOffsetY = 0)
        {
            drawable.Alignment = Anchor;
            drawable.Position = new ScalableVector2(baseOffsetX + OffsetX, baseOffsetY + OffsetY);
        }

        /// <summary>
        ///     Reorders the specified children inside <paramref name="container"/> by ascending <see cref="Layer"/>,
        ///     preserving their original relative order on ties.
        /// </summary>
        public static void ApplyLayerOrder(Container container,
            params (Drawable Drawable, SkinV2PlacementConfig Placement)[] items)
        {
            if (container == null || items == null || items.Length < 2)
                return;

            var ordered = items
                .Where(item => item.Drawable != null && item.Drawable.Parent == container && item.Placement != null)
                .OrderBy(item => item.Placement.Layer)
                .ToArray();

            foreach (var item in ordered)
            {
                container.Children.Remove(item.Drawable);
                container.Children.Add(item.Drawable);
            }
        }
    }
}
