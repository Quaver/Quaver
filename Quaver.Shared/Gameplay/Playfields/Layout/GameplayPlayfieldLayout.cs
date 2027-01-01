using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.Gameplay.Rulesets.Keys.Playfield;
using Quaver.Shared.Screens.V2.Gameplay;

namespace Quaver.Shared.Gameplay.Playfields.Layout;

internal sealed class GameplayPlayfieldLayout
{
    public const int Height = QuaverGame.DesignHeight;
    public GameplayTransform Transform { get; }
    public float Width { get; }
    public float TimingLineOffsetY { get; }
    public float TimingLineThickness { get; }
    public GameplayLaneLayout[] Lanes { get; }

    public GameplayPlayfieldLayout(SkinV2GameplayConfig skin,
        IReadOnlyList<SkinV2GameplayLaneConfig> lanes, ScrollDirection direction)
    {
        var config = skin.Playfield;
        Transform = GameplayTransform.Resolve(config, null, in GameplayTransform.Identity);
        TimingLineOffsetY = config.TimingLine.OffsetY;
        TimingLineThickness = config.TimingLine.Thickness;
        var halfGap = config.TimingLine.FillLaneSpacing ? config.LaneSpacing / 2f : 0;
        var directions = ScrollDirectionHelper.ExpandScrollDirections(lanes.Count, direction);
        Lanes = new GameplayLaneLayout[lanes.Count];

        var x = config.Padding;
        for (var i = 0; i < lanes.Count; i++)
        {
            var width = lanes[i].Width ?? skin.DefaultLane.Width ?? config.LaneWidth;
            if (width is < 1 or > QuaverGame.DesignWidth)
                width = config.LaneWidth;
            // HitPosition measures inward from the exit edge. Convert it once to
            // lane-local Y so later offsets always use the same screen axes.
            var hitY = directions[i] == ScrollDirection.Down
                ? Height - config.HitPosition
                : config.HitPosition;
            var left = i > 0 && directions[i - 1] == directions[i] ? halfGap : 0;
            var right = i + 1 < lanes.Count && directions[i + 1] == directions[i] ? halfGap : 0;
            Lanes[i] = new GameplayLaneLayout(x, width, hitY, directions[i], lanes[i],
                skin.DefaultLane, left, right);
            x += width;
            if (i + 1 < lanes.Count)
                x += config.LaneSpacing;
        }

        Width = x + config.Padding;
    }

    /// <summary>
    ///     Project the design viewport into the lane before culling. Allow a full screen
    ///     on either side because the host positions the playfield horizontally.
    /// </summary>
    public (float Top, float Bottom) VisibleRange(GameplayLaneLayout lane)
    {
        var top = float.PositiveInfinity;
        var bottom = float.NegativeInfinity;
        Include(-QuaverGame.DesignWidth, 0);
        Include(-QuaverGame.DesignWidth, Height);
        Include(QuaverGame.DesignWidth, 0);
        Include(QuaverGame.DesignWidth, Height);
        return (top, bottom);

        void Include(float x, float y)
        {
            var point = Transform.ToLocal(new Vector2(x, y), new Vector2(Width, Height));
            point.X -= lane.X;
            var local = lane.Transform.ToLocal(point, new Vector2(lane.Width, Height));
            top = Math.Min(top, local.Y);
            bottom = Math.Max(bottom, local.Y);
        }
    }

    /// <summary>
    ///     All lanes share a symmetric tracker window. Use the farthest viewport
    ///     edge plus the largest sprite or line overhang. The playfield converts
    ///     this distance to track units using the current scroll speed.
    /// </summary>
    public float GetVisibilityDistance(GameplayPlayfieldSkin skin)
    {
        var distance = 0f;
        var lineMargin = Math.Abs(TimingLineOffsetY) + TimingLineThickness / 2;
        for (var i = 0; i < Lanes.Length; i++)
        {
            var hitY = Lanes[i].HitPositionY;
            var (top, bottom) = VisibleRange(Lanes[i]);
            var margin = Math.Max(lineMargin, Lanes[i].NoteExtent(skin.Lanes[i]));
            distance = Math.Max(distance, Math.Max(hitY - top, bottom - hitY) + margin);
        }
        return distance;
    }
}
