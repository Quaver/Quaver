using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.Xna.Framework;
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
        ///     Applies this anchor and offset to a drawable while keeping it fully inside <paramref name="containerSize"/>.
        /// </summary>
        public void ApplyClamped(Drawable drawable, Vector2 containerSize, float baseOffsetX = 0, float baseOffsetY = 0)
        {
            var baseOffset = new Vector2(baseOffsetX, baseOffsetY);
            var clampedOffset = ClampOffsetWithin(containerSize, new Vector2(drawable.Width, drawable.Height),
                Anchor, new Vector2(OffsetX, OffsetY), baseOffset);

            drawable.Alignment = Anchor;
            drawable.Position = new ScalableVector2(baseOffset.X + clampedOffset.X, baseOffset.Y + clampedOffset.Y);
        }

        /// <summary>
        ///     Clamps a placement offset so an object remains fully inside its anchor container.
        /// </summary>
        public static Vector2 ClampOffsetWithin(Vector2 containerSize, Vector2 objectSize, Alignment anchor,
            Vector2 offset, Vector2 baseOffset, bool round = false)
        {
            var (alignX, alignY) = GetAlignmentScales(anchor);

            return new Vector2(
                ClampAxis(containerSize.X, objectSize.X, alignX, offset.X, baseOffset.X, round),
                ClampAxis(containerSize.Y, objectSize.Y, alignY, offset.Y, baseOffset.Y, round));
        }

        private static float ClampAxis(float containerSize, float objectSize, float alignScale,
            float offset, float baseOffset, bool round)
        {
            var free = containerSize - objectSize;
            float minPosition;
            float maxPosition;
            if (free >= 0)
            {
                minPosition = -free * alignScale;
                maxPosition = free * (1f - alignScale);
            }
            else
            {
                minPosition = 0f;
                maxPosition = 0f;
            }

            var minOffset = minPosition - baseOffset;
            var maxOffset = maxPosition - baseOffset;
            if (!round)
                return MathHelper.Clamp(offset, minOffset, maxOffset);

            var rounded = MathF.Round(offset);
            var ceilMin = MathF.Ceiling(minOffset);
            var floorMax = MathF.Floor(maxOffset);
            return ceilMin <= floorMax
                ? MathHelper.Clamp(rounded, ceilMin, floorMax)
                : MathHelper.Clamp(offset, minOffset, maxOffset);
        }

        private static (float AlignX, float AlignY) GetAlignmentScales(Alignment anchor)
        {
            var alignX = anchor switch
            {
                Alignment.TopLeft or Alignment.MidLeft or Alignment.BotLeft => 0f,
                Alignment.TopCenter or Alignment.MidCenter or Alignment.BotCenter => 0.5f,
                _ => 1f
            };
            var alignY = anchor switch
            {
                Alignment.TopLeft or Alignment.TopCenter or Alignment.TopRight => 0f,
                Alignment.MidLeft or Alignment.MidCenter or Alignment.MidRight => 0.5f,
                _ => 1f
            };
            return (alignX, alignY);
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
