using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    /// <summary>
    ///     Displays the compact difficulty summary embedded in single-difficulty mapset rows
    /// </summary>
    internal sealed class SingleDifficultyRowContent : Container
    {
        private MapsetList List { get; }
        private SkinV2SelectionRowConfig Config { get; }
        private NineSliceSprite Background { get; }
        private FlexContainer Layout { get; }
        private FlexContainer MainLayout { get; }
        private FlexContainer BadgeLayout { get; }
        private FlexContainer StatsLayout { get; }
        private FlexContainer DurationStatLayout { get; }
        private FlexContainer BpmStatLayout { get; }
        private FlexContainer LongNoteStatLayout { get; }
        private Sprite GradeSprite { get; }
        private RoundedButton DifficultyPill { get; }
        private MarqueeSpriteText Title { get; }
        private Sprite DurationIcon { get; }
        private Sprite BpmIcon { get; }
        private Sprite LongNoteIcon { get; }
        private SpriteTextPlus DurationValue { get; }
        private SpriteTextPlus BpmValue { get; }
        private SpriteTextPlus LongNoteValue { get; }

        internal SingleDifficultyRowContent(MapsetList list)
        {
            List = list;
            Config = list.DifficultyConfig;

            var margin = (int) Math.Ceiling(Config.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            Background = new NineSliceSprite
            {
                Parent = this,
                Image = RoundedRectTextureCache.Get(textureSize, textureSize, Config.CornerRadius),
                Margins = new SliceMargins(margin),
                Tint = SkinV2Color.Parse(Config.BackgroundColor),
                UsePreviousSpriteBatchOptions = true
            };

            Layout = new FlexContainer
            {
                Parent = this,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                JustifyContent = FlexJustifyContent.SpaceBetween,
                ColumnGap = Config.DifficultyStatsGap
            };

            MainLayout = new FlexContainer
            {
                Parent = Layout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.DifficultyContentGap
            };

            BadgeLayout = new FlexContainer
            {
                Parent = MainLayout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.DifficultyGradeGap
            };

            StatsLayout = new FlexContainer
            {
                Parent = Layout,
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                ColumnGap = Config.DifficultyStatGroupGap
            };

            DurationStatLayout = CreateStatLayout();
            BpmStatLayout = CreateStatLayout();
            LongNoteStatLayout = CreateStatLayout();
            GradeSprite = new Sprite { Parent = this, Visible = false, UsePreviousSpriteBatchOptions = true };

            DifficultyPill = new RoundedButton
            {
                Parent = BadgeLayout,
                WidthMode = ButtonSizeMode.Fixed,
                Height = List.Config.SingleDifficultyPillHeight,
                CornerRadius = List.Config.SingleDifficultyPillHeight / 2f,
                Tint = SkinV2Color.Parse(Config.DifficultyPillColor),
                IsClickable = false,
                IsInteractionEnabled = false,
                PerformHoverFade = false,
                UsePreviousSpriteBatchOptions = true
            };
            DifficultyPill.SetIcon(CapsuleIcons.Get(CapsuleIcon.AreaChart), CapsuleIcons.GetDisplaySize(CapsuleIcon.AreaChart, CapsuleIcons.IconHeight));
            DifficultyPill.Icon.Tint = SkinV2Color.Parse(Config.DifficultyStatColor);

            Title = new MarqueeSpriteText(FontManager.GetWobbleFont(Config.TitleFont), "", Config.TitleFontSize, 1)
            {
                Parent = MainLayout,
                IsActive = true,
                UsePreviousSpriteBatchOptions = true
            };

            DurationIcon = CreateStatIcon(DurationStatLayout, CapsuleIcons.Get(CapsuleIcon.Time));
            DurationValue = CreateStatValue(DurationStatLayout);

            BpmIcon = CreateStatIcon(BpmStatLayout, UserInterface.SelectionBpm);
            BpmValue = CreateStatValue(BpmStatLayout);

            LongNoteIcon = CreateStatIcon(LongNoteStatLayout, UserInterface.SelectionLongNotePercentage);
            LongNoteValue = CreateStatValue(LongNoteStatLayout);

            Layout.SetItemOptions(MainLayout, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1 });
            Layout.SetItemOptions(StatsLayout, new FlexItemOptions { Shrink = 0 });

            MainLayout.SetItemOptions(BadgeLayout, new FlexItemOptions { Shrink = 0 });
            MainLayout.SetItemOptions(Title, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1 });

            BadgeLayout.SetItemOptions(DifficultyPill, new FlexItemOptions { Shrink = 0 });

            StatsLayout.SetItemOptions(DurationStatLayout,  new FlexItemOptions { Order = -2, Shrink = 0 });
            StatsLayout.SetItemOptions(BpmStatLayout, new FlexItemOptions { Order = -1, Shrink = 0 });
            StatsLayout.SetItemOptions(LongNoteStatLayout, new FlexItemOptions { Order = 0, Shrink = 0 });
        }

        internal void SetMap(Map map, float width)
        {
            Size = new ScalableVector2(width, List.Config.SingleDifficultyContentHeight);
            Background.Size = Size;

            var color = ColorHelper.DifficultyToColor((float) map.DifficultyFromMods(ModManager.Mods));
            var title = map.DifficultyName;
            if (Title.TextSprite.Text != title)
            {
                Title.TextSprite.Text = title;
                Title.ResetPosition();
            }
            Title.TextSprite.Font = FontManager.GetWobbleFont(Config.TitleFont);
            Title.TextSprite.FontSize = Config.TitleFontSize;
            Title.TextSprite.Tint = color;

            DifficultyPill.SetLabel(FontManager.GetWobbleFont(Config.TitleFont), map.DifficultyFromMods(ModManager.Mods).ToString("0.00", CultureInfo.InvariantCulture), Config.DifficultyPillFontSize, color);
            DifficultyPill.Icon.Tint = color;
            DifficultyPill.Width = Math.Max(Config.DifficultyPillMinimumWidth, DifficultyPill.Icon.Width + 8 + DifficultyPill.Label.Width + Config.DifficultyPillHorizontalPadding);

            SetGrade(map);
            DurationValue.Text = DifficultyRow.GetDurationStatText(map);
            BpmValue.Text = DifficultyRow.GetBpmStatText(map);
            LongNoteValue.Text = DifficultyRow.GetLongNoteStatText(map);

            UpdateLayout(width);
        }

        private void SetGrade(Map map)
        {
            var texture = DifficultyRow.GetGradeTexture(map.OnlineGrade);
            if (texture == null)
            {
                GradeSprite.Visible = false;
                GradeSprite.Parent = this;
                return;
            }

            GradeSprite.Parent = BadgeLayout;
            GradeSprite.Image = texture;
            GradeSprite.Size = new ScalableVector2(List.Config.SingleDifficultyGradeSize, List.Config.SingleDifficultyGradeSize);
            GradeSprite.Alpha = 1;
            GradeSprite.Visible = true;
            BadgeLayout.SetItemOptions(GradeSprite, new FlexItemOptions { Order = -1, Shrink = 0 });
        }

        private void UpdateLayout(float width)
        {
            var height = Height;
            var statColor = SkinV2Color.Parse(Config.DifficultyStatColor);
            var iconSize = Config.DifficultyStatIconSize;
            DurationIcon.Size = BpmIcon.Size = LongNoteIcon.Size = new ScalableVector2(iconSize, iconSize);
            DurationIcon.Tint = BpmIcon.Tint = LongNoteIcon.Tint = statColor;
            DurationValue.FontSize = BpmValue.FontSize = LongNoteValue.FontSize = Config.DifficultyStatFontSize;
            DurationValue.Tint = BpmValue.Tint = LongNoteValue.Tint = statColor;

            ConfigureStatColumn(DurationStatLayout, List.DifficultyDurationStatWidth, -2);
            ConfigureStatColumn(BpmStatLayout, List.DifficultyBpmStatWidth, -1);
            ConfigureStatColumn(LongNoteStatLayout, List.DifficultyLongNoteStatWidth, 0);

            StatsLayout.ColumnGap = Config.DifficultyStatGroupGap;
            var statsWidth = DurationStatLayout.Width + Config.DifficultyStatGroupGap +
                             BpmStatLayout.Width + Config.DifficultyStatGroupGap +
                             LongNoteStatLayout.Width;
            StatsLayout.Size = new ScalableVector2(statsWidth, height);

            BadgeLayout.ColumnGap = Config.DifficultyGradeGap;
            BadgeLayout.Size = new ScalableVector2(
                DifficultyPill.Width + (GradeSprite.Visible ? List.Config.SingleDifficultyGradeSize + Config.DifficultyGradeGap : 0),
                height);

            MainLayout.ColumnGap = Config.DifficultyContentGap;
            MainLayout.Size = new ScalableVector2(
                Math.Max(1, width - List.Config.SingleDifficultyLeftPadding - Config.DifficultyRightPadding - Config.DifficultyStatsGap - StatsLayout.Width),
                height);

            var titleWidth = Math.Max(1, MainLayout.Width - BadgeLayout.Width - Config.DifficultyContentGap);
            Title.Size = new ScalableVector2(titleWidth, Title.TextSprite.Height);

            Layout.ColumnGap = Config.DifficultyStatsGap;
            Layout.Position = new ScalableVector2(List.Config.SingleDifficultyLeftPadding, 0);
            Layout.Size = new ScalableVector2(
                Math.Max(1, width - List.Config.SingleDifficultyLeftPadding - Config.DifficultyRightPadding),
                height);

            DurationStatLayout.RefreshLayout();
            BpmStatLayout.RefreshLayout();
            LongNoteStatLayout.RefreshLayout();
            StatsLayout.RefreshLayout();
            BadgeLayout.RefreshLayout();
            MainLayout.RefreshLayout();
            Layout.RefreshLayout();
        }

        private void ConfigureStatColumn(FlexContainer layout, float width, int order)
        {
            layout.Size = new ScalableVector2(width, Height);
            StatsLayout.SetItemOptions(layout, new FlexItemOptions { Basis = width, Order = order, Shrink = 0 });
        }

        private FlexContainer CreateStatLayout() => new()
        {
            Parent = StatsLayout,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            ColumnGap = Config.DifficultyStatItemGap
        };

        private Sprite CreateStatIcon(FlexContainer parent, TextureRegion image)
        {
            var icon = new Sprite
            {
                Parent = parent,
                Region = image,
                Size = new ScalableVector2(Config.DifficultyStatIconSize, Config.DifficultyStatIconSize),
                Tint = SkinV2Color.Parse(Config.DifficultyStatColor),
                UsePreviousSpriteBatchOptions = true
            };
            parent.SetItemOptions(icon, new FlexItemOptions { Basis = icon.Width, Shrink = 0 });
            return icon;
        }

        private SpriteTextPlus CreateStatValue(FlexContainer parent)
        {
            var value = new SpriteTextPlus(FontManager.GetWobbleFont(Config.Font), "", Config.DifficultyStatFontSize)
            {
                Parent = parent,
                Tint = SkinV2Color.Parse(Config.DifficultyStatColor),
                UsePreviousSpriteBatchOptions = true
            };
            parent.SetItemOptions(value, new FlexItemOptions { Shrink = 0 });
            return value;
        }
    }
}
