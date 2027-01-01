using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.V2.Gameplay;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayPlayfieldSkinTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadsNamedPresetsFromSkinYaml(bool hasScratchKey)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                                    FormatVersion: 2
                                    Metadata:
                                      Name: Gameplay test
                                      Author: Quaver
                                      Version: v1
                                    Screens:
                                      Gameplay:
                                        DefaultLane:
                                          MissedTint: "#405060"
                                        Playfield:
                                          LaneWidth: 60
                                          Padding: 5
                                          LaneSpacing: 2
                                          HitPosition: 110
                                          TimingLine:
                                            Color: "#10203040"
                                            Thickness: 3
                                            OffsetY: -5
                                            FillLaneSpacing: false
                                        LanePresets:
                                          Red:
                                            MissedTint: "#102030A0"
                                            NotePadding: 2
                                            RotationDegree: 15
                                            LongNote:
                                              DrawLongNoteEnd: false
                                              ShrinkOnHold: true
                                              Tail: { FlipOnUpscroll: true, ScaleX: 0.75 }
                                            Receptor: { OffsetY: 7, OriginX: 0.75, OriginY: 0.25 }
                                            Note:
                                              Head:
                                                Snaps: [red.png, pink.png]
                                          Blue:
                                            Note:
                                              Head:
                                                Path: blue.png
                                          Disc:
                                            Lighting: { Path: glow.png }
                                            Width: 96
                                        Modes:
                                          4K:
                                            Lanes: [Red, Blue, Blue, Red]
                                          4K+Scratch:
                                            Scratch: Disc
                                    """);
            var source = YamlConfig<SkinV2Config>.LoadOptional(path);
            Assert.Empty(source.Warnings);
            var config = source.GetSnapshot().Screens.Gameplay;
            var map = new GameplayMap(new Qua
            {
                Mode = GameMode.Keys4, HasScratchKey = hasScratchKey
            });
            var presets = GameplayPlayfieldSkin.ResolvePresets(map, config);
            Assert.Equal(hasScratchKey ? 5 : 4, presets.Length);
            var layout = new GameplayPlayfieldLayout(config, presets, ScrollDirection.Alternate);
            Assert.Equal(hasScratchKey ? 354 : 256, layout.Width);
            Assert.Equal(5, layout.Lanes[0].X);
            Assert.Equal(67, layout.Lanes[1].X);
            Assert.Equal(970, layout.Lanes[0].HitPositionY);
            Assert.Equal(3, layout.TimingLineThickness);
            Assert.Equal(-5, layout.TimingLineOffsetY);
            Assert.False(config.Playfield.TimingLine.FillLaneSpacing);
            Assert.Equal(2, layout.Lanes[0].NotePadding);
            Assert.Equal(MathHelper.ToRadians(15), layout.Lanes[0].Transform.Rotation);
            var hold = layout.Lanes[0].GetNoteLayout(HitObjectVisualType.LongNote);
            Assert.False(hold.DrawLongNoteEnd);
            Assert.True(hold.ShrinkOnHold);
            Assert.True(hold.Tail.FlipOnUpscroll);
            Assert.Equal(0.75f, hold.Tail.Transform.Scale.X);
            Assert.Equal(7, layout.Lanes[0].Receptor.Transform.Offset.Y);
            Assert.Equal(0.75f, layout.Lanes[0].Receptor.Transform.Origin.X);
            Assert.Equal(0.25f, layout.Lanes[0].Receptor.Transform.Origin.Y);
            Assert.Equal(110, layout.Lanes[1].HitPositionY);
            if (hasScratchKey)
                Assert.Equal(96, layout.Lanes[4].Width);

            var loaded = new List<string>();
            var skin = new GameplayPlayfieldSkin(presets, config, name =>
            {
                loaded.Add(name);
                return default;
            });
            Assert.Equal(loaded.Count, loaded.Distinct().Count());
            Assert.Equal(new Color(16, 32, 48, 64), skin.TimingLineColor);
            Assert.Contains("red.png", loaded);
            Assert.Contains("pink.png", loaded);
            Assert.Contains("blue.png", loaded);
            Assert.Equal(new Color(16, 32, 48, 160), skin.Lanes[0].MissedTint);
            Assert.Equal(new Color(64, 80, 96), skin.Lanes[1].MissedTint);
            Assert.Same(skin.Lanes[0], skin.Lanes[3]);
            Assert.NotSame(skin.Lanes[0], skin.Lanes[1]);
            Assert.Null(skin.Lanes[0].Lighting);
            if (hasScratchKey)
                Assert.NotNull(skin.Lanes[4].Lighting);
            var lane = skin.Lanes[0];
            var first = lane.GetHitObjectOptions(0, HitObjectVisualType.Note);
            var last = lane.GetHitObjectOptions(1, HitObjectVisualType.Note);
            Assert.NotSame(first, last);
            Assert.Same(last, lane.GetHitObjectOptions(8, HitObjectVisualType.Note));
            Assert.Same(first, lane.GetHitObjectOptions(0, HitObjectVisualType.Note));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void InvalidPresetTintFallsBackToDefaultLane()
    {
        var config = new SkinV2GameplayConfig();
        var lane = new SkinV2GameplayLaneConfig { MissedTint = "invalid" };
        var skin = new GameplayPlayfieldSkin([lane], config, _ => default);
        Assert.Equal(Color.Gray, skin.Lanes[0].MissedTint);
        config.DefaultLane.MissedTint = "#FF0000";
        skin = new GameplayPlayfieldSkin([lane], config, _ => default);
        Assert.Equal(Color.Red, skin.Lanes[0].MissedTint);
    }

    [Fact]
    public void UnknownPresetUsesDefaultAndLegacyHeadWithDistinctHoldAndMineTextures()
    {
        var config = new SkinV2GameplayConfig();
        config.Modes["4K"] = new() { Lanes = ["missing"] };
        config.HitObject.Path = "old.png";
        config.DefaultLane.LongNote.Head.Path = "hold.png";
        config.DefaultLane.Mine.Head.Path = "mine.png";
        config.DefaultLane.LongMine.Head.Path = "longmine.png";
        var presets =
            GameplayPlayfieldSkin.ResolvePresets(new GameplayMap(new Qua { Mode = GameMode.Keys4 }),
                config);
        Assert.All(presets, lane => Assert.Same(config.DefaultLane, lane));
        var loaded = new HashSet<string>();
        var skin = new GameplayPlayfieldSkin(presets, config, path =>
        {
            loaded.Add(path);
            return default;
        });

        Assert.True(loaded.IsSupersetOf(["old.png", "hold.png", "mine.png", "longmine.png"]));
        var options = Enum.GetValues<HitObjectVisualType>()
            .Select(t => skin.Lanes[0].GetHitObjectOptions(0, t));
        Assert.Equal(4, options.Distinct().Count());
        Assert.Equal(HitObjectVisualType.LongNote,
            GameplayLaneSkin.VisualType(HitObjectType.Normal, true));
        Assert.Equal(HitObjectVisualType.Mine,
            GameplayLaneSkin.VisualType(HitObjectType.Mine, false));
        Assert.Equal(HitObjectVisualType.LongMine,
            GameplayLaneSkin.VisualType(HitObjectType.Mine, true));
    }
}