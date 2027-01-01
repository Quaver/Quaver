using System;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Screens.V2.Gameplay;

namespace Quaver.Shared.Screens.Tests.Playfield;

internal enum PlayfieldTestMode
{
    Baseline,
    Uniform,
    NonUniform,
    ActiveSkin
}

/// <summary>
///     A repeatable four-lane sequence. Reconstruct presentation at any timestamp so
///     seeks and preset changes can be compared on exactly the same frame.
/// </summary>
internal static class PlayfieldTestScene
{
    public const int Duration = 8000;

    public static GameplayMap CreateMap()
    {
        var qua = new Qua { Mode = GameMode.Keys4, InitialScrollVelocity = 1 };
        qua.TimingPoints.Add(new() { StartTime = 0, Bpm = 120, Signature = TimeSignature.Quadruple });
        for (var start = 0; start < Duration; start += 2000)
        {
            var lane = start / 2000;
            qua.HitObjects.Add(new() { StartTime = start + 250, Lane = lane + 1, EndTime = start + 1750 });
            for (var i = 0; i < 6; i++)
                qua.HitObjects.Add(new() { StartTime = start + 375 + i * 250, Lane = (lane + 1 + i % 3) % 4 + 1 });
        }

        // One fold during the third hold. Its tail ends on a negative SV.
        qua.SliderVelocities.Add(new() { StartTime = 5500, Multiplier = -1 });
        qua.SliderVelocities.Add(new() { StartTime = 5800, Multiplier = 1 });
        return new GameplayMap(qua);
    }

    public static SkinV2GameplayConfig CreateConfig(PlayfieldTestMode mode, ScrollDirection direction)
    {
        var config = new SkinV2GameplayConfig();
        var field = config.Playfield;
        field.LaneWidth = 92;
        field.LaneSpacing = 8;
        field.TimingLine.Color = "#87BBDD88";
        var lane = config.DefaultLane;
        lane.NotePadding = 4;
        lane.Receptor.Idle = "idle";
        lane.Receptor.Pressed = "pressed";
        lane.Note.Head.Path = "head";
        lane.LongNote.Body.Path = "body";
        lane.LongNote.Body.ScaleX = 0.75f;
        lane.LongNote.Tail.Path = "tail";
        lane.LongNote.Tail.FlipOnUpscroll = true;
        if (mode == PlayfieldTestMode.Baseline)
            return config;

        var uniform = mode == PlayfieldTestMode.Uniform;
        field.RotationDegree = 12;
        field.ScaleX = uniform ? 0.85f : 1.25f;
        field.ScaleY = uniform ? 0.85f : 0.72f;
        var keys = config.Modes["4K"] = new SkinV2GameplayModeConfig();
        var down = direction == ScrollDirection.Down;
        var inset = field.HitPosition / (float)GameplayPlayfieldLayout.Height;
        for (var i = 0; i < 4; i++)
        {
            var name = $"Lane{i}";
            keys.Lanes.Add(name);
            config.LanePresets[name] = new SkinV2GameplayLaneConfig
            {
                OriginY = down ? 1 - inset : inset,
                RotationDegree = (i - 1.5f) * (down ? 8 : -8),
                ScaleX = uniform ? 0.9f : 0.82f,
                ScaleY = uniform ? 0.9f : 1.1f
            };
        }

        return config;
    }

    public static void ShowFrame(GameplayPlayfield field, double time)
    {
        Span<bool> pressed = stackalloc bool[field.Lanes.Length];
        pressed.Clear();
        field.Presentation.Reset();
        foreach (var note in field.Map.Objects)
        {
            var info = note.Info;
            if (time < info.StartTime)
                break;
            var held = info.IsLongNote && time < info.EndTime;
            var type = held ? JudgementType.Press : info.IsLongNote ? JudgementType.Release : JudgementType.Hit;
            var hit = type == JudgementType.Release ? info.EndTime : info.StartTime;
            field.Presentation.Apply(new JudgementResult(note, type, Judgement.Marv, hit, hit));
            pressed[info.Lane - 1] |= held || time - info.StartTime < 90;
        }

        field.AdvanceTo(time, 1);
        for (var i = 0; i < pressed.Length; i++)
            field.Lanes[i].SetPressed(pressed[i]);
    }

    /// <summary>
    ///     Evaluate the full affine transform independently of Wobble's sprite decomposition.
    ///     A non-uniformly scaled parent and a rotated child can produce shear.
    /// </summary>
    public static Vector2 Project(GameplayPlayfieldLayout field, GameplayLaneLayout lane, Vector2 point)
    {
        var height = GameplayPlayfieldLayout.Height;
        var local = Apply(point, lane.Transform, lane.Width) + new Vector2(lane.X, 0);
        return Apply(local, field.Transform, field.Width);

        Vector2 Apply(Vector2 p, GameplayTransform transform, float width)
        {
            var pivot = transform.Origin * new Vector2(width, height);
            return pivot + transform.Offset + Vector2.Transform((p - pivot) * transform.Scale,
                Matrix.CreateRotationZ(transform.Rotation));
        }
    }
}
