using System;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Gameplay.Inputs;

namespace Quaver.Shared.Gameplay.Rulesets;

internal sealed class GameplayRuleset
{
    public GameplayRuleset(GameplayMap map, ScoreProcessorKeys scoreProcessor)
    {
        Map = map;
        HitObjectManager = new HitObjectManager(map);
        ScoreProcessor = scoreProcessor;
        Layout = new GameplayInputLayout(map);
        JudgementProcessor = new JudgementProcessor(HitObjectManager, ScoreProcessor, Layout);
    }

    private GameplayInputLayout Layout { get; }

    public GameplayMap Map { get; }
    private HitObjectManager HitObjectManager { get; }
    private ScoreProcessorKeys ScoreProcessor { get; }
    private JudgementProcessor JudgementProcessor { get; }

    public event Action<JudgementResult> JudgementApplied
    {
        add => JudgementProcessor.JudgementApplied += value;
        remove => JudgementProcessor.JudgementApplied -= value;
    }

    public event Action<GameplayHitObjectId> MineExpired
    {
        add => JudgementProcessor.MineExpired += value;
        remove => JudgementProcessor.MineExpired -= value;
    }

    public bool Complete => HitObjectManager.Complete;

    public bool Failed => ScoreProcessor.Health <= 0;

    public void AdvanceTo(double time)
    {
        JudgementProcessor.AdvanceTo((int)time);
    }

    public void HandleInput(GameplayInputFrame frame)
    {
        JudgementProcessor.HandleInput(frame);
    }

    public void Seek(double time)
    {
        throw new System.NotImplementedException();
    }
}