using Quaver.Shared.Assets;
using Quaver.Shared.Screens.Options;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Managers;

namespace Quaver.Shared.Graphics.Menu.Border.Components.Buttons
{
    public class IconTextButtonOptions : IconTextButton
    {
        public IconTextButtonOptions(string localizationKey = null!) : base(FontAwesome.Get(FontAwesomeIcon.fa_settings),
            FontManager.GetWobbleFont(Fonts.InterSemiBold),"Options", (sender, args) =>
            {
                DialogManager.Show(new OptionsDialog());
            }, localizationKey: localizationKey)
        {
        }
    }
}
