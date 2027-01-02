using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Wobble.Graphics;
using Wobble.Graphics.UI.Navigation;

namespace Quaver.Shared.Skinning.V2
{
    /// <summary>
    ///     Reusable solid-color, image, or gradient background configuration for Skin V2 surfaces.
    /// </summary>
    public sealed class SkinV2BackgroundConfig
    {
        [EnumDataType(typeof(NavigationBarBackgroundType))]
        public NavigationBarBackgroundType Type { get; set; } = NavigationBarBackgroundType.SolidColor;

        [SkinVisibleWhen(nameof(Type), NavigationBarBackgroundType.SolidColor)]
        [SkinColor] public string SolidColor { get; set; } = "#00000000";
        [SkinVisibleWhen(nameof(Type), NavigationBarBackgroundType.Image)]
        [Required] public SkinV2BackgroundImageConfig Image { get; set; } = new SkinV2BackgroundImageConfig();
        [SkinVisibleWhen(nameof(Type), NavigationBarBackgroundType.Gradient)]
        [Required] public SkinV2BackgroundGradientConfig Gradient { get; set; } =
            new SkinV2BackgroundGradientConfig();
    }

    public sealed class SkinV2BackgroundImageConfig
    {
        [SkinAssetPath] public string Path { get; set; } = "";

        [EnumDataType(typeof(NavigationBarImageFit))]
        public NavigationBarImageFit Fit { get; set; } = NavigationBarImageFit.Stretch;

        public SkinV2AnimationConfig Animation { get; set; } = new();
    }

    public sealed class SkinV2BackgroundGradientConfig
    {
        [EnumDataType(typeof(NavigationBarGradientType))]
        public NavigationBarGradientType Type { get; set; } = NavigationBarGradientType.Linear;

        [SkinV2GradientStops]
        public List<SkinV2GradientStopConfig> Stops { get; set; } = new List<SkinV2GradientStopConfig>
        {
            new SkinV2GradientStopConfig(0, "#080D13FF"),
            new SkinV2GradientStopConfig(1, "#24384AFF")
        };

        [SkinVisibleWhen(nameof(Type), NavigationBarGradientType.Linear)]
        [Range(-360, 360)] public float AngleDegrees { get; set; }
        [SkinVisibleWhen(nameof(Type), NavigationBarGradientType.Radial)]
        [Required] public SkinV2GradientOriginConfig RadialOrigin { get; set; } =
            new SkinV2GradientOriginConfig();
        [SkinVisibleWhen(nameof(Type), NavigationBarGradientType.Radial)]
        [Range(0.01, 100)] public float RadialRadius { get; set; } = 1;

        internal NavigationBarGradientOptions ToOptions() => new()
        {
            Type = Type,
            Stops = Stops.Select(stop => new NavigationBarGradientStop
            {
                Position = stop.Position,
                Color = SkinV2Color.Parse(stop.Color)
            }).ToArray(),
            AngleDegrees = AngleDegrees,
            RadialOrigin = new Vector2(RadialOrigin.X, RadialOrigin.Y),
            RadialRadius = RadialRadius
        };
    }

    public sealed class SkinV2GradientStopConfig
    {
        [Range(0, 1)] public float Position { get; set; }
        [SkinColor] public string Color { get; set; } = "#FFFFFFFF";

        public SkinV2GradientStopConfig()
        {
        }

        public SkinV2GradientStopConfig(float position, string color)
        {
            Position = position;
            Color = color;
        }
    }

    public sealed class SkinV2GradientOriginConfig
    {
        [Range(0, 1)] public float X { get; set; } = 0.5f;
        [Range(0, 1)] public float Y { get; set; } = 0.5f;
    }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class SkinV2GradientStopsAttribute : ValidationAttribute
    {
        private static readonly SkinColorAttribute ColorValidator = new SkinColorAttribute();

        public override bool IsValid(object? value)
        {
            if (!(value is IReadOnlyList<SkinV2GradientStopConfig> stops) || stops.Count < 2)
                return false;

            var previousPosition = float.NegativeInfinity;
            foreach (var stop in stops)
            {
                if (stop == null || float.IsNaN(stop.Position) || float.IsInfinity(stop.Position) ||
                    stop.Position < 0 || stop.Position > 1 || stop.Position <= previousPosition ||
                    !ColorValidator.IsValid(stop.Color))
                    return false;

                previousPosition = stop.Position;
            }

            return true;
        }

        public override string FormatErrorMessage(string name) =>
            $"{name} must contain at least two color stops with unique, increasing positions from 0 to 1.";
    }

    /// <summary>
    ///     Invisible child drawable that drives animated WebP frame swaps on a <see cref="NavigationBar"/>
    ///     background while preserving ref-counted sequence cleanup.
    /// </summary>
    internal sealed class SkinV2AnimatedBackgroundDriver : Drawable
    {
        private readonly NavigationBar target;
        private SkinV2StreamingPlayback streamingPlayback;
        private bool released;

        public SkinV2AnimatedTexture Sequence { get; }

        public SkinV2AnimationPlayback Playback { get; } = new();

        internal Texture2D CurrentTexture =>
            streamingPlayback?.Texture ?? (Sequence.Frames.Count > 0 ? Sequence.Frames[0].Texture : null!);

        public SkinV2AnimatedBackgroundDriver(
            NavigationBar target,
            SkinV2AnimatedTexture sequence,
            SkinV2AnimationConfig animationConfig)
        {
            this.target = target ?? throw new ArgumentNullException(nameof(target));
            Sequence = sequence ?? throw new ArgumentNullException(nameof(sequence));
            Sequence.AddRef();
            streamingPlayback = Sequence.CreateStreamingPlayback();
            Playback.Configure(sequence.FrameDurationsMs, sequence.RepetitionCount, animationConfig);
            Visible = false;
            UpdateWhenInvisible = true;
            Size = new ScalableVector2(0, 0);
            ApplyCurrentFrame();
        }

        private void ApplyCurrentFrame()
        {
            if (target.IsDisposed || Sequence.IsDisposed || Sequence.Frames.Count == 0)
                return;

            if (streamingPlayback != null)
            {
                if (streamingPlayback.TryGetFrame(Playback.CurrentFrame, out var streamedRegion) &&
                    streamedRegion.Texture != null && !streamedRegion.Texture.IsDisposed)
                {
                    target.Region = streamedRegion;
                }
                else if (target.Image == null)
                {
                    var fallbackRegion = Sequence.Frames[Playback.CurrentFrame];
                    if (fallbackRegion.Texture != null && !fallbackRegion.Texture.IsDisposed)
                        target.Region = fallbackRegion;
                }

                return;
            }

            var region = Sequence.Frames[Playback.CurrentFrame];
            if (region.Texture != null && !region.Texture.IsDisposed)
                target.Region = region;
        }

        public override void Update(GameTime gameTime)
        {
            if (!target.IsDisposed && !Sequence.IsDisposed && Sequence.IsAnimated)
            {
                var changed = gameTime != null && Playback.Update(gameTime.ElapsedGameTime.TotalMilliseconds);
                var expectedTexture = streamingPlayback?.Texture;
                if (changed || target.SourceRectangle == null ||
                    (expectedTexture != null && !expectedTexture.IsDisposed && target.Image != expectedTexture))
                    ApplyCurrentFrame();
            }

            base.Update(gameTime);
        }

        public override void DrawToSpriteBatch()
        {
        }

        public override void Destroy()
        {
            if (!released)
            {
                released = true;
                streamingPlayback?.Dispose();
                streamingPlayback = null!;
                Sequence.Release();
            }

            base.Destroy();
        }
    }

    internal static class SkinV2Background
    {
        public static NavigationBarBackgroundOptions Create(SkinStoreV2Lease skin, SkinV2BackgroundConfig config,
            Texture2D fallbackImage = null!)
        {
            switch (config.Type)
            {
                case NavigationBarBackgroundType.Image:
                    return new NavigationBarBackgroundOptions
                    {
                        Type = NavigationBarBackgroundType.Image,
                        Image = skin.LoadTexture(config.Image.Path, fallbackImage),
                        ImageFit = config.Image!.Fit
                    };
                case NavigationBarBackgroundType.Gradient:
                    return new NavigationBarBackgroundOptions
                    {
                        Type = NavigationBarBackgroundType.Gradient,
                        Gradient = config.Gradient.ToOptions()
                    };
                default:
                    return new NavigationBarBackgroundOptions
                    {
                        Type = NavigationBarBackgroundType.SolidColor,
                        SolidColor = SkinV2Color.Parse(config.SolidColor)
                    };
            }
        }

        /// <summary>
        ///     Applies <paramref name="config"/> to <paramref name="bar"/> and attaches an animation driver
        ///     when the selected image is an animated WebP.
        /// </summary>
        public static void Apply(NavigationBar bar, SkinStoreV2Lease skin, SkinV2BackgroundConfig config,
            Texture2D fallbackImage = null!)
        {
            if (bar == null)
                return;

            for (var i = bar.Children.Count - 1; i >= 0; i--)
            {
                if (bar.Children[i] is SkinV2AnimatedBackgroundDriver existing)
                {
                    bar.Children.RemoveAt(i);
                    existing.Destroy();
                }
            }

            if (config.Type != NavigationBarBackgroundType.Image)
            {
                bar.Background = Create(skin, config, fallbackImage);
                return;
            }

            var sequence = string.IsNullOrWhiteSpace(config.Image?.Path)
                ? (fallbackImage != null ? SkinV2AnimatedTexture.FromSingleTexture(fallbackImage) : null)
                : skin.LoadAnimatedTexture(config.Image.Path, fallbackImage);

            if (sequence == null)
            {
                bar.Background = new NavigationBarBackgroundOptions
                {
                    Type = NavigationBarBackgroundType.Image,
                    Image = null,
                    ImageFit = config.Image?.Fit ?? NavigationBarImageFit.Stretch
                };
                return;
            }

            bar.Background = new NavigationBarBackgroundOptions
            {
                Type = NavigationBarBackgroundType.Image,
                Image = sequence.FirstAtlas,
                ImageFit = config.Image!.Fit
            };

            if (sequence.IsAnimated)
            {
                config.Image.Animation ??= new SkinV2AnimationConfig();
                var driver = new SkinV2AnimatedBackgroundDriver(bar, sequence, config.Image.Animation)
                {
                    Parent = bar
                };

                if (driver.CurrentTexture != null && bar.Background.Type == NavigationBarBackgroundType.Image)
                    bar.Background.Image = driver.CurrentTexture;
            }
        }
    }
}
