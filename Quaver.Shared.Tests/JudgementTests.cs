using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.API.Maps.Processors.Scoring.Data;
using Quaver.API.Replays;
using Quaver.Shared.Gameplay.Rulesets;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class JudgementTests
{
    private sealed class Play
    {
        public HitObjectManager Notes { get; }
        public ScoreProcessorKeys Score { get; }
        public List<JudgementResult> Results { get; } = [];
        private readonly JudgementProcessor processor;

        public Play(GameplayMap map, JudgementWindows? windows = null)
        {
            Notes = new HitObjectManager(map);
            Score = new ScoreProcessorKeys(map.Source, 0, windows);
            processor = new JudgementProcessor(Notes, Score);
            processor.JudgementApplied += result =>
            {
                Assert.Equal(Score.TotalJudgementCount, Score.Stats.Count);
                var last = Score.Stats[^1];
                Assert.Equal(Score.Accuracy, last.Accuracy);
                Assert.Equal(Score.Health, last.Health);
                Assert.Equal(result.Judgement, last.Judgement);
                Results.Add(result);
            };
        }

        public void Advance(int time) => processor.AdvanceTo(time);

        public void Input(int time, ReplayKeyPressState keys)
        {
            Advance(time);
            processor.HandleInput(new(time, new(keys)));
        }
    }

    private static GameplayMap LongNoteMap()
    {
        var map = new Qua { Mode = GameMode.Keys4 };
        map.HitObjects.Add(new() { Lane = 2, StartTime = 1000, EndTime = 1500 });
        return new GameplayMap(map);
    }

    [Theory]
    [InlineData(3000, 127, 2, 366666)]
    [InlineData(1708, 127, 1, 550000)]
    [InlineData(1707, 126, 1, 550000)]
    public void JudgementsAndScoreAreIndependentOfStep(int mineTime, int okay, int maxCombo, int score)
    {
        var qua = new Qua { Mode = GameMode.Keys4 };
        qua.HitObjects.Add(new() { Lane = 2, StartTime = 1000, EndTime = 1500 });
        if (mineTime == 3000)
            qua.HitObjects.Add(new() { Lane = 1, StartTime = 2200 });
        qua.HitObjects.Add(new() { Lane = 2, StartTime = mineTime, Type = HitObjectType.Mine });
        var map = new GameplayMap(qua);

        Play Simulate(int step)
        {
            var play = new Play(map, new JudgementWindows { Okay = okay });
            play.Input(1000, ReplayKeyPressState.K2);
            for (var t = 1000 + step; t < 3500; t += step)
                play.Advance(t);
            play.Advance(3500);
            Assert.True(play.Notes.Complete);
            Assert.Equal(maxCombo, play.Score.MaxCombo);
            Assert.Equal(score, play.Score.Score);
            Assert.Equal(1, play.Score.CountMineHit);
            return play;
        }

        var baseline = Simulate(1);
        var releaseTime = 1500 + 1.5 * okay;
        var expectedTypes = mineTime == 3000
            ? new[] { JudgementType.Press, JudgementType.Release, JudgementType.Hit, JudgementType.MineTrigger }
            : new[] { JudgementType.Press, JudgementType.MineTrigger, JudgementType.Release };
        Assert.Equal(expectedTypes, baseline.Results.Select(r => r.JudgementType));
        Assert.Equal(releaseTime, baseline.Results.Single(r => r.JudgementType == JudgementType.Release).JudgementTime);
        Assert.Equal(mineTime - 18, baseline.Results.Single(r => r.JudgementType == JudgementType.MineTrigger).JudgementTime);

        for (var step = 2; step <= 2500; step++)
        {
            var play = Simulate(step);
            Assert.Equal(baseline.Results, play.Results);
            Assert.Equal(baseline.Score.Accuracy, play.Score.Accuracy);
            Assert.Equal(baseline.Score.Health, play.Score.Health);
        }
    }

    [Theory]
    [InlineData(1126, Judgement.Okay)]
    [InlineData(1127, Judgement.Okay)]
    [InlineData(1128, Judgement.Miss)]
    public void TapWindowIsInclusive(int time, Judgement expected)
    {
        var qua = new Qua { Mode = GameMode.Keys4 };
        qua.HitObjects.Add(new() { Lane = 1, StartTime = 1000 });
        var play = new Play(new GameplayMap(qua));
        play.Input(10, ReplayKeyPressState.K1);
        play.Input(20, 0);
        Assert.Empty(play.Results);
        Assert.Empty(play.Score.Stats);
        play.Input(time, ReplayKeyPressState.K1);
        var result = Assert.Single(play.Results);
        Assert.Equal(expected, result.Judgement);
        Assert.Equal(expected == Judgement.Miss, result.IsTimeout);
        Assert.Equal(result.IsTimeout ? int.MinValue : 1000 - time, Assert.Single(play.Score.Stats).HitDifference);
        Assert.True(play.Notes.Complete);
    }

    [Theory]
    [InlineData(1100, Judgement.Miss, false)]
    [InlineData(1500, Judgement.Marv, false)]
    [InlineData(1689, Judgement.Good, false)]
    [InlineData(1690, Judgement.Good, true)]
    [InlineData(1691, Judgement.Good, true)]
    public void ReleaseClearsHeldSlotAndDistinguishesTimeout(int time, Judgement expected, bool timeout)
    {
        var map = LongNoteMap();
        var play = new Play(map, new JudgementWindows { Okay = 126 });
        var other = new Play(map);
        play.Input(1000, ReplayKeyPressState.K2);
        Assert.NotNull(play.Notes.PeekHeld(1));
        Assert.Null(play.Notes.PeekHit(1));
        Assert.Null(other.Notes.PeekHeld(1));
        Assert.NotNull(other.Notes.PeekHit(1));
        play.Input(time, 0);
        Assert.True(play.Notes.Complete);
        Assert.Equal(2, play.Results.Count);
        var result = play.Results[1];
        Assert.Equal(JudgementType.Release, result.JudgementType);
        Assert.Equal(expected, result.Judgement);
        Assert.Equal(timeout, result.IsTimeout);
        Assert.Equal(timeout ? null : (double?)time, result.HitTime);
        Assert.Equal(timeout ? KeyPressType.None : KeyPressType.Release, play.Score.Stats[1].KeyPressType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WholeMissScoresTwiceButPublishesOnce(bool early)
    {
        var play = new Play(LongNoteMap());
        if (early)
            play.Input(850, ReplayKeyPressState.K2);
        play.Advance(2200);
        Assert.Equal(JudgementType.Whole, Assert.Single(play.Results).JudgementType);
        Assert.Equal(2, play.Score.Stats.Count);
        Assert.All(play.Score.Stats, s => Assert.Equal(Judgement.Miss, s.Judgement));
        Assert.Equal(early ? 150 : int.MinValue, play.Score.Stats[0].HitDifference);
        Assert.Equal(int.MinValue, play.Score.Stats[1].HitDifference);
        Assert.Equal(KeyPressType.None, play.Score.Stats[1].KeyPressType);
    }

    [Theory]
    [InlineData(970, 18, true)]
    [InlineData(990, 18, true)]
    [InlineData(1018, 18, false)]
    [InlineData(1018, 18.5f, true)]
    [InlineData(1019, 18.5f, false)]
    public void MineWindowUsesPreviousInputAndFractionalBoundary(int press, float window, bool triggered)
    {
        var qua = new Qua { Mode = GameMode.Keys4 };
        qua.HitObjects.Add(new() { Lane = 1, StartTime = 1000, Type = HitObjectType.Mine });
        qua.HitObjects.Add(new() { Lane = 2, StartTime = 2000 });
        var play = new Play(new GameplayMap(qua), new JudgementWindows { Marvelous = window });
        play.Input(press, ReplayKeyPressState.K1);
        play.Advance(1100);
        Assert.Equal(triggered ? 1 : 0, play.Score.CountMineHit);
        Assert.Null(play.Notes.PeekMine(0));
        if (triggered)
        {
            var result = Assert.Single(play.Results);
            Assert.Equal(JudgementType.MineTrigger, result.JudgementType);
            Assert.Equal(Math.Max(press, 1000d - window), result.JudgementTime);
            Assert.Equal(1000 - result.JudgementTime, result.HitError);
        }
        else
        {
            Assert.Empty(play.Results);
            Assert.Empty(play.Score.Stats);
        }
    }
}
