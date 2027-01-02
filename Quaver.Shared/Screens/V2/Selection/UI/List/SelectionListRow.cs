using System;
using Microsoft.Xna.Framework;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    /// <summary>
    ///     Provides selection and interaction behavior shared by mapset and difficulty rows
    /// </summary>
    internal abstract class SelectionListRow : PoolableSprite<SelectionListEntry>
    {
        protected MapsetList List { get; }
        protected SkinV2SelectionRowConfig Config { get; }
        protected virtual bool DrawsCustomBackground => false;
        protected virtual bool UsesInteractionOverlay => false;
        protected virtual float RightInset => 0;
        protected virtual int RowHeight => Config.Height;
        protected bool IsHovered => Button.IsHovered;

        private SkinV2FillSprite Background { get; }
        private RowButton Button { get; }
        private Color NormalColor { get; }
        protected virtual Color NormalBackgroundColor => NormalColor;
        private Color HoverColor { get; }
        private Color SelectedColor { get; }
        private float BoundContentWidth { get; set; }
        private bool ContentBound { get; set; }

        public override int HEIGHT => RowHeight + List.Config.Gap;

        protected SelectionListRow(MapsetList list, SelectionListEntry item, int index, SkinV2SelectionRowConfig config) : base(list, item, index)
        {
            List = list;
            Config = config;
            SetChildrenAlpha = true;

            NormalColor = SkinV2Color.Parse(Config.Background.Color);
            HoverColor = SkinV2Color.Parse(Config.HoveredBackgroundColor);
            SelectedColor = SkinV2Color.Parse(Config.SelectedBackgroundColor);

            Background = new SkinV2FillSprite
            {
                Parent = this,
                UsePreviousSpriteBatchOptions = true
            };
            Button = new RowButton(list, this)
            {
                Parent = this,
                UsePreviousSpriteBatchOptions = true
            };
            Button.Clicked += OnClicked;
            Button.RightClicked += OnRightClicked;
            SizeChanged += OnSizeChanged;
        }

        public override void UpdateContent(SelectionListEntry item, int index)
        {
            var sameItem = ContentBound && Item.HasSameItem(item);
            Item = item;
            Index = index;
            List.AttachRow(this);
            var contentWidth = V2Scrollbar.GetContentWidth(List);

            if (sameItem && BoundContentWidth == contentWidth && Height == RowHeight)
            {
                UpdateRowLayout(Math.Min(Width, GetRowWidth()));
                SyncVisualState();
                UpdateBackgroundTint();
                return;
            }

            ContentBound = true;
            BoundContentWidth = contentWidth;
            Button.ResetInteractionState();

            var backgroundTexture = List.GetRowBackground(Item);
            if (Background.Image != backgroundTexture)
                Background.Image = backgroundTexture;

            var cornerMargin = List.HasDifficultyImage && Item.IsDifficulty ? 0 : (int) Math.Ceiling(Config.CornerRadius);
            if (Background.Margins.Left != cornerMargin)
                Background.Margins = new SliceMargins(cornerMargin);

            UpdateRowContent(sameItem);

            var rowWidth = GetRowWidth();
            var targetX = contentWidth - rowWidth - RightInset;

            if (Width != rowWidth || Height != RowHeight)
            {
                // OnSizeChanged updates X, Background.Size, Button.Size, and calls UpdateRowLayout(Width).
                Size = new ScalableVector2(rowWidth, RowHeight);
            }
            else
            {
                if (X != targetX)
                    X = targetX;

                UpdateRowLayout(rowWidth);
            }

            SyncVisualState();
            UpdateBackgroundTint();
        }

        protected abstract void UpdateRowContent(bool sameItem);

        protected abstract void UpdateRowLayout(float rowWidth);

        protected virtual void SyncVisualState()
        {
        }

        protected virtual void UpdateRow(GameTime gameTime)
        {
        }

        internal abstract void RefreshDynamicContent();

        private int GetRowWidth() => Math.Min(Config.Width, (int) V2Scrollbar.GetContentWidth(List));

        private void OnSizeChanged(object? sender, ScalableVector2 size)
        {
            if (IsDisposed || Button.IsDisposed)
                return;

            X = V2Scrollbar.GetContentWidth(List) - Width - RightInset;
            if (List.HasDifficultyImage && Item.IsDifficulty)
                List.DifficultyFill.Resize(Background, Size);
            else
                Background.Size = Size;
            Button.Size = Size;

            UpdateRowLayout(Width);
        }

        public override void Update(GameTime gameTime)
        {
            if (!Visible)
                return;

            Button.IsInteractionEnabled = List.CanInteractWithPointer && List.IsInteractive(Item);
            UpdateRow(gameTime);
            UpdateBackgroundTint();

            base.Update(gameTime);
        }

        private void UpdateBackgroundTint()
        {
            if (List.HasDifficultyImage && Item.IsDifficulty)
            {
                Background.Tint = List.IsSelected(Item) ? Color.Lerp(Color.White, SelectedColor, 0.25f)
                    : Button.IsHovered ? Color.Lerp(Color.White, HoverColor, 0.2f) : Color.White;
                return;
            }

            Background.Tint = DrawsCustomBackground
                ? Color.Transparent
                : UsesInteractionOverlay ? NormalBackgroundColor
                : List.IsSelected(Item) ? SelectedColor : Button.IsHovered ? HoverColor : NormalBackgroundColor;
        }

        protected MarqueeSpriteText CreateText(string font, int size, string color)
        {
            var text = new MarqueeSpriteText(FontManager.GetWobbleFont(font), "", size, 1, cacheText: false)
            {
                Parent = this,
                IsActive = true,
                UsePreviousSpriteBatchOptions = true
            };
            text.TextSprite.Tint = SkinV2Color.Parse(color);
            return text;
        }

        protected static void SetText(MarqueeSpriteText text, string value, int width)
        {
            var changed = text.TextSprite.Text != value || text.Width != width;

            text.TextSprite.Text = value;
            text.Size = new ScalableVector2(width, text.TextSprite.Height);

            if (changed)
                text.ResetPosition();
        }

        internal void SetActive(bool active)
        {
            if (!active)
            {
                Button.ResetInteractionState();
                ContentBound = false;
            }

            Visible = active;
        }

        private void OnClicked(object? sender, EventArgs args) => List.Select(Item);

        private void OnRightClicked(object? sender, EventArgs args) => List.ShowContextMenu(Item);

        public override void DrawToSpriteBatch()
        {
        }

        public override void Destroy()
        {
            SizeChanged -= OnSizeChanged;
            Button.Clicked -= OnClicked;
            Button.RightClicked -= OnRightClicked;

            base.Destroy();
        }

        /// <summary>
        ///     Restricts row click handling to the active Song Select viewport
        /// </summary>
        private sealed class RowButton(MapsetList list, SelectionListRow row) : ImageButton(WobbleAssets.WhiteBox)
        {
            protected override bool IsMouseInClickArea() => list.CanInteractWithPointer && list.IsInteractive(row.Item) && list.IsHovered() && base.IsMouseInClickArea();

            public override void DrawToSpriteBatch()
            {
            }
        }
    }
}
