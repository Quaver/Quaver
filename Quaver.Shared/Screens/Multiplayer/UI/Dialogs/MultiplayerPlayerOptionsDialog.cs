using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Assets;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Buttons;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;

namespace Quaver.Shared.Screens.Multiplayer.UI.Dialogs
{
    public class MultiplayerPlayerOptionsDialog : DialogScreen
    {
        /// <summary>
        /// </summary>
        private OnlineUser User { get; }

        /// <summary>
        /// </summary>
        private MultiplayerPlayerOptions Options { get; set; } = null!;

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="user"></param>
        public MultiplayerPlayerOptionsDialog(OnlineUser user) : base(0.85f)
        {
            User = user;
            CreateContent();
            Clicked += OnClicked;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public sealed override void CreateContent()
        {
            Options = new MultiplayerPlayerOptions(this, User)
            {
                Parent = this,
                Alignment = Alignment.MidCenter
            };

            // ReSharper disable once ObjectCreationAsStatement
            new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                MultiplayerLocalization.Get("OptionsFor", User.Username ?? MultiplayerLocalization.Get("Loading")))
            {
                Parent = Options,
                Y = -25,
                FontSize = 14,
            };
        }

        public override void Destroy()
        {
            ButtonManager.Remove(this);
            base.Destroy();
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
            if (!RectangleF.Contains(Options.ScreenRectangle, MouseManager.CurrentState.Position))
                DialogManager.Dismiss(this);
        }
    }
}
