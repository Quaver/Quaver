using System;
using System.Collections.Generic;
using Quaver.API.Helpers;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Wobble.Graphics.Animations;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal enum SvIntegrationMode
{
    Standard,
    Legacy
}

internal readonly record struct SvDirectionChange(double StartTime, double Position);

internal sealed class SvIntegral
{
    private const float LegacyScale = 100;
    private readonly List<SliderVelocityInfo> ScrollVelocityInfos;
    private readonly List<ScrollSpeedFactorInfo> ScrollSpeedFactorInfos;
    private readonly float initialVelocity;
    private readonly double[] markers = [];
    private readonly long[]? legacyMarkers;

    public SvIntegral(ScrollGroup group, Qua map, SvIntegrationMode mode = SvIntegrationMode.Standard)
    {
        initialVelocity = group.InitialScrollVelocity;
        ScrollVelocityInfos = [.. group.ScrollVelocities];
        ScrollSpeedFactorInfos = [.. group.ScrollSpeedFactors];
        if (!ReferenceEquals(group, map.GlobalScrollGroup))
        {
            ScrollVelocityInfos.InsertSorted(map.GlobalScrollGroup.ScrollVelocities);
            ScrollSpeedFactorInfos.InsertSorted(map.GlobalScrollGroup.ScrollSpeedFactors);
        }

        var count = ScrollVelocityInfos.Count;
        if (mode == SvIntegrationMode.Legacy)
            legacyMarkers = new long[count];
        else
            markers = new double[count];

        for (var i = 0; i < count; i++)
        {
            var time = ScrollVelocityInfos[i].StartTime;
            var start = i == 0 ? 0f : ScrollVelocityInfos[i - 1].StartTime;
            var velocity = Velocity(i);
            if (legacyMarkers != null)
            {
                // V1 builds markers in float and truncates each segment before addition.
                var delta = (long)((time - start) * velocity * LegacyScale);
                legacyMarkers[i] = (i == 0 ? 0L : legacyMarkers[i - 1]) + delta;
            }
            else
                markers[i] = (i == 0 ? 0d : markers[i - 1]) + ((double)time - start) * velocity;
        }
    }

    private float Velocity(int next)
    {
        if (next == 0)
            return initialVelocity;
        var multiplier = ScrollVelocityInfos[next - 1].Multiplier;
        return float.IsNaN(multiplier) ? 0 : multiplier;
    }

    private double Marker(int index) => legacyMarkers == null
        ? markers[index]
        : legacyMarkers[index] / (double)LegacyScale;

    private int NextIndex(double time)
    {
        if (legacyMarkers != null)
            return ScrollVelocityInfos.IndexAtTime((float)time) + 1;

        // Preserve sub-float times immediately before a change.
        var low = 0;
        var high = ScrollVelocityInfos.Count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (ScrollVelocityInfos[mid].StartTime <= time)
                low = mid + 1;
            else
                high = mid;
        }

        return low;
    }

    public double GetPositionFromTime(double time) => GetPositionFromTime(time, NextIndex(time));

    private double GetPositionFromTime(double time, int next)
    {
        var start = next == 0 ? 0 : ScrollVelocityInfos[next - 1].StartTime;
        var delta = (time - start) * Velocity(next);
        if (legacyMarkers == null)
            return (next == 0 ? 0 : markers[next - 1]) + delta;

        // V1 queries use double for the partial segment, then add in fixed point.
        var position = (next == 0 ? 0L : legacyMarkers[next - 1]) + (long)(delta * LegacyScale);
        return position / (double)LegacyScale;
    }

    /// <summary>
    ///     Returns the scroll speed factor at that time on <see cref="sfIndex"/>.
    ///     The factor is lerped with the next factor, unless it is already the last.
    /// </summary>
    /// <param name="time"></param>
    /// <param name="sfIndex"></param>
    /// <returns></returns>
    private float GetScrollSpeedFactorFromTime(double time, int sfIndex)
    {
        sfIndex = Math.Min(sfIndex, ScrollSpeedFactorInfos.Count - 1);
        if (sfIndex < 0)
            return 1;

        var sf = ScrollSpeedFactorInfos[sfIndex];
        if (sfIndex == ScrollSpeedFactorInfos.Count - 1)
            return sf.Multiplier;
        var nextSf = ScrollSpeedFactorInfos[sfIndex + 1];
        return EasingFunctions.Linear(sf.Multiplier, nextSf.Multiplier,
            ((float)time - sf.StartTime) / (nextSf.StartTime - sf.StartTime));
    }

    // A piecewise linear path can only have interior extrema at SV markers.
    public (double Min, double Max) GetBounds(int startTime, int endTime)
    {
        var first = NextIndex(startTime);
        var start = GetPositionFromTime(startTime, first);
        var end = GetPositionFromTime(endTime);
        var min = Math.Min(start, end);
        var max = Math.Max(start, end);
        for (var i = first; i < ScrollVelocityInfos.Count && ScrollVelocityInfos[i].StartTime < endTime; i++)
        {
            min = Math.Min(min, Marker(i));
            max = Math.Max(max, Marker(i));
        }

        return (min, max);
    }

    /// <summary>
    ///     Get SV direction changes between startTime and endTime.
    /// </summary>
    /// <param name="startTime"></param>
    /// <param name="endTime"></param>
    /// <returns></returns>
    public List<SvDirectionChange> GetSVDirectionChanges(double startTime, double endTime)
    {
        var changes = new List<SvDirectionChange>();

        // Find the first SV index.
        int i;
        for (i = 0; i < ScrollVelocityInfos.Count; i++)
        {
            if (startTime < ScrollVelocityInfos[i].StartTime)
                break;
        }

        bool forward;
        if (i == 0)
            forward = initialVelocity >= 0;
        else
            forward = ScrollVelocityInfos[i - 1].Multiplier >= 0;

        // Loop over SV changes between startTime and endTime.
        for (; i < ScrollVelocityInfos.Count && endTime >= ScrollVelocityInfos[i].StartTime; i++)
        {
            var multiplier = ScrollVelocityInfos[i].Multiplier;
            // ReSharper disable once CompareOfFloatsByEqualityOperator
            if (multiplier == 0)
                // Zero speed means we're staying in the same spot.
                continue;

            if (forward == (multiplier > 0))
                // The direction hasn't changed.
                continue;

            forward = multiplier > 0;
            changes.Add(new SvDirectionChange(ScrollVelocityInfos[i].StartTime, Marker(i)));
        }

        return changes;
    }

    /// <summary>
    ///     Returns true if the playfield is going backwards at the given time.
    /// </summary>
    /// <param name="time"></param>
    /// <returns></returns>
    public bool IsSVNegative(double time)
    {
        // Find the SV index at time.
        int i;
        for (i = 0; i < ScrollVelocityInfos.Count; i++)
        {
            if (time < ScrollVelocityInfos[i].StartTime)
                break;
        }

        i--;

        // Find index of the last non-zero SV.
        for (; i >= 0; i--)
        {
            // ReSharper disable once CompareOfFloatsByEqualityOperator
            if (ScrollVelocityInfos[i].Multiplier != 0)
                break;
        }

        if (i == -1)
            return initialVelocity < 0;

        return ScrollVelocityInfos[i].Multiplier < 0;
    }

    public Tracker CreateTracker() => new(this);

    public sealed class Tracker(SvIntegral svIntegral)
    {
        private SvIntegral SvIntegral { get; } = svIntegral;

        private int NextSvIndex { get; set; }
        private int NextSfIndex { get; set; }

        public float CurrentScrollSpeedFactor { get; private set; } = 1;

        /// <summary>
        ///     Current position of the receptors
        /// </summary>
        public double CurrentTrackPosition { get; private set; }

        /// <summary>
        ///     Updates the track position and scroll speed factor in either time direction.
        /// </summary>
        public void AdvanceTo(double time)
        {
            NextSvIndex = FindNextIndex(SvIntegral.ScrollVelocityInfos, NextSvIndex, time);
            NextSfIndex = FindNextIndex(SvIntegral.ScrollSpeedFactorInfos, NextSfIndex, time);

            CurrentScrollSpeedFactor =
                SvIntegral.GetScrollSpeedFactorFromTime(time, NextSfIndex - 1);
            CurrentTrackPosition = SvIntegral.GetPositionFromTime(time, NextSvIndex);
        }

        // Find the first point strictly after time, starting from the previous frame's index.
        private static int FindNextIndex<T>(List<T> points, int index, double time)
            where T : IStartTime
        {
            while (index < points.Count && time >= points[index].StartTime)
                index++;

            while (index > 0 && time < points[index - 1].StartTime)
                index--;

            return index;
        }
    }
}
