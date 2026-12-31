using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Quaver.Shared.Skinning.V2
{
    /// <summary>
    ///     Controls how an animated custom image loops during playback.
    /// </summary>
    public enum SkinV2AnimationLoopMode
    {
        /// <summary>
        ///     Uses the loop count embedded in the image file (infinite if unspecified).
        /// </summary>
        Auto,

        /// <summary>
        ///     Loops forever regardless of the image file's embedded loop count.
        /// </summary>
        Always,

        /// <summary>
        ///     Plays once from start to finish and holds on the last frame.
        /// </summary>
        Once,

        /// <summary>
        ///     Plays <see cref="SkinV2AnimationConfig.LoopCount"/> times and holds on the last frame.
        /// </summary>
        Repeat,

        /// <summary>
        ///     Plays forward and backward continuously.
        /// </summary>
        PingPong
    }

    /// <summary>
    ///     Playback settings for animated custom image elements in V2 skins.
    /// </summary>
    public sealed class SkinV2AnimationConfig
    {
        [EnumDataType(typeof(SkinV2AnimationLoopMode))]
        public SkinV2AnimationLoopMode LoopMode { get; set; } = SkinV2AnimationLoopMode.Auto;

        [Range(1, 1000)]
        [SkinVisibleWhen(nameof(LoopMode), SkinV2AnimationLoopMode.Repeat)]
        public int LoopCount { get; set; } = 1;

        [Range(0.1, 10)]
        public float Speed { get; set; } = 1f;

        internal bool IsValid() =>
            Enum.IsDefined(typeof(SkinV2AnimationLoopMode), LoopMode) &&
            LoopCount >= 1 && LoopCount <= 1000 &&
            !float.IsNaN(Speed) && !float.IsInfinity(Speed) && Speed >= 0.1f && Speed <= 10f;
    }

    /// <summary>
    ///     Time-based animation playback state decoupled from frame/update rate.
    /// </summary>
    internal sealed class SkinV2AnimationPlayback
    {
        private double[] frameDurationsMs = Array.Empty<double>();
        private double totalCycleDurationMs;
        private double pingPongCycleDurationMs;
        private double elapsedInCycleMs;
        private int codecRepetitionCount = -1;
        private SkinV2AnimationLoopMode loopMode = SkinV2AnimationLoopMode.Auto;
        private int loopCount = 1;
        private float speed = 1f;

        public int CurrentFrame { get; private set; }

        public int CompletedCycles { get; private set; }

        public bool IsFinished { get; private set; }

        public int FrameCount => frameDurationsMs.Length;

        public void Configure(IReadOnlyList<double> durationsMs, int repetitionCount, SkinV2AnimationConfig config)
        {
            frameDurationsMs = new double[durationsMs?.Count ?? 0];
            totalCycleDurationMs = 0;

            for (var i = 0; i < frameDurationsMs.Length; i++)
            {
                var duration = durationsMs![i];
                if (double.IsNaN(duration) || double.IsInfinity(duration) || duration <= 0)
                    duration = SkinV2ImageDecoder.DefaultFrameDurationMs;

                frameDurationsMs[i] = duration;
                totalCycleDurationMs += duration;
            }

            if (frameDurationsMs.Length > 1)
            {
                pingPongCycleDurationMs = totalCycleDurationMs;
                for (var i = frameDurationsMs.Length - 2; i >= 1; i--)
                    pingPongCycleDurationMs += frameDurationsMs[i];
            }
            else
            {
                pingPongCycleDurationMs = totalCycleDurationMs;
            }

            codecRepetitionCount = repetitionCount;
            ApplyConfig(config, resetState: true);
        }

        public void ApplyConfig(SkinV2AnimationConfig config, bool resetState = false)
        {
            var nextMode = config != null && Enum.IsDefined(typeof(SkinV2AnimationLoopMode), config.LoopMode)
                ? config.LoopMode
                : SkinV2AnimationLoopMode.Auto;
            var nextLoopCount = config != null ? Math.Clamp(config.LoopCount, 1, 1000) : 1;
            var nextSpeed = config != null && !float.IsNaN(config.Speed) && !float.IsInfinity(config.Speed)
                ? Math.Clamp(config.Speed, 0.1f, 10f)
                : 1f;

            var loopChanged = nextMode != loopMode || nextLoopCount != loopCount;
            loopMode = nextMode;
            loopCount = nextLoopCount;
            speed = nextSpeed;

            if (resetState || loopChanged)
                Reset();
        }

        public void Reset()
        {
            CurrentFrame = 0;
            CompletedCycles = 0;
            elapsedInCycleMs = 0;
            IsFinished = frameDurationsMs.Length <= 1;
        }

        public bool Update(double deltaMs)
        {
            if (IsFinished || frameDurationsMs.Length <= 1 || deltaMs <= 0 || double.IsNaN(deltaMs) || double.IsInfinity(deltaMs))
                return false;

            var previousFrame = CurrentFrame;
            var scaledDelta = deltaMs * speed;

            if (loopMode == SkinV2AnimationLoopMode.PingPong)
            {
                AdvancePingPong(scaledDelta);
                return CurrentFrame != previousFrame;
            }

            var maxCycles = ResolveMaxCycles();
            elapsedInCycleMs += scaledDelta;

            if (totalCycleDurationMs <= 0)
                return false;

            if (elapsedInCycleMs >= totalCycleDurationMs)
            {
                var cyclesAdded = (int)Math.Floor(elapsedInCycleMs / totalCycleDurationMs);
                CompletedCycles += cyclesAdded;
                elapsedInCycleMs -= cyclesAdded * totalCycleDurationMs;

                if (maxCycles > 0 && CompletedCycles >= maxCycles)
                {
                    CompletedCycles = maxCycles;
                    elapsedInCycleMs = 0;
                    IsFinished = true;
                    CurrentFrame = frameDurationsMs.Length - 1;
                    return CurrentFrame != previousFrame;
                }
            }

            CurrentFrame = FindForwardFrame(elapsedInCycleMs);
            return CurrentFrame != previousFrame;
        }

        private void AdvancePingPong(double scaledDelta)
        {
            if (pingPongCycleDurationMs <= 0)
                return;

            elapsedInCycleMs += scaledDelta;
            if (elapsedInCycleMs >= pingPongCycleDurationMs)
            {
                var cyclesAdded = (int)Math.Floor(elapsedInCycleMs / pingPongCycleDurationMs);
                CompletedCycles += cyclesAdded;
                elapsedInCycleMs -= cyclesAdded * pingPongCycleDurationMs;
            }

            var remaining = elapsedInCycleMs;
            for (var i = 0; i < frameDurationsMs.Length; i++)
            {
                if (remaining < frameDurationsMs[i])
                {
                    CurrentFrame = i;
                    return;
                }

                remaining -= frameDurationsMs[i];
            }

            for (var i = frameDurationsMs.Length - 2; i >= 1; i--)
            {
                if (remaining < frameDurationsMs[i])
                {
                    CurrentFrame = i;
                    return;
                }

                remaining -= frameDurationsMs[i];
            }

            CurrentFrame = 0;
        }

        private int ResolveMaxCycles() => loopMode switch
        {
            SkinV2AnimationLoopMode.Always => 0,
            SkinV2AnimationLoopMode.Once => 1,
            SkinV2AnimationLoopMode.Repeat => loopCount,
            SkinV2AnimationLoopMode.PingPong => 0,
            // SkiaSharp SKCodec.RepetitionCount: -1 = infinite, 0 = play once, N > 0 = repeat N extra times (N + 1 plays).
            SkinV2AnimationLoopMode.Auto => codecRepetitionCount < 0 ? 0 : codecRepetitionCount + 1,
            _ => 0
        };

        private int FindForwardFrame(double timeMs)
        {
            var remaining = timeMs;
            for (var i = 0; i < frameDurationsMs.Length; i++)
            {
                if (remaining < frameDurationsMs[i])
                    return i;

                remaining -= frameDurationsMs[i];
            }

            return frameDurationsMs.Length - 1;
        }
    }
}
