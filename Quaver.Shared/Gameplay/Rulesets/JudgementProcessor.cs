using System;
using System.Diagnostics;
using Quaver.API.Enums;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.API.Maps.Processors.Scoring.Data;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class JudgementProcessor(
    HitObjectManager hitObjectManager,
    ScoreProcessorKeys scoreProcessor)
{
    private HitObjectManager HitObjectManager { get; } = hitObjectManager;
    private ScoreProcessorKeys ScoreProcessor { get; } = scoreProcessor;

    private GameplayInputState LastGameplayInputState { get; set; }
    private int PreviousTime { get; set; }

    public void AdvanceTo(int time)
    {
        for (int lane = 0; lane < HitObjectManager.Map.KeyCount; lane++)
        {
            ProcessMissedHits(lane, time);
            ProcessMissedReleases(lane, time);
            ProcessExpiredMines(lane, time);
            ProcessHeldMines(lane, time);
        }

        PreviousTime = time;
    }

    public void HandleInput(GameplayInputFrame frame)
    {
        var currentState = frame.State;
        for (int lane = 0; lane < HitObjectManager.Map.KeyCount; lane++)
        {
            bool wasPressed = LastGameplayInputState.Pressed(lane);
            bool pressed = currentState.Pressed(lane);
            if (!wasPressed && pressed)
                HandlePress(lane, frame.AudioTime);
            else if (wasPressed && !pressed)
                HandleRelease(lane, frame.AudioTime);
        }

        LastGameplayInputState = currentState;
    }

    private void SubmitJudgement(JudgementResult judgementResult)
    {
        throw new System.NotImplementedException();
    }


    private void ProcessHeldMines(int lane, int time)
    {
        if (!LastGameplayInputState.Pressed(lane))
            return;

        var marvWindow = ScoreProcessor.JudgementWindow[Judgement.Marv];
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
                continue;
            }

            HitObjectManager.CompleteMine(lane);

            var hitTime = Math.Max(PreviousTime, info.StartTime - marvWindow);
            SubmitJudgement(new JudgementResult(mine, JudgementType.MineTrigger, Judgement.Miss,
                hitTime));
        }
    }

    private void ProcessExpiredMines(int lane, int time)
    {
        if (LastGameplayInputState.Pressed(lane))
            return;

        var marvWindow = ScoreProcessor.JudgementWindow[Judgement.Marv];
        while (HitObjectManager.PeekMine(lane) is { } mine)
        {
            var info = mine.Info;
            Debug.Assert(info.Type is HitObjectType.Mine);
            var endTime = info.IsLongNote ? info.EndTime : info.StartTime;

            // Haven't reached yet
            if (time <= endTime + marvWindow)
                break;

            HitObjectManager.CompleteMine(lane);
        }
    }

    private void ProcessMissedReleases(int lane, int time)
    {
        if (HitObjectManager.PeekHeld(lane) is not { } held)
            return;

        var info = held.Info;
        // The release window. (Window * Multiplier)
        var window = ScoreProcessor.JudgementWindow[Judgement.Okay] *
                     ScoreProcessor.WindowReleaseMultiplier[Judgement.Okay];
        var missedReleaseJudgement = ScoreProcessor.Windows.LNMissJudgement ?? Judgement.Good;

        if (time <= info.EndTime + window)
            return;

        HitObjectManager.Release(lane);
        SubmitJudgement(new JudgementResult(
            held, JudgementType.Release, missedReleaseJudgement, null));
    }

    private void ProcessMissedHits(int lane, int time)
    {
        var okayWindow = ScoreProcessor.JudgementWindow[Judgement.Okay];
        while (HitObjectManager.PeekHit(lane) is { } hit)
        {
            var info = hit.Info;
            Debug.Assert(info.Type is HitObjectType.Normal);
            if (time <= info.StartTime + okayWindow)
                break;

            HitObjectManager.CompleteHit(lane);
            var judgementType = info.IsLongNote ? JudgementType.Whole : JudgementType.Hit;
            SubmitJudgement(new JudgementResult(hit, judgementType, Judgement.Miss, null));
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

        SubmitJudgement(new JudgementResult(held, JudgementType.Release, judgement, time));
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
            SubmitJudgement(new JudgementResult(hit, judgementType, Judgement.Miss, time));
        }
        else
        {
            if (info.IsLongNote)
                HitObjectManager.Hold(lane);
            else
                HitObjectManager.CompleteHit(lane);

            var judgementType = info.IsLongNote ? JudgementType.Press : JudgementType.Hit;
            SubmitJudgement(new JudgementResult(hit, judgementType, judgement, time));
        }
    }
}