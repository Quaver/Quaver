using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Options.Items;
using Quaver.Shared.Screens.Options.Sections;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;
using Wobble.Managers;
using RectangleF = MonoGame.Extended.RectangleF;

namespace Quaver.Shared.Screens.Options.Content
{
    public class OptionsContentContainer : ScrollContainer
    {
        /// <summary>
        /// </summary>
        private OptionsSection Section { get; }

        /// <summary>
        /// </summary>
        private List<IDisposable> HeaderTooltipRegistrations { get; } = new List<IDisposable>();

        /// <summary>
        /// </summary>
        private List<RoundedButton> HeaderTooltipButtons { get; } = new List<RoundedButton>();

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="section"></param>
        /// <param name="size"></param>
        public OptionsContentContainer(OptionsSection section, ScalableVector2 size) : base(size, size)
        {
            Section = section;
            Size = size;
            Alpha = 0;
            DestroyIfParentIsNull = false;
            Scrollbar.Width = 4;
            Scrollbar.X = 0;
            Scrollbar.Tint = ColorHelper.HexToColor("#636363");

            EasingType = Easing.OutQuint;
            TimeToCompleteScroll = 1200;
            ScrollSpeed = 320;

            Initialize();
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        public override void Update(GameTime gameTime)
        {
            var dropdownHovered = ButtonManager.Buttons.Find(x => x is DropdownItem item &&
                                                 GraphicsHelper.RectangleContains(x.ScreenRectangle, MouseManager.CurrentState.Position) &&
                                                 item.Dropdown.Opened) is not null;

            InputEnabled = GraphicsHelper.RectangleContains(ScreenRectangle, MouseManager.CurrentState.Position)
                           && !KeyboardManager.CurrentState.IsKeyDown(Keys.LeftAlt)
                           && !KeyboardManager.CurrentState.IsKeyDown(Keys.RightAlt)
                           && !dropdownHovered;

            base.Update(gameTime);

            ApplyHeaderVisibility();
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            foreach (var category in Section.Subcategories)
                category.ScrolledTo -= OnScrolledToCategory;

            DisposeHeaderTooltips();
            base.Destroy();
        }

        public void ReInitialize()
        {
            foreach (var category in Section.Subcategories)
                category.ScrolledTo -= OnScrolledToCategory;

            DisposeHeaderTooltips();

            for (var i = ContentContainer.Children.Count - 1; i >= 0; i--)
            {
                if (ContentContainer.Children[i] is SpriteTextPlus text)
                    text.Destroy();
            }

            Initialize();
        }

        public void ClearOptionItems()
        {
            foreach (var subcategory in Section.Subcategories)
            {
                foreach (var item in subcategory.Items)
                {
                    if (item.Parent != ContentContainer)
                        continue;

                    item.DestroyIfParentIsNull = false;
                    RemoveContainedDrawable(item);
                    item.DestroyIfParentIsNull = true;
                }
            }
        }

        public void ApplyVisibility(bool visible)
        {
            SetDrawableTreeVisible(this, visible);

            if (visible)
            {
                Scrollbar.Visible = true;

                foreach (var dropdown in GetDropdowns(this))
                    dropdown.ApplyItemVisibilityState();
            }
        }

        /// <summary>
        /// </summary>
        private void Initialize()
        {
            const float spacing = 24f;

            var totalHeight = spacing;

            var dropdowns = new List<OptionsItemDropdown>();

            foreach (var subcategory in Section.Subcategories)
            {
                // Create header if the subcategory has a valid name
                if (!string.IsNullOrEmpty(subcategory.Name))
                {
                    var header = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), subcategory.Name, 20)
                    {
                        Position = new ScalableVector2(28, totalHeight),
                        Tint = ColorHelper.HexToColor("#45D6F5")
                    };

                    AddContainedDrawable(header);

                    if (!string.IsNullOrWhiteSpace(subcategory.Tooltip))
                    {
                        var tooltipButton = new RoundedButton
                        {
                            Position = new ScalableVector2(Width - 86, totalHeight),
                            Size = new ScalableVector2(58, header.Height),
                            Tint = Color.Transparent,
                            PerformHoverFade = false,
                            IsClickable = false
                        };

                        var tooltipLabel = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "Mod", 16)
                        {
                            Parent = tooltipButton,
                            Position = new ScalableVector2(0, (tooltipButton.Height - 16) / 2),
                            Tint = ColorHelper.HexToColor("#45D6F5"),
                            UsePreviousSpriteBatchOptions = true
                        };

                        var tooltipIcon = new Sprite
                        {
                            Parent = tooltipButton,
                            Position = new ScalableVector2(tooltipButton.Width - 16,
                                (tooltipButton.Height - 16) / 2),
                            Size = new ScalableVector2(16, 16),
                            Image = FontAwesome.Get(FontAwesomeIcon.fa_question_sign),
                            Tint = ColorHelper.HexToColor("#45D6F5"),
                            UsePreviousSpriteBatchOptions = true
                        };

                        AddContainedDrawable(tooltipButton);
                        HeaderTooltipButtons.Add(tooltipButton);
                        HeaderTooltipRegistrations.Add(tooltipButton.AddTooltip(new TooltipOptions(subcategory.Tooltip)
                        {
                            Anchor = TooltipAnchor.TopCenter,
                            MaximumWidth = 360
                        }));
                    }

                    totalHeight += header.Height + 20;
                }

                foreach (var item in subcategory.Items)
                {
                    if (item is OptionsItemDropdown)
                        dropdowns.Add((OptionsItemDropdown)item);
                    else
                        AddContainedDrawable(item);

                    item.Alignment = Alignment.TopCenter;
                    item.Y = totalHeight;
                    item.ApplyVisibility(true);

                    totalHeight += item.Height + spacing;
                }
            }

            // Make sure all dropdowns appear on top
            for (var i = dropdowns.Count - 1; i >= 0; i--)
                AddContainedDrawable(dropdowns[i]);

            ContentContainer.Height = Math.Max(Height, totalHeight);

            foreach (var category in Section.Subcategories)
                category.ScrolledTo += OnScrolledToCategory;
        }

        /// <summary>
        /// </summary>
        private void DisposeHeaderTooltips()
        {
            foreach (var registration in HeaderTooltipRegistrations)
                registration.Dispose();

            HeaderTooltipRegistrations.Clear();

            foreach (var button in HeaderTooltipButtons)
                button.Destroy();

            HeaderTooltipButtons.Clear();
        }

        private static void SetDrawableTreeVisible(Drawable drawable, bool visible)
        {
            drawable.Visible = visible;

            foreach (var child in drawable.Children)
                SetDrawableTreeVisible(child, visible);
        }

        private static IEnumerable<Dropdown> GetDropdowns(Drawable drawable)
        {
            if (drawable is Dropdown currentDropdown)
                yield return currentDropdown;

            foreach (var child in drawable.Children)
            {
                foreach (var dropdown in GetDropdowns(child))
                    yield return dropdown;
            }
        }

        private void ApplyHeaderVisibility()
        {
            foreach (var child in ContentContainer.Children)
            {
                if (child is SpriteTextPlus text)
                    text.Visible = Visible && !RectangleF.Intersection(text.ScreenRectangle, ScreenRectangle).IsEmpty;
            }

            foreach (var button in HeaderTooltipButtons)
                button.Visible = Visible && !RectangleF.Intersection(button.ScreenRectangle, ScreenRectangle).IsEmpty;
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnScrolledToCategory(object? sender, EventArgs e)
        {
            if (sender is not OptionsSubcategory category)
                return;

            foreach (var child in ContentContainer.Children)
            {
                if (child is SpriteTextPlus text && text.Text == category.Name)
                {
                    ContentContainer.ClearAnimations();
                    ScrollTo(-text.Y + 22, 450);

                    break;
                }
            }
        }
    }
}
