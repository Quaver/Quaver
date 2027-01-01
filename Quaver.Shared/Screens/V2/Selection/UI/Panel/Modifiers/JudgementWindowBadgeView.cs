using System;
using Microsoft.Xna.Framework;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Judgements;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel.Modifiers
{
    /// <summary>
    ///     Renders either a built-in judgement preset sprite from <see cref="GlobalGameplayAssets"/>
    ///     or a custom pill with up to 4 characters of user-defined badge text.
    /// </summary>
    internal sealed class JudgementWindowBadgeView : Container
    {
        private const float HorizontalTextPadding = 10f;
        private const int DefaultFontSize = 14;
        private const int CompactFontSize = 12;

        private Sprite PillSprite { get; }
        private SpriteTextPlus CustomLabel { get; }

        internal JudgementWindowBadgeView(JudgementWindows? windows = null)
        {
            var size = GlobalGameplayAssets.JudgementDisplaySize;
            Size = new ScalableVector2(size.X, size.Y);

            PillSprite = new Sprite
            {
                Parent = this,
                Size = Size,
                Tint = Color.White,
                UsePreviousSpriteBatchOptions = true
            };

            CustomLabel = new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), string.Empty, DefaultFontSize)
            {
                Parent = this,
                Alignment = Alignment.MidCenter,
                Tint = Color.White,
                Visible = false,
                UsePreviousSpriteBatchOptions = true
            };

            SetWindows(windows);
        }

        internal void SetWindows(JudgementWindows? windows)
        {
            PillSprite.Region = ModifiersPanel.GetJudgementTexture(windows!);

            if (windows == null || windows.IsDefault)
            {
                CustomLabel.Visible = false;
                CustomLabel.Text = string.Empty;
                return;
            }

            var badge = JudgementWindowsDatabaseCache.GetBadge(windows);
            CustomLabel.Visible = true;
            CustomLabel.FontSize = DefaultFontSize;
            CustomLabel.Text = badge;

            var maxTextWidth = Math.Max(1f, Width - HorizontalTextPadding);
            if (CustomLabel.Width > maxTextWidth)
            {
                CustomLabel.FontSize = CompactFontSize;
                CustomLabel.Text = badge;
            }

            if (CustomLabel.Width > maxTextWidth)
                CustomLabel.TruncateWithEllipsis((int)Math.Floor(maxTextWidth));
        }

        internal void SetUsePreviousSpriteBatchOptions(bool usePrevious)
        {
            UsePreviousSpriteBatchOptions = usePrevious;
            PillSprite.UsePreviousSpriteBatchOptions = usePrevious;
            CustomLabel.UsePreviousSpriteBatchOptions = usePrevious;
        }
    }
}
