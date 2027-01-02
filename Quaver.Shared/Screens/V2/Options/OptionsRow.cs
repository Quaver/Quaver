using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.V2.Options.Model;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Options
{
    internal class OptionsRow : FlexContainer
    {

        private OptionsDefinition Definition { get; }

        private RoundedButton Label { get; }

        private RoundedButton TooltipIcon { get; } = null!;

        private IDisposable TooltipRegistration { get; set; } = null!;

        private Drawable Control { get; set; } = null!;

        public OptionsRow(OptionsDefinition definition, SkinV2OptionsContentConfig config)
        {
            Definition = definition;

            Size = new ScalableVector2(1, 54);
            Direction = FlexDirection.Row;
            AlignItems = FlexAlignItems.Center;
            ColumnGap = 10;

            Label = new RoundedButton
            {
                Parent = this,
                Size = new ScalableVector2(1, Height),
                CornerRadius = 6,
                Tint = SkinV2Color.Parse(config.RowBackgroundColor),
                PerformHoverFade = false,
                IsClickable = false
            };

            var labelText = Definition.LabelKeyCount.HasValue ? LocalizationManager.Get(Definition.LabelName, Definition.LabelKeyCount.Value) : LocalizationManager.Get(Definition.LabelName);
            Label.SetLabel(FontManager.GetWobbleFont(Fonts.InterBold), labelText, 18, SkinV2Color.Parse(config.RowTextColor));
            Label.Label.Alignment = Alignment.MidLeft;
            Label.Label.X = 15;

            if (!string.IsNullOrWhiteSpace(Definition.TooltipName))
            {
                const float iconSize = 32;
                const float hitSize = 32;
                TooltipIcon = new RoundedButton
                {
                    Parent = Label,
                    Alignment = Alignment.MidLeft,
                    X = Label.Label.X + Label.Label.Width + 2,
                    Size = new ScalableVector2(hitSize, hitSize),
                    CornerRadius = hitSize / 2f,
                    Tint = Color.Transparent,
                    PerformHoverFade = false,
                    IsClickable = false,
                    UsePreviousSpriteBatchOptions = true
                };
                TooltipIcon.SetIcon(GlobalIcons.Get(GlobalIcon.QuestionMark), new Vector2(iconSize));
                TooltipIcon.Icon.Tint = SkinV2Color.Parse(config.RowTextColor);
                TooltipIcon.Icon.Alpha = 0.85f;
                TooltipRegistration = TooltipIcon.AddTooltip(new TooltipOptions(LocalizationManager.Get(Definition.TooltipName))
                {
                    Anchor = TooltipAnchor.TopCenter,
                    MaximumWidth = 360
                });
            }

            SetItemOptions(Label, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 0 });
        }

        public void SetControl(Drawable control)
        {
            if (control == null)
                throw new ArgumentNullException(nameof(control));

            if (Control != null)
                throw new InvalidOperationException("This option row already has a control.");

            Control = control;

            // Dropdowns should be placed next to the option row, while others option types shoulld be included inside the row
            if (control is V2DropdownBase)
            {
                Control.Parent = this;
                Control.Height = Height;
                SetItemOptions(Control, new FlexItemOptions { Shrink = 0 });
            }
            else
            {
                Control.Parent = Label;
                Control.Alignment = Alignment.MidRight;
                Control.Position = new ScalableVector2(-15, 0);
            }

            RefreshLayout();
        }

        public override void Destroy()
        {
            TooltipRegistration?.Dispose();
            TooltipRegistration = null!;
            base.Destroy();
        }
    }
}
