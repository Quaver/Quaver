using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.API.Replays;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.V2.Gameplay;
using Wobble.Graphics.Sprites;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayPresentationTests
{
    [Fact]
    public void JudgementsFollowLogicalNotesAcrossHoldsMineExpiryAndReset()
    {
        var qua = new Qua { Mode = GameMode.Keys4 };
        qua.HitObjects.Add(new() { Lane = 1, StartTime = 1000, EndTime = 2000 });
        qua.HitObjects.Add(new() { Lane = 2, StartTime = 1200, Type = HitObjectType.Mine });
        qua.HitObjects.Add(new() { Lane = 3, StartTime = 1200, Type = HitObjectType.Mine });
        qua.HitObjects.Add(new() { Lane = 4, StartTime = 1500 });
        var map = new GameplayMap(qua);
        var score = new ScoreProcessorKeys(qua, 0, null);
        var rules = new GameplayRuleset(map, score);
        var view = new GameplayPlayfieldPresentation(map.Objects.Length);
        rules.JudgementApplied += view.Apply;
        rules.MineExpired += view.ExpireMine;

        rules.AdvanceTo(1000);
        rules.HandleInput(new(1000, new(ReplayKeyPressState.K1 | ReplayKeyPressState.K2)));
        Assert.Equal(HitObjectState.Holding, view.GetNote(new(0)).State);
        Assert.Equal(1350.5, view.GetNote(new(0)).GetBodyStartTime(1000, 1350.5));
        rules.AdvanceTo(1400);
        Assert.Equal(HitObjectState.Complete, view.GetNote(new(1)).State);
        Assert.Equal(HitObjectState.Missed, view.GetNote(new(2)).State);
        Assert.Equal(2, score.Stats.Count);

        rules.HandleInput(new(1400, new(0)));
        rules.AdvanceTo(1900);
        Assert.Equal(HitObjectState.Missed, view.GetNote(new(0)).State);
        Assert.Equal(1400, view.GetNote(new(0)).GetBodyStartTime(1000, 1900));
        Assert.Equal(HitObjectState.Missed, view.GetNote(new(3)).State);

        view.Reset();
        foreach (var obj in map.Objects)
            Assert.Equal(default(NotePresentation), view.GetNote(obj.Id));
    }

    [Fact]
    public void DistinguishesInputMissWholeNoteAndReleaseTimeout()
    {
        var view = new GameplayPlayfieldPresentation(1);
        var obj = new GameplayHitObject(new(0), new() { StartTime = 1000, Lane = 1 });
        view.Apply(new(obj, JudgementType.Hit, Judgement.Miss, 800, 800));
        Assert.Equal(HitObjectState.Complete, view.GetNote(obj.Id).State);
        view.Apply(new(obj, JudgementType.Hit, Judgement.Miss, 1200, null));
        Assert.Equal(HitObjectState.Missed, view.GetNote(obj.Id).State);
        view.Apply(new(obj, JudgementType.Whole, Judgement.Miss, 1200, null));
        Assert.Equal(1000, view.GetNote(obj.Id).GetBodyStartTime(1000, 1500));
        view.Apply(new(obj, JudgementType.Release, Judgement.Okay, 1800, 1800));
        Assert.Equal(1800, view.GetNote(obj.Id).HeldTime);
        view.Apply(new(obj, JudgementType.Release, Judgement.Miss, 2200, null));
        Assert.Equal(new NotePresentation(HitObjectState.Complete), view.GetNote(obj.Id));
    }

    [Fact]
    public void SheetUsesColumnsForFramesAndRowsForSnaps()
    {
        var config = new SkinV2GameplayTextureConfig { Path = "sheet.png", Frames = 4, SnapRows = 3, Fps = 10 };
        var source = new Rectangle(11, 13, 256, 96);
        var row = GameplayTextureRow.Select(config, 1)!.Value;
        Assert.Equal(new Rectangle(139, 45, 64, 32), row.FrameBounds(source, 2));
        Assert.Equal(2, GameplayTextureRow.Select(config, 8)!.Value.Row);
        config.Snaps = ["strip.png"];
        Assert.Equal(new GameplayTextureRow("strip.png", 4, 1, 0, 10), GameplayTextureRow.Select(config, 1));
        Assert.Single(row.Slice(default).Frames);
    }

    [Fact]
    public void AnimationFollowsVisualTimeAcrossSeekPauseAndNegativeTime()
    {
        var texture = new GameplayTexture(new TextureRegion[4], 10);
        Assert.Equal(3, texture.FrameAt(-1));
        Assert.Equal(0, texture.FrameAt(0));
        Assert.Equal(0, texture.FrameAt(99.999));
        Assert.Equal(1, texture.FrameAt(100));
        Assert.Equal(1, texture.FrameAt(100));
        Assert.Equal(0, texture.FrameAt(400));
        Assert.Equal(2, texture.FrameAt(200));
    }
}
