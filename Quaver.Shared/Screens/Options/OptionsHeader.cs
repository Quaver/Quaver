using Quaver.Shared.Assets;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Options.Search;
using Quaver.Shared.Screens.Options.Sections;
using Wobble.Assets;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Options
{
    public class OptionsHeader : Sprite
    {
        /// <summary>
        /// </summary>
        private Bindable<string> CurrentSearchQuery { get; }

        /// <summary>
        ///     Whether or not an option is currently focused
        /// </summary>
        private Bindable<bool> IsOptionFocused { get; }

        /// <summary>
        /// </summary>
        public static int HEIGHT { get; } = 66;

        /// <summary>
        /// </summary>
        private Bindable<OptionsSection> SelectedSection { get; }

        /// <summary>
        /// </summary>
        private SpriteTextPlus TextOptionsMenu { get; set; } = null!;

        /// <summary>
        /// </summary>
        private float SidebarWidth { get; }

        /// <summary>
        /// </summary>
        private SpriteTextPlus ActiveSectionText { get; set; } = null!;

        /// <summary>
        /// </summary>
        private OptionsHeaderSearch SearchBox { get; set; } = null!;

        /// <summary>
        /// </summary>
        /// <param name="selectedSection"></param>
        /// <param name="width"></param>
        /// <param name="sidebarWidth"></param>
        /// <param name="searchQuery"></param>
        /// <param name="isOptionFocused"></param>
        public OptionsHeader(Bindable<OptionsSection> selectedSection, float width, float sidebarWidth,
            Bindable<string> searchQuery, Bindable<bool> isOptionFocused)
        {
            SelectedSection = selectedSection;
            IsOptionFocused = isOptionFocused;
            SidebarWidth = sidebarWidth;
            CurrentSearchQuery = searchQuery;

            Size = new ScalableVector2(width, HEIGHT);
            Image = UserInterface.OptionsHeader;

            CreateTextOptionsMenu();
            CreateActiveSectionText();
            CreateSearchBox();

            SelectedSection.ValueChanged += OnSelectedSectionChanged;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            // ReSharper disable once DelegateSubtraction
            SelectedSection.ValueChanged -= OnSelectedSectionChanged;
            base.Destroy();
        }

        /// <summary>
        /// </summary>
        private void CreateTextOptionsMenu()
        {
            TextOptionsMenu = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                OptionsLocalization.Get("OPTIONS MENU"), 20)
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                X = 20
            };
        }

        /// <summary>
        /// </summary>
        private void CreateActiveSectionText()
        {
            ActiveSectionText = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "", 18)
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                X = SidebarWidth + 20
            };

            UpdateActiveSectionText();
        }

        /// <summary>
        /// </summary>
        private void UpdateActiveSectionText() => ScheduleUpdate(() =>
        {
            ActiveSectionText.Text = OptionsLocalization.GetSectionSettings(SelectedSection.Value);
        });

        /// <summary>
        /// </summary>
        private void CreateSearchBox()
        {
            SearchBox = new OptionsHeaderSearch(CurrentSearchQuery, IsOptionFocused)
            {
                Parent = this,
                Alignment = Alignment.MidRight,
                X = -20
            };
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnSelectedSectionChanged(object? sender, BindableValueChangedEventArgs<OptionsSection> e)
            => UpdateActiveSectionText();
    }
}
