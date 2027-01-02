using System;
using System.Text.RegularExpressions;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Graphics;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Edit.Actions.Offset;
using Wobble.Graphics;
using Wobble.Graphics.UI.Form;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Edit.Dialogs
{
    public class EditorSetLiveMapOffsetDialog : YesNoDialog
    {
        private EditScreen Screen { get; }

        /// <summary>
        /// </summary>
        protected Textbox Textbox { get; set; } = null!;

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public EditorSetLiveMapOffsetDialog(EditScreen screen) : base(
            LocalizationManager.Get("Screen_Editor_SetLiveMapOffset"),
            LocalizationManager.Get("Screen_Editor_SetLiveMapOffsetMessage"))
        {
            Screen = screen;
            CreateTextbox();

            Panel.Height += 50;
            YesButton.Y = -30;
            NoButton.Y = YesButton.Y;

            YesButton.Clicked += (sender, args) => OnSubmit(Textbox.RawText);
        }

        /// <summary>
        /// </summary>
        private void CreateTextbox()
        {
            Textbox = new Textbox(new ScalableVector2(Panel.Width * 0.90f, 50), FontManager.GetWobbleFont(Fonts.InterSemiBold),
                20, ConfigManager.EditorLiveMapOffset.Value.ToString(),
                LocalizationManager.Get("Screen_Editor_SetLiveMapOffsetPlaceholder"), OnSubmit)
            {
                Parent = Panel,
                Alignment = Alignment.BotCenter,
                Y = -100,
                Tint = ColorHelper.HexToColor("#2F2F2F"),
                AlwaysFocused = true,
                AllowedCharacters = new Regex(@"^[0-9-]*$")
            };

            Textbox.AddBorder(ColorHelper.HexToColor("#363636"), 2);
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Close()
        {
            Textbox.Visible = false;
            base.Close();
        }

        private void OnSubmit(string s)
        {
            try
            {
                var val = int.Parse(s);
                ConfigManager.EditorLiveMapOffset.Value = val;
            }
            catch (Exception)
            {
                // ignored
            }
        }
    }
}
