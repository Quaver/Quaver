using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Form;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;

namespace Quaver.Shared.Screens.V2.UI.Filters
{
    /// <summary>
    ///     Screen-supplied visual values for a reusable V2 filter text field.
    /// </summary>
    internal sealed class V2FilterFieldStyle
    {
        public float Height { get; init; }
        public float SearchIconSize { get; init; }
        public float SearchIconInset { get; init; }
        public float CornerRadius { get; init; }
        public Color BackgroundColor { get; init; }
        public Color TextColor { get; init; }
        public Color PlaceholderColor { get; init; }
        public Color CursorColor { get; init; }
    }

    /// <summary>
    ///     Screen-supplied visual values for a reusable V2 range slider.
    /// </summary>
    internal sealed class V2FilterRangeStyle
    {
        public float Width { get; init; }
        public float TrackHeight { get; init; }
        public float ThumbWidth { get; init; }
        public float ThumbHeight { get; init; }
        public float TrackCornerRadius { get; init; }
        public float ThumbCornerRadius { get; init; }
        public Color TrackColor { get; init; }
        public Color SelectedTrackColor { get; init; }
        public Color ThumbColor { get; init; }
    }

    internal abstract class V2FilterTextbox : Textbox
    {
        private const float DisabledOpacity = 0.4f;

        private V2FilterFieldStyle Style { get; }
        private float ExternalAlpha { get; set; } = 1;
        private bool InteractionEnabled { get; set; } = true;

        protected V2FilterTextbox(ScalableVector2 size, WobbleFontStore font,
            V2FilterFieldStyle style, int fontSize, string initialText, string placeholder)
            : base(size, font, fontSize, initialText, placeholder)
        {
            Style = style;
            Tint = style.BackgroundColor;
            Cursor.Tint = style.CursorColor;
            Scrollbar.Visible = false;
            InputEnabled = false;
            AllowSubmission = false;
            StoppedTypingActionCalltime = 250;
            ApplySize();
        }

        public override void Update(GameTime gameTime)
        {
            ApplyInteractionState();
            base.Update(gameTime);
            InputText.Tint = string.IsNullOrEmpty(RawText)
                ? Style.PlaceholderColor
                : Style.TextColor;
            InputText.Alpha = GetVisualAlpha();
        }

        internal void SetExternalAlpha(float alpha)
        {
            ExternalAlpha = MathHelper.Clamp(alpha, 0, 1);
            ApplyInteractionState();
        }

        internal void SetInteractionEnabled(bool enabled)
        {
            InteractionEnabled = enabled;
            if (!enabled)
                Focused = false;

            ApplyInteractionState();
        }

        private float GetVisualAlpha() => ExternalAlpha * (InteractionEnabled ? 1 : DisabledOpacity);

        private void ApplyInteractionState()
        {
            var acceptsInput = InteractionEnabled && ExternalAlpha > 0.001f;
            if (this is V2FilterSearchTextbox && SkinEditorController.PreviewActive)
            {
                AlwaysFocused = false;
                Focused = false;
                Selected = false;
                acceptsInput = false;
            }

            Button.IsInteractionEnabled = acceptsInput;
            Button.IsClickable = acceptsInput;

            var alpha = GetVisualAlpha();
            Alpha = alpha;
            InputText.Alpha = alpha;
            Cursor.Alpha = alpha;
        }

        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();
            if (Style != null)
                ApplySize();
        }

        private void ApplySize()
        {
            Button.Size = Size;
            ContentContainer.Size = Size;

            if (Width <= 0 || Height <= 0 || float.IsNaN(Width) || float.IsNaN(Height) ||
                float.IsInfinity(Width) || float.IsInfinity(Height))
                return;

            var texture = RoundedRectTextureCache.Get(Width, Height, Style.CornerRadius);
            if (Image != texture)
                Image = texture;
        }
    }

    internal sealed class V2FilterSearchTextbox : V2FilterTextbox
    {
        private Bindable<string> Query { get; set; }

        private HorizontalClippingContainer InputClip { get; }

        private SpriteTextPlus ResultsText { get; }

        private RoundedButton ResultsActionButton { get; } = null!;

        private IDisposable ResultsActionTooltipRegistration { get; } = null!;

        private RoundedButton ClearButton { get; } = null!;

        private float ResultsTextInset { get; }
        private float ResultsActionGap { get; }
        private float IconSize { get; }

        public V2FilterSearchTextbox(Bindable<string> query, string placeholder, WobbleFontStore font, int fontSize, V2FilterFieldStyle style, 
            float width, bool showClearButton = false, Action? resultsAction = null, float resultsActionIconSize = 0, float resultsActionGap = 10, string? resultsActionTooltip = null)
            : base(new ScalableVector2(width, style.Height), font, style, fontSize, query.Value, placeholder)
        {
            Query = query;
            ResultsTextInset = style.SearchIconInset;
            ResultsActionGap = resultsActionGap;
            IconSize = style.SearchIconInset * 2 + style.SearchIconSize;
            InputText.X = 0;
            new Sprite
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                X = style.SearchIconInset,
                Image = FontAwesome.Get(FontAwesomeIcon.fa_magnifying_glass),
                Size = new ScalableVector2(style.SearchIconSize, style.SearchIconSize),
                Tint = style.PlaceholderColor,
                UsePreviousSpriteBatchOptions = true
            };

            InputClip = new HorizontalClippingContainer
            {
                Parent = this,
                Position = new ScalableVector2(IconSize, 0),
                Size = Size
            };
            ContentContainer.Parent = InputClip;

            ResultsText = new SpriteTextPlus(font, "0", fontSize)
            {
                Parent = this,
                Alignment = Alignment.MidRight,
                X = -ResultsTextInset,
                Tint = style.PlaceholderColor,
                UsePreviousSpriteBatchOptions = true
            };

            if (resultsAction != null)
            {
                var actionIconSize = resultsActionIconSize > 0
                    ? resultsActionIconSize
                    : style.SearchIconSize;

                ResultsActionButton = new RoundedButton((sender, args) => resultsAction())
                {
                    Parent = this,
                    Alignment = Alignment.MidRight,
                    X = -ResultsTextInset,
                    Size = new ScalableVector2(actionIconSize, actionIconSize),
                    CornerRadius = actionIconSize / 2f,
                    Tint = Color.Transparent,
                    Depth = -100,
                    UsePreviousSpriteBatchOptions = true
                };
                ResultsActionButton.SetIcon(GlobalIcons.Get(GlobalIcon.QuestionMark), new Vector2(actionIconSize));
                ResultsActionButton.Icon.Tint = style.PlaceholderColor;
                if (!string.IsNullOrWhiteSpace(resultsActionTooltip))
                {
                    ResultsActionTooltipRegistration = ResultsActionButton.AddTooltip(new TooltipOptions(resultsActionTooltip)
                    {
                        Anchor = TooltipAnchor.BottomCenter
                    });
                }
                ResultsText.X -= ResultsActionButton.Width + ResultsActionGap;
            }

            if (showClearButton)
            {
                ClearButton = new RoundedButton((sender, args) => Query.Value = string.Empty)
                {
                    Parent = this,
                    Alignment = Alignment.MidRight,
                    Size = new ScalableVector2(style.Height / 2f, style.Height / 2f),
                    CornerRadius = style.Height / 4f,
                    Tint = style.TextColor,
                    Depth = -100,
                    UsePreviousSpriteBatchOptions = true
                };
                ClearButton.SetIcon(FontAwesome.Get(FontAwesomeIcon.fa_times), new Vector2(style.Height / 5f));
                ClearButton.Icon.Tint = style.BackgroundColor;
            }
            UpdateInputClip();

            OnStoppedTyping += OnQueryChanged;
            Query.ValueChanged += OnBoundQueryChanged;
        }

        public void SetResultsText(string text)
        {
            ResultsText.Text = text;
            UpdateInputClip();
        }

        public void SetWidth(float width)
        {
            width = Math.Max(1, width);
            if (Math.Abs(Width - width) < 0.001f)
                return;

            Width = width;
            UpdateInputClip();
        }

        public void SetResultsTextVisible(bool visible)
        {
            if (ResultsText.Visible == visible)
                return;

            ResultsText.Visible = visible;
            UpdateInputClip();
        }

        public void SetQuery(Bindable<string> query, string placeholder)
        {
            PlaceholderText = placeholder ?? string.Empty;

            if (!ReferenceEquals(Query, query))
            {
                Query.ValueChanged -= OnBoundQueryChanged;
                Query = query;
                Query.ValueChanged += OnBoundQueryChanged;
            }

            var value = Query.Value ?? string.Empty;
            if (RawText != value || string.IsNullOrEmpty(value))
            {
                RawText = value;
                MoveCaretTo(value.Length);
            }

            UpdateInputClip();
        }

        public void FocusAtEnd()
        {
            Focused = true;
            MoveCaretTo(RawText.Length);
        }

        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();
            if (InputClip != null && ResultsText != null)
                UpdateInputClip();
        }

        protected override void CalculateContainerX()
        {
            base.CalculateContainerX();
            if (InputClip == null)
                return;

            var caretRight = ContentContainer.X + Cursor.X + Cursor.Width;
            var visibleRight = InputClip.Width - ResultsTextInset / 2;
            if (caretRight > visibleRight)
                ContentContainer.X -= caretRight - visibleRight;
        }

        private void UpdateInputClip()
        {
            var reservedWidth = ResultsText.Visible ? ResultsText.Width + ResultsTextInset * 2 : ResultsTextInset;

            if (ResultsActionButton != null)
                reservedWidth += ResultsActionButton.Width + ResultsActionGap;

            if (ClearButton != null)
            {
                ClearButton.Visible = !string.IsNullOrEmpty(Query.Value);
                ClearButton.IsInteractionEnabled = ClearButton.Visible;
                ClearButton.X = -reservedWidth;
                if (ClearButton.Visible)
                    reservedWidth += ClearButton.Width + ResultsTextInset;
            }

            InputClip.Position = new ScalableVector2(IconSize, 0);
            InputClip.Size = new ScalableVector2(Math.Max(1, Width - IconSize - reservedWidth), Height);

            CalculateContainerX();
        }

        public override void Destroy()
        {
            ResultsActionTooltipRegistration?.Dispose();
            OnStoppedTyping -= OnQueryChanged;
            Query.ValueChanged -= OnBoundQueryChanged;
            base.Destroy();
        }

        private void OnQueryChanged(string value)
        {
            if (Query.Value != value)
                Query.Value = value;
        }

        private void OnBoundQueryChanged(object? sender, BindableValueChangedEventArgs<string> args)
        {
            var value = args.Value ?? string.Empty;
            if (RawText != value)
            {
                RawText = value;
                ReadjustTextbox();
            }
            UpdateInputClip();
        }
    }

    internal sealed class V2FilterNumericTextbox : V2FilterTextbox
    {
        private const string InfinitySymbol = "∞";

        private static readonly Regex NumericCharacters =
            new Regex(@"^(?!.*\..*\.)[.\d]*$", RegexOptions.Compiled);

        private BindableFloat Value { get; }
        private Func<float, float> Normalize { get; }
        private string Format { get; }
        private Func<float, bool> ShowInfinity { get; }
        private Func<float, Color> ValueColor { get; }
        private bool HasValue { get; set; }
        private bool WasFocused { get; set; }

        public V2FilterNumericTextbox(BindableFloat value, string placeholder,
            WobbleFontStore font, int fontSize, V2FilterFieldStyle style, float width,
            string format = "0.##", bool showInitialValue = false,
            Func<float, float> normalize = null!, Func<float, bool> showInfinity = null!, Func<float, Color> valueColor = null!)
            : base(new ScalableVector2(width, style.Height), font, style, fontSize,
                showInitialValue ? FormatValue(value.Value, format, showInfinity) : string.Empty,
                placeholder)
        {
            Value = value;
            Normalize = normalize;
            Format = format;
            ShowInfinity = showInfinity;
            ValueColor = valueColor;
            HasValue = showInitialValue;
            AllowedCharacters = NumericCharacters;
            MaxCharacters = 8;

            OnStoppedTyping += OnTextChanged;
            Value.ValueChanged += OnBoundValueChanged;
        }

        public override void Update(GameTime gameTime)
        {
            if (Focused && !WasFocused && ShowInfinity?.Invoke(Value.Value) == true &&
                RawText == InfinitySymbol)
            {
                RawText = string.Empty;
                HasValue = false;
            }
            else if (!Focused && WasFocused && ShowInfinity != null &&
                     (string.IsNullOrEmpty(RawText) || RawText == "."))
            {
                HasValue = true;
                SetFormattedText(Value.Value);
            }

            WasFocused = Focused;
            base.Update(gameTime);

            if (ValueColor != null)
                InputText.Tint = ValueColor(Value.Value);
        }

        public override void Destroy()
        {
            OnStoppedTyping -= OnTextChanged;
            Value.ValueChanged -= OnBoundValueChanged;
            base.Destroy();
        }

        private void OnTextChanged(string text)
        {
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                return;

            parsed = Normalize?.Invoke(parsed) ?? parsed;
            Value.Value = parsed;
            HasValue = true;
            SetFormattedText(Value.Value);
        }

        private void OnBoundValueChanged(object? sender, BindableValueChangedEventArgs<float> args)
        {
            if (HasValue || ShowInfinity != null)
                SetFormattedText(args.Value);
        }

        private void SetFormattedText(float value)
        {
            var formatted = FormatValue(value, Format, ShowInfinity);
            if (RawText != formatted)
                RawText = formatted;
        }

        private static string FormatValue(float value, string format, Func<float, bool> showInfinity) =>
            showInfinity?.Invoke(value) == true
                ? InfinitySymbol
                : value.ToString(format, CultureInfo.InvariantCulture);
    }

    internal sealed class V2FilterRangeSlider : Container
    {
        private const float DisabledOpacity = 0.4f;

        private BindableFloat Minimum { get; }
        private BindableFloat Maximum { get; }
        private float MinimumSeparation { get; }
        private V2FilterRangeStyle Style { get; }
        private Sprite Track { get; }
        private Sprite SelectedTrack { get; }
        private RangeThumb MinimumThumb { get; }
        private RangeThumb MaximumThumb { get; }
        private float ExternalAlpha { get; set; } = 1;
        private bool InteractionEnabled { get; set; } = true;

        public V2FilterRangeSlider(BindableFloat minimum, BindableFloat maximum, V2FilterRangeStyle style, float minimumSeparation = 0, bool fadeThumbOnHover = true)
        {
            Minimum = minimum;
            Maximum = maximum;
            MinimumSeparation = Math.Max(0, minimumSeparation);
            Style = style;
            Size = new ScalableVector2(style.Width, style.ThumbHeight);

            Track = new Sprite
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                Size = new ScalableVector2(style.Width, style.TrackHeight),
                Image = RoundedRectTextureCache.Get(style.Width, style.TrackHeight,
                    style.TrackCornerRadius),
                Tint = style.TrackColor
            };
            SelectedTrack = new Sprite
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                Height = style.TrackHeight,
                Image = RoundedRectTextureCache.Get(style.Width, style.TrackHeight,
                    style.TrackCornerRadius),
                Tint = style.SelectedTrackColor
            };

            MinimumThumb = CreateThumb(value => SetMinimum(value), true, fadeThumbOnHover);
            MaximumThumb = CreateThumb(value => SetMaximum(value), false, fadeThumbOnHover);
            MinimumThumb.OtherThumb = MaximumThumb;
            MaximumThumb.OtherThumb = MinimumThumb;
            Minimum.ValueChanged += OnValueChanged;
            Maximum.ValueChanged += OnValueChanged;
            RefreshPositions();
        }

        public override void Destroy()
        {
            Minimum.ValueChanged -= OnValueChanged;
            Maximum.ValueChanged -= OnValueChanged;
            base.Destroy();
        }

        internal void SetExternalAlpha(float alpha)
        {
            ExternalAlpha = MathHelper.Clamp(alpha, 0, 1);
            ApplyInteractionState();
        }

        internal void SetInteractionEnabled(bool enabled)
        {
            InteractionEnabled = enabled;
            ApplyInteractionState();
        }

        private void ApplyInteractionState()
        {
            var acceptsInput = InteractionEnabled && ExternalAlpha > 0.001f;
            MinimumThumb.IsInteractionEnabled = acceptsInput;
            MinimumThumb.IsClickable = acceptsInput;
            MaximumThumb.IsInteractionEnabled = acceptsInput;
            MaximumThumb.IsClickable = acceptsInput;

            var alpha = ExternalAlpha * (InteractionEnabled ? 1 : DisabledOpacity);
            Track.Alpha = alpha;
            SelectedTrack.Alpha = alpha;
            MinimumThumb.Alpha = alpha;
            MaximumThumb.Alpha = alpha;
        }

        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();
            if (Track != null)
                RefreshPositions();
        }

        private RangeThumb CreateThumb(Action<float> dragged, bool isMinimum, bool fadeOnHover) => new RangeThumb(dragged, isMinimum)
        {
            Parent = this,
            Alignment = Alignment.MidLeft,
            Size = new ScalableVector2(Style.ThumbWidth, Style.ThumbHeight),
            CornerRadius = Style.ThumbCornerRadius,
            Tint = Style.ThumbColor,
            PerformHoverFade = fadeOnHover,
            Depth = 50
        };

        private void SetMinimum(float normalized)
        {
            var value = Minimum.MinValue + normalized * (Minimum.MaxValue - Minimum.MinValue);
            Minimum.Value = Math.Min(value, Maximum.Value - MinimumSeparation);
        }

        private void SetMaximum(float normalized)
        {
            var value = Maximum.MinValue + normalized * (Maximum.MaxValue - Maximum.MinValue);
            Maximum.Value = Math.Max(value, Minimum.Value + MinimumSeparation);
        }

        private void OnValueChanged(object? sender, BindableValueChangedEventArgs<float> args) =>
            RefreshPositions();

        private void RefreshPositions()
        {
            if (Track == null || MinimumThumb == null || MaximumThumb == null)
                return;

            Track.Width = Width;
            Track.Image = RoundedRectTextureCache.Get(Width, Style.TrackHeight,
                Style.TrackCornerRadius);

            var usableWidth = Math.Max(1, Width - Style.ThumbWidth);
            var minimumPosition = Normalize(Minimum.Value, Minimum.MinValue, Minimum.MaxValue) * usableWidth;
            var maximumPosition = Normalize(Maximum.Value, Maximum.MinValue, Maximum.MaxValue) * usableWidth;
            MinimumThumb.X = minimumPosition;
            MaximumThumb.X = maximumPosition;
            SelectedTrack.X = minimumPosition + Style.ThumbWidth / 2f;
            SelectedTrack.Width = Math.Max(1, maximumPosition - minimumPosition);
            SelectedTrack.Image = RoundedRectTextureCache.Get(SelectedTrack.Width, Style.TrackHeight, Style.TrackCornerRadius);
        }

        private static float Normalize(float value, float minimum, float maximum) =>
            maximum <= minimum ? 0 : MathHelper.Clamp((value - minimum) / (maximum - minimum), 0, 1);

        private sealed class RangeThumb : RoundedButton
        {
            private Action<float> Dragged { get; }
            private bool IsMinimum { get; }
            public RangeThumb OtherThumb { get; set; } = null!;

            public RangeThumb(Action<float> dragged, bool isMinimum)
            {
                Dragged = dragged;
                IsMinimum = isMinimum;
            }

            protected override bool IsMouseInClickArea()
            {
                if (!base.IsMouseInClickArea())
                    return false;

                if (OtherThumb == null || !ScreenRectangle.Intersects(OtherThumb.ScreenRectangle))
                    return true;

                // Split overlapping handles so both bounds remain draggable at small gaps
                var middle = (ScreenRectangle.Center.X + OtherThumb.ScreenRectangle.Center.X) / 2f;
                return IsMinimum ? MouseManager.CurrentState.X < middle : MouseManager.CurrentState.X >= middle;
            }

            protected override void OnHeld(GameTime gameTime)
            {
                base.OnHeld(gameTime);
                var parent = Parent;
                if (parent == null)
                    return;

                var usableWidth = Math.Max(1, parent.Width - Width);
                var localX = MouseManager.CurrentState.X - parent.ScreenRectangle.X - Width / 2f;
                Dragged(MathHelper.Clamp(localX / usableWidth, 0, 1));
            }
        }
    }

}
