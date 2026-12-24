using System;
using System.Collections.Generic;
using Quaver.API.Helpers;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Screens.Gameplay.Rulesets.Keys;
using Wobble.Graphics.Animations;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal sealed class SvIntegral
{
    /// <summary>
    ///     Used to Round TrackPosition from Long to Float
    /// </summary>
    private const float TrackRounding = 100;

    private ScrollGroup TimingGroup { get; }
    private Qua Map { get; }

    public SvIntegral(ScrollGroup timingGroup, Qua map)
    {
        TimingGroup = timingGroup;
        Map = map;
        // Initialize SV
        Populate();
        InitializePositionMarkers();
    }

    private List<SliderVelocityInfo> ScrollVelocityInfos { get; set; } = new();

    private List<ScrollSpeedFactorInfo> ScrollSpeedFactorInfos { get; set; } = new();

    /// <summary>
    ///     List of added hit object positions calculated from SV. Used for optimization
    /// </summary>
    public List<long> VelocityPositionMarkers { get; set; } = new List<long>();

    /// <summary>
    ///     Create SV-position points for computation optimization
    /// </summary>
    private void InitializePositionMarkers()
    {
        if (ScrollVelocityInfos.Count == 0)
            return;

        // Compute for Change Points
        var position = (long)(ScrollVelocityInfos[0].StartTime * TimingGroup.InitialScrollVelocity *
                              TrackRounding);
        VelocityPositionMarkers.Add(position);

        for (var i = 1; i < ScrollVelocityInfos.Count; i++)
        {
            var multiplier = ScrollVelocityInfos[i - 1].Multiplier;
            if (float.IsNaN(multiplier))
                multiplier = 0;
            position += (long)((ScrollVelocityInfos[i].StartTime -
                                ScrollVelocityInfos[i - 1].StartTime)
                               * multiplier * TrackRounding);
            VelocityPositionMarkers.Add(position);
        }
    }

    /// <summary>
    ///     Generates the actual list of scroll velocities used.
    ///     This combines the SVs in its own group + the SVs from the global SV group.
    /// </summary>
    private void Populate()
    {
        ScrollVelocityInfos = [.. TimingGroup.ScrollVelocities];
        ScrollSpeedFactorInfos = [.. TimingGroup.ScrollSpeedFactors];
        if (!ReferenceEquals(TimingGroup, Map.GlobalScrollGroup))
        {
            ScrollVelocityInfos.InsertSorted(Map.GlobalScrollGroup.ScrollVelocities);
            ScrollSpeedFactorInfos.InsertSorted(Map.GlobalScrollGroup.ScrollSpeedFactors);
        }
    }

    /// <summary>
    ///     Get Hit Object (End/Start) position from audio time
    /// </summary>
    /// <param name="time"></param>
    /// <returns></returns>
    public long GetPositionFromTime(double time)
    {
        var i = Math.Clamp(ScrollVelocityInfos.IndexAtTime((float)time) + 1, 0,
            ScrollVelocityInfos.Count);
        return GetPositionFromTime(time, i);
    }

    /// <summary>
    ///     Get Hit Object (End/Start) position from audio time and SV Index.
    ///     Index used for optimization
    /// </summary>
    /// <param name="time"></param>
    /// <param name="index"></param>
    /// <returns></returns>
    public long GetPositionFromTime(double time, int index)
    {
        if (index == 0)
        {
            // Time starts before the first SV point
            return (long)(time * TimingGroup.InitialScrollVelocity * TrackRounding);
        }

        index--;

        var curPos = VelocityPositionMarkers[index];
        var multiplier = ScrollVelocityInfos[index].Multiplier;
        if (float.IsNaN(multiplier))
            multiplier = 0;
        curPos += (long)((time - ScrollVelocityInfos[index].StartTime) *
                         multiplier *
                         TrackRounding);
        return curPos;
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
    public (long Min, long Max) GetBounds(int startTime, int endTime)
    {
        var first = ScrollVelocityInfos.IndexAtTime(startTime) + 1;
        var start = GetPositionFromTime(startTime, first);
        var end = GetPositionFromTime(endTime);
        var min = Math.Min(start, end);
        var max = Math.Max(start, end);
        for (var i = first; i < ScrollVelocityInfos.Count && ScrollVelocityInfos[i].StartTime < endTime; i++)
        {
            min = Math.Min(min, VelocityPositionMarkers[i]);
            max = Math.Max(max, VelocityPositionMarkers[i]);
        }

        return (min, max);
    }

    /// <summary>
    ///     Get SV direction changes between startTime and endTime.
    /// </summary>
    /// <param name="startTime"></param>
    /// <param name="endTime"></param>
    /// <returns></returns>
    public List<SVDirectionChange> GetSVDirectionChanges(double startTime, double endTime)
    {
        var changes = new List<SVDirectionChange>();

        // Find the first SV index.
        int i;
        for (i = 0; i < ScrollVelocityInfos.Count; i++)
        {
            if (startTime < ScrollVelocityInfos[i].StartTime)
                break;
        }

        bool forward;
        if (i == 0)
            forward = TimingGroup.InitialScrollVelocity >= 0;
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
            changes.Add(new SVDirectionChange
            {
                StartTime = ScrollVelocityInfos[i].StartTime,
                Position = VelocityPositionMarkers[i]
            });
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
            return TimingGroup.InitialScrollVelocity < 0;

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
        public long CurrentTrackPosition { get; private set; }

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
