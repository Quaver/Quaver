using System;
using System.Linq;
using Quaver.Shared.Gameplay.Playfields.Culling;
using Quaver.Shared.Gameplay.Playfields.TimingGroups;
using Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;
using Quaver.Shared.Gameplay.Playfields.TimingLines;
using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

/// <summary>
/// Spatial candidates only. The playfield decides whether a judged note should still be drawn.
/// Positions and the base radius use the same units as SvIntegral.
/// </summary>
internal sealed class PlayfieldVisibilityTracker : IVisibilitySink
{
    private readonly ITimingGroupTracker[] otherGroups;
    private readonly ScrollGroupTracker defaultGroup;
    private readonly TimingLineTracker lines;

    // Sparse set indexed by map-wide ID. Swap removal does not preserve draw order.
    private readonly int[] slots;
    private readonly GameplayHitObjectId[] active;
    private int count;

    public ReadOnlySpan<GameplayHitObjectId> VisibleNotes => active.AsSpan(0, count);
    public ReadOnlySpan<Point<double>> VisibleTimingLines => lines.Visible;
    public event Action<GameplayHitObjectId>? Entered;
    public event Action<GameplayHitObjectId>? Exited;

    internal PlayfieldVisibilityTracker(ScrollGroupIndex defaultIndex,
        ITimingGroupIndex[] otherIndices,
        TimingLineIndex lineIndex, int noteCount)
    {
        slots = new int[noteCount];
        active = new GameplayHitObjectId[noteCount];
        defaultGroup = new ScrollGroupTracker(defaultIndex, this);
        otherGroups = [.. otherIndices.Select(index => index.CreateTracker(this))];
        lines = lineIndex.CreateTracker();
    }

    public void AdvanceTo(double visualTime, double baseRadius)
    {
        if (double.IsNaN(baseRadius) || baseRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(baseRadius));

        defaultGroup.AdvanceTo(visualTime, baseRadius);
        lines.AdvanceTo(defaultGroup.Window);
        foreach (var group in otherGroups)
            group.AdvanceTo(visualTime, baseRadius);
    }

    void IVisibilitySink.SetVisible(GameplayHitObjectId id, bool visible)
    {
        var slot = slots[id.Value];
        var present = slot < count && active[slot] == id;
        if (present == visible)
            return;

        if (visible)
        {
            slots[id.Value] = count;
            active[count++] = id;
            Entered?.Invoke(id);
        }
        else
        {
            var last = active[--count];
            active[slot] = last;
            slots[last.Value] = slot;
            Exited?.Invoke(id);
        }
    }
}