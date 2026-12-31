using System;
using System.Collections.Generic;
using System.Diagnostics;
using Quaver.API.Enums;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.API.Maps.Processors.Scoring.Data;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class JudgementProcessor(
    HitObjectManager hitObjectManager,
    ScoreProcessorKeys scoreProcessor,
    GameplayInputLayout layout)
{
    public event Action<JudgementResult>? JudgementApplied;
    public event Action<GameplayHitObjectId>? MineExpired;
    private HitObjectManager HitObjectManager { get; } = hitObjectManager;
    private ScoreProcessorKeys ScoreProcessor { get; } = scoreProcessor;
    private GameplayInputLayout Layout { get; } = layout;

    private GameplayInputState LastGameplayInputState { get; set; }
    private int PreviousTime { get; set; }

    private List<JudgementResult> PendingJudgements { get; } = [];

    public void AdvanceTo(int time)
    {
        for (int lane = 0; lane < HitObjectManager.Map.LaneCount; lane++)
        {
            ProcessMissedHits(lane, time);
            ProcessMissedReleases(lane, time);
            if (Layout.IsLanePressed(LastGameplayInputState, lane))
                ProcessHeldMines(lane, time);
            else
                ProcessExpiredMines(lane, time);
        }

        FlushJudgements();

        PreviousTime = time;
    }

    private void FlushJudgements()
    {
        if (PendingJudgements.Count == 0)
            return;

        if (PendingJudgements.Count > 1)
            PendingJudgements.Sort(JudgementResult.PendingJudgementComparer);

        foreach (var result in PendingJudgements)
            SubmitJudgement(result);

        PendingJudgements.Clear();
    }


    public void HandleInput(GameplayInputFrame frame)
    {
        var currentState = frame.State;
        for (int binding = 0; binding < Layout.BindingCount; binding++)
        {
            bool wasPressed = LastGameplayInputState.Pressed(binding);
            bool pressed = currentState.Pressed(binding);

            if (wasPressed == pressed)
                continue;

            var lane = Layout.GetLane(binding);

            /* Asymmetric behaviour here: consider two scratch bindings K1 and K2
                 Frame 1: K1 down, K2 up
                 Frame 2: K1 up  , K2 down
                 If there's an LN to be held,
                 Frame 2 would hold the next one: K1 does nothing, K2 presses.
                 But for reverse situation (K1 up, K2 down -> K1 down, K2 up)
                 It would cause: K1 presses, K2 releases immediately.
               The old judgement logic does this too, so I'm keeping this behaviour for now.
             */
            if (pressed)
                HandlePress(lane, frame.AudioTime);
            else
                HandleRelease(lane, frame.AudioTime);
        }

        FlushJudgements();

        LastGameplayInputState = currentState;
    }

    private void QueueJudgement(JudgementResult judgementResult)
    {
        PendingJudgements.Add(judgementResult);
    }

    private void SubmitJudgement(JudgementResult result)
    {
        switch (result.JudgementType)
        {
            case JudgementType.Hit:
            case JudgementType.Press:
            case JudgementType.MineTrigger:
                Apply(KeyPressType.Press);
                break;
            case JudgementType.Release:
                Apply(KeyPressType.Release);
                break;
            case JudgementType.Whole:
                // Missing the head also scores the tail, without a separate release input.
                Apply(KeyPressType.Press);
                Apply(KeyPressType.Release);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(result));
        }

        JudgementApplied?.Invoke(result);
        return;

        void Apply(KeyPressType part)
        {
            var isRelease = part == KeyPressType.Release;
            var isMine = result.JudgementType == JudgementType.MineTrigger;
            var hasInput = !result.IsTimeout &&
                           !(isRelease && result.JudgementType is JudgementType.Whole);

            ScoreProcessor.CalculateScore(result.Judgement, isRelease, isMine);
            ScoreProcessor.Stats.Add(new HitStat(
                hasInput && !isMine ? HitStatType.Hit : HitStatType.Miss,
                hasInput ? part : KeyPressType.None,
                result.HitObject.Info,
                (int)result.JudgementTime,
                result.Judgement,
                hasInput && result.HitError is { } error ? (int)error : int.MinValue,
                ScoreProcessor.Accuracy,
                ScoreProcessor.Health));
        }
    }

    /// <summary>
    ///     Removes mines that are moved past while pressed
    /// </summary>
    /// <remarks>PRE: the said lane is pressed</remarks>
    /// <param name="lane"></param>
    /// <param name="time"></param>
    private void ProcessHeldMines(int lane, int time)
    {
        double marvWindow = ScoreProcessor.JudgementWindow[Judgement.Marv];
        while (HitObjectManager.PeekMine(lane) is { } mine)
        {
            var info = mine.Info;
            Debug.Assert(info.Type is HitObjectType.Mine);
            var endTime = info.IsLongNote ? info.EndTime : info.StartTime;

            // Haven't reached yet
            if (time < info.StartTime - marvWindow)
                break;

            // Such notes must have been already handled by ProcessExpiredMines()
            if (PreviousTime >= endTime + marvWindow)
            {
                HitObjectManager.CompleteMine(lane);
                MineExpired?.Invoke(mine.Id);
                continue;
            }

            HitObjectManager.CompleteMine(lane);

            var hitTime = Math.Max(PreviousTime, info.StartTime - marvWindow);
            QueueJudgement(new JudgementResult(mine, JudgementType.MineTrigger, Judgement.Miss,
                hitTime, hitTime));
        }
    }

    /// <summary>
    ///     Removes mines that are moved past while not pressed
    /// </summary>
    /// <remarks>PRE: the said lane is not pressed</remarks>
    /// <param name="lane"></param>
    /// <param name="time"></param>
    private void ProcessExpiredMines(int lane, int time)
    {
        double marvWindow = ScoreProcessor.JudgementWindow[Judgement.Marv];
        while (HitObjectManager.PeekMine(lane) is { } mine)
        {
            var info = mine.Info;
            Debug.Assert(info.Type is HitObjectType.Mine);
            var endTime = info.IsLongNote ? info.EndTime : info.StartTime;

            // Haven't reached yet
            if (time <= endTime + marvWindow)
                break;

            HitObjectManager.CompleteMine(lane);
            MineExpired?.Invoke(mine.Id);
        }
    }

    private void ProcessMissedReleases(int lane, int time)
    {
        // The release window. (Window * Multiplier)
        double window = ScoreProcessor.JudgementWindow[Judgement.Okay] *
                        ScoreProcessor.WindowReleaseMultiplier[Judgement.Okay];
        var missedReleaseJudgement = ScoreProcessor.Windows.LNMissJudgement ?? Judgement.Good;

        while (HitObjectManager.PeekHeld(lane) is { } held)
        {
            var judgementTime = held.Info.EndTime + window;

            if (time <= judgementTime)
                return;

            HitObjectManager.Release(lane);
            QueueJudgement(new JudgementResult(
                held, JudgementType.Release, missedReleaseJudgement, judgementTime, null));
        }
    }

    private void ProcessMissedHits(int lane, int time)
    {
        double okayWindow = ScoreProcessor.JudgementWindow[Judgement.Okay];
        while (HitObjectManager.PeekHit(lane) is { } hit)
        {
            var info = hit.Info;
            Debug.Assert(info.Type is HitObjectType.Normal);
            var judgementTime = info.StartTime + okayWindow;
            if (time <= judgementTime)
                break;

            HitObjectManager.CompleteHit(lane);
            var judgementType = info.IsLongNote ? JudgementType.Whole : JudgementType.Hit;
            QueueJudgement(new JudgementResult(hit, judgementType, Judgement.Miss,
                judgementTime, null));
        }
    }

    private void HandleRelease(int lane, int time)
    {
        if (HitObjectManager.PeekHeld(lane) is not { } held)
            return;

        var info = held.Info;
        Debug.Assert(info.Type is HitObjectType.Normal && info.IsLongNote);

        // Get Judgement and references
        var hitDifference = info.EndTime - time;
        var judgement = ScoreProcessor.CalculateScore(hitDifference, KeyPressType.Release, false);

        if (judgement is Judgement.Ghost)
            judgement = Judgement.Miss;

        HitObjectManager.Release(lane);

        QueueJudgement(new JudgementResult(held, JudgementType.Release, judgement, time, time));
    }

    private void HandlePress(int lane, int time)
    {
        if (HitObjectManager.PeekHit(lane) is not { } hit)
            return;

        var info = hit.Info;
        Debug.Assert(info.Type is HitObjectType.Normal);

        // Get Judgement and references
        var hitDifference = info.StartTime - time;
        var judgement = ScoreProcessor.CalculateScore(hitDifference, KeyPressType.Press, false);

        if (judgement is Judgement.Ghost)
            return;

        if (judgement is Judgement.Miss)
        {
            HitObjectManager.CompleteHit(lane);
            var judgementType = info.IsLongNote ? JudgementType.Whole : JudgementType.Hit;
            QueueJudgement(new JudgementResult(hit, judgementType, Judgement.Miss, time, time));
        }
        else
        {
            if (info.IsLongNote)
                HitObjectManager.Hold(lane);
            else
                HitObjectManager.CompleteHit(lane);

            var judgementType = info.IsLongNote ? JudgementType.Press : JudgementType.Hit;
            QueueJudgement(new JudgementResult(hit, judgementType, judgement, time, time));
        }
    }
}