using System.Collections.Generic;
using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.API.Replays;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class JudgementProcessor(
    HitObjectManager hitObjectManager,
    ScoreProcessor scoreProcessor)
{
    private HitObjectManager HitObjectManager { get; } = hitObjectManager;
    private ScoreProcessor ScoreProcessor { get; } = scoreProcessor;

    private GameplayInputState LastGameplayInputState { get; set; }
    private double PreviousTime { get; set; }

    public void AdvanceTo(double time)
    {
        ProcessMissedHits(time);
        ProcessMissedReleases(time);
        ProcessHeldMines(time);
        ProcessExpiredMines(time);

        PreviousTime = time;
    }

    public void HandleInput(GameplayInputFrame frame)
    {
        var currentState = frame.State;
        for (int lane = 0; lane < HitObjectManager.Map.GetKeyCount(); lane++)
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


    private void ProcessHeldMines(double time)
    {
        throw new System.NotImplementedException();
    }

    private void ProcessExpiredMines(double time)
    {
        throw new System.NotImplementedException();
    }

    private void ProcessMissedReleases(double time)
    {
        throw new System.NotImplementedException();
    }

    private void ProcessMissedHits(double time)
    {
        throw new System.NotImplementedException();
    }

    private void HandleRelease(int lane, double time)
    {
        throw new System.NotImplementedException();
    }

    private void HandleMines(int lane, double time)
    {
        throw new System.NotImplementedException();
    }

    private void HandlePress(int lane, double time)
    {
        throw new System.NotImplementedException();
    }
}