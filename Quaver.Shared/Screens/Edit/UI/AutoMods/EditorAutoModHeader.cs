using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Assets;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Menu.UI.Jukebox;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Edit.UI.AutoMods
{
    public class EditorAutoModHeader : Sprite
    {
        private EditorAutoModPanel Panel { get; }

        private Sprite Gear { get; set; } = null!;

        private SpriteTextPlus Text { get; set; } = null!;

        private IconButton CloseButton { get; set; } = null!;

        public EditorAutoModHeader(EditorAutoModPanel panel)
        {
            Panel = panel;

            Image = UserInterface.AutoModPanelHeader;
            Size = new ScalableVector2(Panel.Width, ImageHeight);

            CreateGearIcon();
            CreateText();
            CreateCloseButton();
        }

        private void CreateGearIcon() => Gear = new Sprite
        {
            Parent = this,
            Alignment = Alignment.MidLeft,
            X = Height / 2,
            Size = new ScalableVector2(Height / 2, Height / 2),
            Image = UserInterface.AutoModHeaderGear
        };

        private void CreateText()
        {
            Text = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                LocalizationManager.Get("Screen_Editor_AutoMod"), 20)
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                X = Gear.X + Gear.Width + 10
            };
        }

        private void CreateCloseButton()
        {
            var img = FontAwesome.Get(FontAwesomeIcon.fa_times);

            CloseButton = new IconButton(img)
            {
                Parent = this,
                Alignment = Alignment.MidRight,
                X = -Height / 2,
                Size = Gear.Size,
                Depth = -1,
                Tint = new Color(249, 100, 93, 255)
            };

            CloseButton.Clicked += (sender, args) => Panel.Container.IsActive.Value = false;
        }
    }
}
