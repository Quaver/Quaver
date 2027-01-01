using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Wobble.Graphics.Shaders;
using Quaver.Shared.Helpers;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Form;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Options.Search
{
    public class OptionsHeaderSearch : Textbox
    {
        /// <summary>
        ///     The current search term to be used
        /// </summary>
        private Bindable<string> CurrentSearchQuery { get; }

        /// <summary>
        ///    Whether or not an option is currently focused
        /// </summary>
        private Bindable<bool> IsOptionFocused { get; }

        /// <summary>
        /// </summary>
        private Sprite SearchIcon { get; set; } = null!;

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="currentSearchQuery"></param>
        /// <param name="isOptionFocused"></param>
        public OptionsHeaderSearch(Bindable<string> currentSearchQuery, Bindable<bool> isOptionFocused)
            : base(new ScalableVector2(300, 34), FontManager.GetWobbleFont(Fonts.InterSemiBold), 18, "",
                OptionsLocalization.Get("Search for options..."))
        {
            CurrentSearchQuery = currentSearchQuery;
            IsOptionFocused = isOptionFocused;

            AllowSubmission = false;
            Tint = ColorHelper.HexToColor("#2F2F2F");
            AlwaysFocused = false;

            Image = RoundedRectTextureCache.Get(Width, Height, Height / 2f);
            InputText.UsePreviousSpriteBatchOptions = true;
            Cursor.UsePreviousSpriteBatchOptions = true;
            SelectedSprite.UsePreviousSpriteBatchOptions = true;

            CreateSearchIcon();

            StoppedTypingActionCalltime = 400;
            OnStoppedTyping += StoppedTyping;
        }

        /// <inheritdoc />
        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();

            if (Width <= 0 || Height <= 0)
                return;

            var texture = RoundedRectTextureCache.Get(Width, Height, Height / 2f);

            if (Image != texture)
                Image = texture;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        public override void Update(GameTime gameTime)
        {
            AlwaysFocused = !IsOptionFocused.Value;
            Focused = !IsOptionFocused.Value;

            HandleSearchIconAnimations(gameTime);
            base.Update(gameTime);
        }

        /// <summary>
        ///     Creates the search icon over the textbox
        /// </summary>
        private void CreateSearchIcon()
        {
            SearchIcon = new Sprite
            {
                Parent = this,
                Alignment = Alignment.MidRight,
                Size = new ScalableVector2(16, 16),
                X = -10,
                Image = FontAwesome.Get(FontAwesomeIcon.fa_magnifying_glass)
            };
        }

        /// <summary>
        ///     Animates the search icon when the text gets too long
        /// </summary>
        private void HandleSearchIconAnimations(GameTime gameTime)
        {
            var target = InputText.Width < Width - 20 - SearchIcon.Width ? 1 : 0;

            SearchIcon.Alpha = MathHelper.Lerp(SearchIcon.Alpha, target,
                (float)Math.Min(gameTime.ElapsedGameTime.TotalMilliseconds / 120, 1));
        }

        /// <summary>
        ///     Called when the user has stopped typing in the textbox
        /// </summary>
        /// <param name="filter"></param>
        private void StoppedTyping(string filter) => CurrentSearchQuery.Value = filter;
    }
}
