using System;

namespace Quaver.Shared.Gameplay.Playfields.TimingGroups.Scroll;

internal readonly record struct ScrollTurn(double Time, double Position, double SuffixMin, double SuffixMax);

internal readonly struct ScrollNote
{
    public readonly int StartTime;
    public readonly int EndTime;
    public readonly double Start;
    public readonly double End;
    private readonly ScrollTurn[] turns;
    public bool IsEndReversed { get; init; }

    public ScrollNote(int startTime, int endTime, double start, double end, ScrollTurn[] turns)
    {
        StartTime = startTime;
        EndTime = endTime;
        Start = start;
        End = end;
        this.turns = turns;

        var min = end;
        var max = end;
        for (var i = turns.Length - 1; i >= 0; i--)
        {
            var turn = turns[i];
            min = Math.Min(min, turn.Position);
            max = Math.Max(max, turn.Position);
            turns[i] = turn with { SuffixMin = min, SuffixMax = max };
        }
    }

    public (double Min, double Max) BoundsFrom(double time, double position)
    {
        // The first remaining turn already includes the tail and every later turn.
        var low = 0;
        var high = time <= StartTime ? 0 : turns.Length;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (turns[mid].Time <= time)
                low = mid + 1;
            else
                high = mid;
        }

        var min = low < turns.Length ? turns[low].SuffixMin : End;
        var max = low < turns.Length ? turns[low].SuffixMax : End;
        return (Math.Min(position, min), Math.Max(position, max));
    }
}
