using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>
///     One selected row of a sprite sheet. Horizontal cells are animation frames.
/// </summary>
internal readonly record struct GameplayTextureRow(
    string Path,
    int Frames = 1,
    int SnapRows = 1,
    int Row = 0,
    int Fps = 24)
{
    public static GameplayTextureRow? Select(SkinV2GameplayTextureConfig? config, int snap)
    {
        if (config == null)
            return null;

        var paths = config.Snaps;
        var separate = paths is { Count: > 0 } ? paths[Math.Min(snap, paths.Count - 1)] : null;
        var path = string.IsNullOrWhiteSpace(separate) ? config.Path : separate;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        // An explicit per-snap file is a single horizontal strip.
        var rows = string.IsNullOrWhiteSpace(separate) ? Math.Clamp(config.SnapRows, 1, 9) : 1;
        return new GameplayTextureRow(path, config.Frames, rows, Math.Min(snap, rows - 1),
            config.Fps);
    }

    public Rectangle FrameBounds(Rectangle source, int frame)
    {
        var width = source.Width / Frames;
        var height = source.Height / SnapRows;
        return new Rectangle(source.X + frame * width, source.Y + Row * height, width, height);
    }

    public GameplayTexture Slice(TextureRegion source)
    {
        // Missing assets can resolve to the single-pixel fallback.
        if (Frames is < 1 or > 1024 || Fps is < 1 or > 1000 || source.Width < Frames ||
            source.Height < SnapRows || source.Width % Frames != 0 ||
            source.Height % SnapRows != 0 ||
            (Frames == 1 && SnapRows == 1))
            return new GameplayTexture([source], 1);

        var frames = new TextureRegion[Frames];
        for (var i = 0; i < frames.Length; i++)
            frames[i] = new TextureRegion(source.Texture, FrameBounds(source.SourceRectangle, i));

        return new GameplayTexture(frames, Fps);
    }
}

internal sealed record GameplayTexture(TextureRegion[] Frames, int Fps)
{
    public Rectangle FrameBounds => Frames[0].SourceRectangle;

    public int FrameAt(double visualTime)
    {
        if (Frames.Length == 1)
            return 0;

        var index = (int)(Math.Floor(visualTime * Fps / 1000) % Frames.Length);
        return index < 0 ? index + Frames.Length : index;
    }
}

/// <summary>
///     Samples the playfield clock so culling, pooling and seeking never restart the animation.
/// </summary>
internal class GameplaySprite : Sprite
{
    private GameplayTexture? current;
    private int frame;

    /// <returns>
    ///     True when switching textures, so the caller can refit the image to its lane.
    /// </returns>
    public bool Sample(GameplayTexture texture, double visualTime)
    {
        var index = texture.FrameAt(visualTime);
        var changedTexture = !ReferenceEquals(current, texture);
        if (!changedTexture && frame == index)
            return false;

        current = texture;
        frame = index;
        Region = texture.Frames[index];
        return changedTexture;
    }
}