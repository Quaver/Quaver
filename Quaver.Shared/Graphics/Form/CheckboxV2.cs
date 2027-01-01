using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;

namespace Quaver.Shared.Graphics.Form
{
    /// <summary>
    ///     Shared checkbox component
    /// </summary>
    public class CheckboxV2 : RoundedButton
    {
        private static readonly Color UncheckedColor = new(39, 48, 56);

        private bool _isChecked;

        public event EventHandler? ValueEdited;

        /// <summary>
        ///     Disable this when another component owns the selection rules
        /// </summary>
        public bool AutoToggle { get; set; } = true;

        public Func<bool>? InputGate { get; set; }

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                _isChecked = value;
                Tint = value ? Color.White : UncheckedColor;
                Icon.Visible = value;
            }
        }

        public CheckboxV2()
        {
            Size = new ScalableVector2(20, 20);
            CornerRadius = 2;
            PerformHoverFade = false;
            UsePreviousSpriteBatchOptions = true;
            SetIcon(GlobalIcons.Get(GlobalIcon.Check), new Vector2(40, 40));
            Icon.Tint = Color.Black;
            IsChecked = false;
            Clicked += OnClicked;
        }

        private void OnClicked(object? sender, EventArgs args)
        {
            if (!AutoToggle)
                return;

            IsChecked = !IsChecked;
            ValueEdited?.Invoke(this, EventArgs.Empty);
        }

        public void SetInteractionEnabled(bool enabled)
        {
            var wasEnabled = IsInteractionEnabled || IsClickable;
            IsClickable = enabled;
            IsInteractionEnabled = enabled;
            if (wasEnabled && !enabled)
                Update(new GameTime());
        }

        protected override bool IsMouseInClickArea() => base.IsMouseInClickArea() && (InputGate?.Invoke() ?? true);

        public override void Destroy()
        {
            Clicked -= OnClicked;
            
            ValueEdited = null;
            InputGate = null;
            
            base.Destroy();
        }
    }
}
