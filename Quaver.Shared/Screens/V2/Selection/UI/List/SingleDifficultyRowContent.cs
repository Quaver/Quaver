using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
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
        private SkinV2FillSprite Background { get; }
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
        private Color DifficultyStatColor { get; }
        private WobbleFontStore TitleFont { get; }

        internal Drawable BackgroundEditorSurface => Background;
        internal Drawable DifficultyPillEditorSurface => DifficultyPill;
        internal Drawable StatsEditorSurface => StatsLayout;

        internal SingleDifficultyRowContent(MapsetList list)
        {
            List = list;
            Config = list.SingleDifficultyRowConfig;
            DifficultyStatColor = SkinV2Color.Parse(Config.DifficultyStatColor);
            TitleFont = FontManager.GetWobbleFont(Config.TitleFont);

            var margin = (int) Math.Ceiling(Config.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            var defaultBackground = RoundedRectTextureCache.Get(textureSize, textureSize, Config.CornerRadius);
            Background = new SkinV2FillSprite
            {
                Parent = this,
                UsePreviousSpriteBatchOptions = true
            };
            SkinV2FillRenderer.Bind(Background, this, List.SingleDifficultyBackground, defaultBackground, margin);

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
                CacheLabel = false,
                IsClickable = false,
                IsInteractionEnabled = false,
                PerformHoverFade = false,
                UsePreviousSpriteBatchOptions = true
            };
            SkinV2FillRenderer.Bind(DifficultyPill, List.SingleDifficultyPill);
            DifficultyPill.SetIcon(CapsuleIcons.Get(CapsuleIcon.AreaChart), CapsuleIcons.GetDisplaySize(CapsuleIcon.AreaChart, CapsuleIcons.IconHeight));
            DifficultyPill.Icon.Tint = DifficultyStatColor;

            Title = new MarqueeSpriteText(TitleFont, "", Config.TitleFontSize, 1, cacheText: false)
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

            var color = ColorHelper.DifficultyToColor((float) map.DifficultyFromMods(ModManager.Mods));
            var title = map.DifficultyName;
            if (Title.TextSprite.Text != title)
            {
                Title.TextSprite.Text = title;
                Title.ResetPosition();
            }
            Title.TextSprite.Tint = color;

            DifficultyPill.SetLabel(TitleFont, map.DifficultyFromMods(ModManager.Mods).ToString("0.00", CultureInfo.InvariantCulture), Config.DifficultyPillFontSize, color);
            DifficultyPill.Icon.Tint = color;
            DifficultyPill.Width = Math.Max(Config.DifficultyPillMinimumWidth, DifficultyPill.Icon.Width + 8 + DifficultyPill.Label.Width + Config.DifficultyPillHorizontalPadding);

            SetGrade(map);
            if (List.SingleDifficultyConfig.ShowLengthStat)
                DurationValue.Text = DifficultyRow.GetDurationStatText(map);
            if (List.SingleDifficultyConfig.ShowBpmStat)
                BpmValue.Text = DifficultyRow.GetBpmStatText(map);
            if (List.SingleDifficultyConfig.ShowLongNoteStat)
                LongNoteValue.Text = DifficultyRow.GetLongNoteStatText(map);

            UpdateLayout(width);
        }

        private void SetGrade(Map map)
        {
            GradeSprite.Parent = BadgeLayout;
            GradeSprite.Region = GlobalGameplayAssets.GetGrade(map.OnlineGrade);
            GradeSprite.Size = new ScalableVector2(List.Config.SingleDifficultyGradeSize, List.Config.SingleDifficultyGradeSize);
            GradeSprite.Alpha = 1;
            GradeSprite.Visible = true;
            BadgeLayout.SetItemOptions(GradeSprite, new FlexItemOptions { Order = -1, Shrink = 0 });
        }

        private void UpdateLayout(float width)
        {
            var height = Height;
            var iconSize = Config.DifficultyStatIconSize;
            DurationIcon.Size = BpmIcon.Size = LongNoteIcon.Size = new ScalableVector2(iconSize, iconSize);
            DurationIcon.Tint = BpmIcon.Tint = LongNoteIcon.Tint = DifficultyStatColor;
            DurationValue.FontSize = BpmValue.FontSize = LongNoteValue.FontSize = Config.DifficultyStatFontSize;
            DurationValue.Tint = BpmValue.Tint = LongNoteValue.Tint = DifficultyStatColor;

            var statsWidth = 0f;
            var visibleStats = 0;
            UpdateStatVisibility(DurationStatLayout, List.SingleDifficultyConfig.ShowLengthStat, List.DifficultyDurationStatWidth, -2, ref statsWidth, ref visibleStats);
            UpdateStatVisibility(BpmStatLayout, List.SingleDifficultyConfig.ShowBpmStat, List.DifficultyBpmStatWidth, -1, ref statsWidth, ref visibleStats);
            UpdateStatVisibility(LongNoteStatLayout, List.SingleDifficultyConfig.ShowLongNoteStat, List.DifficultyLongNoteStatWidth, 0, ref statsWidth, ref visibleStats);

            if (visibleStats > 1)
                statsWidth += Config.DifficultyStatGroupGap * (visibleStats - 1);

            var hasStats = visibleStats > 0;
            StatsLayout.Visible = hasStats;
            Drawable statsParent = hasStats ? Layout : this;
            if (StatsLayout.Parent != statsParent)
                StatsLayout.Parent = statsParent;
            if (hasStats)
                Layout.SetItemOptions(StatsLayout, new FlexItemOptions { Basis = statsWidth, Shrink = 0 });
            StatsLayout.ColumnGap = Config.DifficultyStatGroupGap;
            StatsLayout.Size = new ScalableVector2(statsWidth, height);

            BadgeLayout.ColumnGap = Config.DifficultyGradeGap;
            BadgeLayout.Size = new ScalableVector2(
                DifficultyPill.Width + (GradeSprite.Visible ? List.Config.SingleDifficultyGradeSize + Config.DifficultyGradeGap : 0),
                height);
            BadgeLayout.SetItemOptions(DifficultyPill, new FlexItemOptions { Basis = DifficultyPill.Width, Shrink = 0 });
            if (GradeSprite.Parent == BadgeLayout)
                BadgeLayout.SetItemOptions(GradeSprite, new FlexItemOptions { Basis = List.Config.SingleDifficultyGradeSize, Order = -1, Shrink = 0 });
            MainLayout.SetItemOptions(BadgeLayout, new FlexItemOptions { Basis = BadgeLayout.Width, Shrink = 0 });

            var statsGap = hasStats ? Config.DifficultyStatsGap : 0;
            MainLayout.ColumnGap = Config.DifficultyContentGap;
            MainLayout.Size = new ScalableVector2(
                Math.Max(1, width - List.Config.SingleDifficultyLeftPadding - Config.DifficultyRightPadding - statsGap - StatsLayout.Width),
                height);

            var titleWidth = Math.Max(1, MainLayout.Width - BadgeLayout.Width - Config.DifficultyContentGap);
            Title.Size = new ScalableVector2(titleWidth, Title.TextSprite.Height);

            Layout.ColumnGap = statsGap;
            Layout.Position = new ScalableVector2(List.Config.SingleDifficultyLeftPadding, 0);
            Layout.Size = new ScalableVector2(
                Math.Max(1, width - List.Config.SingleDifficultyLeftPadding - Config.DifficultyRightPadding),
                height);

            if (DurationStatLayout.Visible)
                DurationStatLayout.RefreshLayout();
            if (BpmStatLayout.Visible)
                BpmStatLayout.RefreshLayout();
            if (LongNoteStatLayout.Visible)
                LongNoteStatLayout.RefreshLayout();
            if (hasStats)
                StatsLayout.RefreshLayout();
            BadgeLayout.RefreshLayout();
            MainLayout.RefreshLayout();
            Layout.RefreshLayout();
        }

        private void UpdateStatVisibility(FlexContainer layout, bool visible, float width, int order, ref float statsWidth, ref int visibleStats)
        {
            layout.Visible = visible;
            layout.Parent = visible ? StatsLayout : this;
            if (!visible)
                return;

            ConfigureStatColumn(layout, width, order);
            statsWidth += width;
            visibleStats++;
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
            var value = new SpriteTextPlus(FontManager.GetWobbleFont(Config.Font), "", Config.DifficultyStatFontSize, cache: false)
            {
                Parent = parent,
                Tint = DifficultyStatColor,
                UsePreviousSpriteBatchOptions = true
            };
            parent.SetItemOptions(value, new FlexItemOptions { Shrink = 0 });
            return value;
        }
    }
}
