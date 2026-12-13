using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Quaver.Shared.Assets
{
    /// <summary>
    ///     Utilities for preparing straight-alpha spritesheet textures for bilinear sampling.
    /// </summary>
    internal static class AtlasTextureHelper
    {
        /// <summary>
        ///     Copies RGB from neighboring visible pixels into adjacent fully transparent (A == 0) pixels.
        ///     This prevents bilinear filtering with <see cref="BlendState.NonPremultiplied"/> from
        ///     interpolating toward transparent black (0, 0, 0, 0) and creating dark 1px fringes along sprite edges.
        /// </summary>
        internal static void BleedTransparentEdges(Texture2D? texture, int passes = 2)
        {
            if (texture == null || texture.IsDisposed || texture.Format != SurfaceFormat.Color ||
                texture.Width <= 0 || texture.Height <= 0 || passes <= 0)
            {
                return;
            }

            var width = texture.Width;
            var height = texture.Height;
            var pixels = new Color[width * height];
            texture.GetData(pixels);

            var hasColor = new bool[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
                hasColor[i] = pixels[i].A > 0;

            var updates = new List<(int Index, Color Color)>();
            var modified = false;

            for (var pass = 0; pass < passes; pass++)
            {
                updates.Clear();

                for (var y = 0; y < height; y++)
                {
                    var rowOffset = y * width;
                    for (var x = 0; x < width; x++)
                    {
                        var index = rowOffset + x;
                        if (hasColor[index])
                            continue;

                        var r = 0;
                        var g = 0;
                        var b = 0;
                        var totalWeight = 0;

                        var minY = y > 0 ? y - 1 : 0;
                        var maxY = y < height - 1 ? y + 1 : height - 1;
                        var minX = x > 0 ? x - 1 : 0;
                        var maxX = x < width - 1 ? x + 1 : width - 1;

                        for (var ny = minY; ny <= maxY; ny++)
                        {
                            var neighborRow = ny * width;
                            for (var nx = minX; nx <= maxX; nx++)
                            {
                                var neighborIndex = neighborRow + nx;
                                if (!hasColor[neighborIndex])
                                    continue;

                                var neighbor = pixels[neighborIndex];
                                var weight = neighbor.A > 0 ? neighbor.A : 1;
                                r += neighbor.R * weight;
                                g += neighbor.G * weight;
                                b += neighbor.B * weight;
                                totalWeight += weight;
                            }
                        }

                        if (totalWeight <= 0)
                            continue;

                        var half = totalWeight / 2;
                        var bled = new Color(
                            (byte) ((r + half) / totalWeight),
                            (byte) ((g + half) / totalWeight),
                            (byte) ((b + half) / totalWeight),
                            (byte) 0);
                        updates.Add((index, bled));
                    }
                }

                if (updates.Count == 0)
                    break;

                for (var i = 0; i < updates.Count; i++)
                {
                    var (index, color) = updates[i];
                    pixels[index] = color;
                    hasColor[index] = true;
                }

                modified = true;
            }

            if (modified)
                texture.SetData(pixels);
        }
    }
}
