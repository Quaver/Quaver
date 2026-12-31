using System;
using System.Collections.Generic;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.Gameplay.Rulesets.Keys.Playfield;
using Quaver.Shared.Screens.V2.Gameplay;

namespace Quaver.Shared.Gameplay.Playfields;

internal readonly record struct GameplayLaneLayout(
    float X,
    float Width,
    float HitPositionY,
    ScrollDirection Direction)
{
    public float MsxToPixel(double msx, double pixelsPerMsx) =>
        (float)(msx * (Direction == ScrollDirection.Down ? -pixelsPerMsx : pixelsPerMsx));
}

internal sealed class GameplayPlayfieldLayout
{
    public const int Height = QuaverGame.DesignHeight;
    public float Width { get; }
    public float VisibilityDistance { get; }
    public GameplayLaneLayout[] Lanes { get; }

    public GameplayPlayfieldLayout(SkinV2GameplayConfig skin,
        IReadOnlyList<SkinV2GameplayLaneConfig> lanes, ScrollDirection direction)
    {
        var config = skin.Playfield;
        var directions = ScrollDirectionHelper.ExpandScrollDirections(lanes.Count, direction);
        Lanes = new GameplayLaneLayout[lanes.Count];
        var x = config.Padding;
        for (var i = 0; i < lanes.Count; i++)
        {
            var width = lanes[i].Width ?? skin.DefaultLane.Width ?? config.LaneWidth;
            if (width is < 1 or > QuaverGame.DesignWidth)
                width = config.LaneWidth;
            var hitY = directions[i] == ScrollDirection.Down
                ? Height - config.HitPosition
                : config.HitPosition;
            Lanes[i] = new GameplayLaneLayout(x, width, hitY, directions[i]);
            VisibilityDistance =
                Math.Max(VisibilityDistance, Math.Max(hitY, Height - hitY) + width);
            x += width;
            if (i + 1 < lanes.Count)
                x += config.LaneSpacing;
        }

        Width = x + config.Padding;
    }
}