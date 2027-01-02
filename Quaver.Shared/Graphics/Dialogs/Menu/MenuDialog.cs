using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Quaver.Shared.Assets;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;

namespace Quaver.Shared.Graphics.Dialogs.Menu
{
    public class MenuDialog : DialogScreen
    {
        /// <summary>
        /// </summary>
        private MenuDialogBox DialogBox { get; set; } = null!;

        /// <summary>
        /// </summary>
        public List<IMenuDialogOption> Options { get; }

        /// <summary>
        /// </summary>
        private string Name { get; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public MenuDialog(string name, List<IMenuDialogOption> options) : base(0.85f)
        {
            Name = name;
            Options = options;
            CreateContent();

            Clicked += OnClicked;
        }
        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public sealed override void CreateContent()
        {
            DialogBox = new MenuDialogBox(this)
            {
                Parent = this,
                Alignment = Alignment.MidCenter
            };

            // ReSharper disable once ObjectCreationAsStatement
            new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), Name)
            {
                Parent = DialogBox,
                Y = -25,
                FontSize = 16,
            };
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        public override void HandleInput(GameTime gameTime)
        {
            if (KeyboardManager.IsUniqueKeyPress(Keys.Escape))
                DialogManager.Dismiss(this);
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnClicked(object? sender, EventArgs e)
        {
            if (!RectangleF.Contains(DialogBox.ScreenRectangle, MouseManager.CurrentState.Position))
                DialogManager.Dismiss(this);
        }
    }
}