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

internal sealed class SvIntegral
{
    private const float LegacyScale = 100;
    private readonly List<SliderVelocityInfo> scrollVelocityInfos;
    private readonly List<ScrollSpeedFactorInfo> scrollSpeedFactorInfos;
    private readonly float initialVelocity;
    private readonly double[] markers = [];
    private readonly long[]? legacyMarkers;

    public SvIntegral(ScrollGroup group, Qua map,
        SvIntegrationMode mode = SvIntegrationMode.Standard)
    {
        initialVelocity = group.InitialScrollVelocity;
        scrollVelocityInfos = [.. group.ScrollVelocities];
        scrollSpeedFactorInfos = [.. group.ScrollSpeedFactors];
        if (!ReferenceEquals(group, map.GlobalScrollGroup))
        {
            scrollVelocityInfos.InsertSorted(map.GlobalScrollGroup.ScrollVelocities);
            scrollSpeedFactorInfos.InsertSorted(map.GlobalScrollGroup.ScrollSpeedFactors);
        }

        var count = scrollVelocityInfos.Count;
        if (mode == SvIntegrationMode.Legacy)
            legacyMarkers = new long[count];
        else
            markers = new double[count];

        for (var i = 0; i < count; i++)
        {
            var time = scrollVelocityInfos[i].StartTime;
            var start = i == 0 ? 0f : scrollVelocityInfos[i - 1].StartTime;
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
        var multiplier = scrollVelocityInfos[next - 1].Multiplier;
        return float.IsNaN(multiplier) ? 0 : multiplier;
    }

    private double Marker(int index) => legacyMarkers == null
        ? markers[index]
        : legacyMarkers[index] / (double)LegacyScale;

    private int NextIndex(double time)
    {
        // SV timestamps are floats. Round down for Standard so a future marker stays excluded.
        var query = (float)time;
        if (legacyMarkers == null && query > time)
            query = MathF.BitDecrement(query);
        return scrollVelocityInfos.IndexAtTime(query) + 1;
    }

    public double GetPositionFromTime(double time) => GetPositionFromTime(time, NextIndex(time));

    private double GetPositionFromTime(double time, int next)
    {
        var start = next == 0 ? 0 : scrollVelocityInfos[next - 1].StartTime;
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
        sfIndex = Math.Min(sfIndex, scrollSpeedFactorInfos.Count - 1);
        if (sfIndex < 0)
            return 1;

        var sf = scrollSpeedFactorInfos[sfIndex];
        if (sfIndex == scrollSpeedFactorInfos.Count - 1)
            return sf.Multiplier;
        var nextSf = scrollSpeedFactorInfos[sfIndex + 1];
        return EasingFunctions.Linear(sf.Multiplier, nextSf.Multiplier,
            ((float)time - sf.StartTime) / (nextSf.StartTime - sf.StartTime));
    }

    public ScrollNote PrepareNote(int startTime, int endTime)
    {
        var first = NextIndex(startTime);
        var start = GetPositionFromTime(startTime, first);
        if (startTime == endTime)
            return new ScrollNote(startTime, endTime, start, start, []);

        var last = NextIndex(endTime);
        var end = GetPositionFromTime(endTime, last);
        List<ScrollTurn>? turns = null;
        var direction = Math.Sign(Velocity(first));
        for (var i = first; i < last; i++)
        {
            var time = scrollVelocityInfos[i].StartTime;
            if (time >= endTime)
                break;

            // A stop preserves the previous direction until scrolling resumes.
            var next = Math.Sign(Velocity(i + 1));
            if (next == 0)
                continue;
            if (direction != 0 && direction != next)
            {
                var position = Marker(i);
                (turns ??= []).Add(new ScrollTurn(time, position, position, position));
            }

            direction = next;
        }

        return new ScrollNote(startTime, endTime, start, end, turns?.ToArray() ?? []);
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
        for (i = 0; i < scrollVelocityInfos.Count; i++)
        {
            if (time < scrollVelocityInfos[i].StartTime)
                break;
        }

        i--;

        // Find index of the last non-zero SV.
        for (; i >= 0; i--)
        {
            // ReSharper disable once CompareOfFloatsByEqualityOperator
            if (scrollVelocityInfos[i].Multiplier != 0)
                break;
        }

        if (i == -1)
            return initialVelocity < 0;

        return scrollVelocityInfos[i].Multiplier < 0;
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
            NextSvIndex = FindNextIndex(SvIntegral.scrollVelocityInfos, NextSvIndex, time);
            NextSfIndex = FindNextIndex(SvIntegral.scrollSpeedFactorInfos, NextSfIndex, time);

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
