using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Gameplay.Playfields.TimingLines;

/// <summary>
///     Project the default group's sorted slice once for all lanes. Equal positions
///     are adjacent even under negative SSF and should only contribute opacity once.
/// </summary>
internal sealed class TimingLineProjection
{
    private readonly List<float> positions = [];
    public IReadOnlyList<float> Positions => positions;

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    public void Update(PlayfieldVisibilityTracker tracker, double pixelsPerMsx, bool enabled)
    {
        positions.Clear();
        var lines = tracker.VisibleTimingLines;
        if (!enabled || lines.IsEmpty)
            return;

        var first = (float)(tracker.GetTimingLinePosition(lines[0]) * pixelsPerMsx);
        positions.Add(first);
        // Zero SSF can collapse the entire map onto the receptor.
        if (first == (float)(tracker.GetTimingLinePosition(lines[^1]) * pixelsPerMsx))
            return;

        foreach (var line in lines[1..])
        {
            var position = (float)(tracker.GetTimingLinePosition(line) * pixelsPerMsx);
            if (position != positions[^1])
                positions.Add(position);
        }
    }
}

/// <summary>
///     Lane-local segments share the projection but inherit their own lane's transform.
/// </summary>
internal sealed class TimingLineRenderer : Container
{
    private readonly Color color;
    private readonly float thickness;
    private readonly int direction;
    private readonly float visibleTop;
    private readonly float visibleBottom;
    private int activeCount;

    public TimingLineRenderer(GameplayLaneLayout lane, GameplayPlayfieldLayout layout, Color color)
    {
        DrawIfOffScreen = true;
        (visibleTop, visibleBottom) = layout.VisibleRange(lane);
        this.color = color;
        thickness = layout.TimingLineThickness;
        direction = lane.Direction == ScrollDirection.Down ? -1 : 1;
        X = lane.TimingLineX;
        Width = lane.TimingLineWidth;
        Y = lane.HitPositionY + layout.TimingLineOffsetY;
    }

    public void Synchronize(IReadOnlyList<float> positions)
    {
        var count = 0;
        foreach (var position in positions)
        {
            var top = direction * position - thickness / 2;
            if (Y + top + thickness <= visibleTop || Y + top >= visibleBottom)
                continue;

            if (count == Children.Count)
            {
                _ = new Sprite
                {
                    Parent = this,
                    Width = Width,
                    Height = thickness,
                    Tint = color,
                    UpdateWhenInvisible = false
                };
            }

            var line = Children[count++];
            line.Y = top;
            line.Visible = true;
        }

        for (var i = count; i < activeCount; i++)
            Children[i].Visible = false;
        activeCount = count;
    }
}
