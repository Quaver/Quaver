using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Buttons;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     A selectable list using Song Select's single difficulty row sizes, colors, and stats.
    /// </summary>
    internal sealed class DownloadingDifficultyList : PoolableScrollContainer<DownloadableMap>
    {
        private SkinV2SelectionListConfig ListConfig { get; }
        private SkinV2SelectionSingleDifficultyConfig SingleConfig { get; }
        internal SkinV2SelectionRowConfig RowConfig { get; }
        private Action<DownloadableMap> OnSelected { get; }
        private bool IsActive { get; set; }
        private int SelectedMapId { get; set; }
        internal int RowHeight => RowConfig.Height;
        internal int RowGap => ListConfig.Gap;
        internal float ContentWidth => V2Scrollbar.GetContentWidth(this);
        internal bool CanInteractWithPointer => IsActive && IsHovered() && DialogManager.IsInputAllowed(this) && !V2DropdownRegistry.HasActiveDropdown;
        internal Color BackgroundColor => SkinV2Color.Parse(SingleConfig.BackgroundColor);
        internal Color HoverColor => SkinV2Color.Parse(RowConfig.HoveredBackgroundColor);
        internal Color SelectedColor => SkinV2Color.Parse(RowConfig.SelectedBackgroundColor);
        internal Color TextColor => SkinV2Color.Parse(SingleConfig.TextColor);
        internal Color StatColor => SkinV2Color.Parse(SingleConfig.DifficultyStatColor);
        internal Color PillColor => SkinV2Color.Parse(SingleConfig.DifficultyPillColor);

        internal DownloadingDifficultyList(SkinV2SelectionListConfig listConfig, SkinV2SelectionRowConfig difficultyConfig, SkinV2SelectionSingleDifficultyConfig singleConfig, Action<DownloadableMap> onSelected)
            : base(new List<DownloadableMap>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            ListConfig = listConfig;
            SingleConfig = singleConfig;
            RowConfig = singleConfig.ToDifficultyRowConfig(difficultyConfig);
            OnSelected = onSelected;
            
            Tint = Color.Transparent;
            CapturesMouseWheelInput = true;
            ScrollSpeed = listConfig.ScrollSpeed;
            TimeToCompleteScroll = listConfig.ScrollMilliseconds;
            V2Scrollbar.Apply(this, listConfig.ScrollbarWidth, SkinV2Color.Parse(listConfig.ScrollbarColor), SkinV2Color.Parse(listConfig.ScrollbarTrackColor), listConfig.ScrollbarWidth / 2f);
            
            CreatePool();
        }

        internal void SetMaps(IReadOnlyList<DownloadableMap>? maps, DownloadableMap? selected)
        {
            DestroyPool();
            
            AvailableItems = maps?.OrderBy(map => map.DifficultyRating).ToList() ?? new List<DownloadableMap>();
            SelectedMapId = selected?.Id ?? 0;
            PoolStartingIndex = 0;
            PoolSize = CalculatePoolSize();
            ContentContainer.Width = ContentWidth;
            
            CreatePool();
            ContentContainer.Animations.Clear();
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = 0;
        }

        internal void ApplySize(ScalableVector2 size)
        {
            var widthChanged = Math.Abs(Width - size.X.Value) >= 0.5f;
            if (!widthChanged && Math.Abs(Height - size.Y.Value) < 0.5f)
                return;

            Size = size;
            ContentContainer.Width = ContentWidth;
            var poolSize = CalculatePoolSize();
            if (widthChanged || poolSize != PoolSize)
            {
                DestroyPool();
                PoolStartingIndex = 0;
                PoolSize = poolSize;
                CreatePool();
            }
            else
            {
                foreach (var row in Pool.OfType<DifficultyRow>())
                    row.Resize();
                RecalculateContainerHeight();
            }

            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY =
                MathHelper.Clamp(ContentContainer.Y, Math.Min(0, Height - ContentContainer.Height), 0);
        }

        internal void SetActive(bool active)
        {
            IsActive = active;
            InputEnabled = active;
        }

        internal bool IsSelected(DownloadableMap map) => map?.Id == SelectedMapId;

        internal void Select(DownloadableMap map)
        {
            if (map == null || SelectedMapId == map.Id)
                return;

            SelectedMapId = map.Id;
            foreach (var row in Pool.OfType<DifficultyRow>())
                row.RefreshSelection();
            OnSelected(map);
        }

        public override void Update(GameTime gameTime)
        {
            InputEnabled = CanInteractWithPointer;
            base.Update(gameTime);
        }

        public override void RecalculateContainerHeight(bool usePoolCount = false)
        {
            var count = usePoolCount ? Pool.Count : AvailableItems.Count;
            ContentContainer.Height = Math.Max(Height,
                RowHeight * count + RowGap * Math.Max(0, count - 1));
        }

        protected override float GetItemOffset(int index) => index * (RowHeight + RowGap);

        protected override int GetMiddleObjectIndex() =>
            (int) ((-ContentContainer.Y + Height / 2f) / (RowHeight + RowGap));

        protected override PoolableSprite<DownloadableMap> CreateObject(DownloadableMap item, int index) =>
            new DifficultyRow(this, item, index);

        private int CalculatePoolSize() => Math.Max(1,
            (int) Math.Ceiling(Math.Max(1, Height) / (RowHeight + RowGap)) + 2);

        private sealed class DifficultyRow : PoolableSprite<DownloadableMap>
        {
            private DownloadingDifficultyList List { get; }
            private SkinV2SelectionRowConfig Config => List.RowConfig;
            private NineSliceSprite Background { get; }
            private RowHitButton Button { get; }
            private MarqueeSpriteText DifficultyName { get; }
            private RoundedButton RatingPill { get; }
            private Sprite LongNoteIcon { get; }
            private Sprite TimeIcon { get; }
            private Sprite BpmIcon { get; }
            private SpriteTextPlus LongNoteValue { get; }
            private SpriteTextPlus TimeValue { get; }
            private SpriteTextPlus BpmValue { get; }
            private WobbleFontStore Font { get; }

            public override int HEIGHT => List.RowHeight + List.RowGap;

            internal DifficultyRow(DownloadingDifficultyList list, DownloadableMap item, int index)
                : base(list, item, index)
            {
                List = list;
                Font = FontManager.GetWobbleFont(Config.Font);
                Size = new ScalableVector2(Math.Max(1, list.ContentWidth), list.RowHeight);
                var radius = Config.CornerRadius;
                var corner = (int) Math.Ceiling(radius);
                Background = new NineSliceSprite
                {
                    Parent = this,
                    Image = RoundedRectTextureCache.Get(corner * 2 + 2, corner * 2 + 2, radius),
                    Margins = new SliceMargins(corner),
                    Size = Size,
                    UsePreviousSpriteBatchOptions = true
                };
                Button = new RowHitButton
                {
                    Parent = this,
                    Size = Size,
                    UsePreviousSpriteBatchOptions = true
                };
                Button.Clicked += OnClicked;

                DifficultyName = CreateText(Config.TitleFont, Config.TitleFontSize, List.TextColor);
                RatingPill = new RoundedButton
                {
                    Parent = this,
                    Height = Config.DifficultyPillHeight,
                    CornerRadius = Config.DifficultyPillHeight / 2f,
                    Tint = List.PillColor,
                    IsClickable = false,
                    IsInteractionEnabled = false,
                    PerformHoverFade = false,
                    CacheLabel = false,
                    UsePreviousSpriteBatchOptions = true
                };
                RatingPill.SetIcon(CapsuleIcons.Get(CapsuleIcon.AreaChart),
                    CapsuleIcons.GetDisplaySize(CapsuleIcon.AreaChart, Config.DifficultyStatIconSize));

                LongNoteIcon = CreateStatIcon(UserInterface.SelectionLongNotePercentage);
                TimeIcon = CreateStatIcon(CapsuleIcons.Get(CapsuleIcon.Time));
                BpmIcon = CreateStatIcon(UserInterface.SelectionBpm);
                LongNoteValue = CreateStatText();
                TimeValue = CreateStatText();
                BpmValue = CreateStatText();
                LongNoteIcon.Visible = LongNoteValue.Visible = list.SingleConfig.ShowLongNoteStat;
                TimeIcon.Visible = TimeValue.Visible = list.SingleConfig.ShowLengthStat;
                BpmIcon.Visible = BpmValue.Visible = list.SingleConfig.ShowBpmStat;
            }

            public override void UpdateContent(DownloadableMap item, int index)
            {
                Item = item;
                Index = index;
                
                SetText(DifficultyName, item.DifficultyName ?? string.Empty, (int) Width);
                
                var ratingColor = Quaver.Shared.Helpers.ColorHelper.DifficultyToColor((float) item.DifficultyRating);
                DifficultyName.TextSprite.Tint = ratingColor;
                RatingPill.SetLabel(Font, item.DifficultyRating.ToString("0.00", CultureInfo.InvariantCulture), Config.DifficultyPillFontSize, ratingColor);
                RatingPill.Icon.Tint = ratingColor;
                RatingPill.Width = Math.Max(Config.DifficultyPillMinimumWidth, RatingPill.Icon.Width + 8 + RatingPill.Label.Width + Config.DifficultyPillHorizontalPadding);
                
                LongNoteValue.Text = $"{item.LongNotePercentage:0.#}%";
                TimeValue.Text = TimeSpan.FromMilliseconds(Math.Max(0, item.Length)).ToString(@"m\:ss");
                BpmValue.Text = $"{item.Bpm:0.#} BPM";
                
                Resize();
            }

            internal void Resize()
            {
                var width = Math.Max(1, List.ContentWidth);
                if (Math.Abs(Width - width) >= 0.5f || Height != List.RowHeight)
                    Size = new ScalableVector2(width, List.RowHeight);
                Background.Size = Button.Size = Size;

                var left = List.ListConfig.SingleDifficultyContentInset + Config.DifficultyLeftPadding;
                var right = Width - Config.DifficultyRightPadding;
                RatingPill.Position = new ScalableVector2(left,(Height - RatingPill.Height) / 2f);
                var statRight = right;
                
                if (LongNoteIcon.Visible)
                    PlaceStat(LongNoteIcon, LongNoteValue, ref statRight);
                
                if (BpmIcon.Visible)
                    PlaceStat(BpmIcon, BpmValue, ref statRight);
                
                if (TimeIcon.Visible)
                    PlaceStat(TimeIcon, TimeValue, ref statRight);
                
                var nameLeft = RatingPill.X + RatingPill.Width + Config.DifficultyContentGap;
                var nameWidth = (int) Math.Max(1, statRight - Config.DifficultyStatsGap - nameLeft);
                SetText(DifficultyName, DifficultyName.TextSprite.Text, nameWidth);
                DifficultyName.Position = new ScalableVector2(nameLeft,
                    (Height - DifficultyName.TextSprite.CapHeight) / 2f - DifficultyName.TextSprite.CapTopOffset);
                
                RefreshSelection();
            }

            private void PlaceStat(Sprite icon, SpriteTextPlus value, ref float right)
            {
                value.Position = new ScalableVector2(right - value.Width,
                    (Height - value.Height) / 2f);
                
                icon.Position = new ScalableVector2(value.X - Config.DifficultyStatItemGap - icon.Width,
                    (Height - icon.Height) / 2f);
                
                right = icon.X - Config.DifficultyStatGroupGap;
            }

            internal void RefreshSelection()
            {
                Background.Tint = List.IsSelected(Item) ? List.SelectedColor :
                    Button.IsHovered && List.CanInteractWithPointer ? List.HoverColor : List.BackgroundColor;
            }

            public override void Update(GameTime gameTime)
            {
                Button.IsInteractionEnabled = List.CanInteractWithPointer;
                RefreshSelection();
                base.Update(gameTime);
            }

            private MarqueeSpriteText CreateText(string font, int size, Color tint)
            {
                var text = new MarqueeSpriteText(FontManager.GetWobbleFont(font), string.Empty, size, 1, cacheText: false)
                {
                    Parent = this,
                    IsActive = true,
                    UsePreviousSpriteBatchOptions = true
                };
                text.TextSprite.Tint = tint;
                return text;
            }

            private Sprite CreateStatIcon(TextureRegion region) => new()
            {
                Parent = this,
                Region = region,
                Size = new ScalableVector2(Config.DifficultyStatIconSize,
                    Config.DifficultyStatIconSize),
                Tint = List.StatColor,
                UsePreviousSpriteBatchOptions = true
            };

            private SpriteTextPlus CreateStatText() => new(Font, string.Empty,
                Config.DifficultyStatFontSize, cache: false)
            {
                Parent = this,
                Tint = List.StatColor,
                UsePreviousSpriteBatchOptions = true
            };

            private static void SetText(MarqueeSpriteText text, string value, int width)
            {
                var changed = text.TextSprite.Text != value || text.Width != width;
                text.TextSprite.Text = value;
                text.Size = new ScalableVector2(width, text.TextSprite.Height);
                if (changed)
                    text.ResetPosition();
            }

            private void OnClicked(object sender, EventArgs args) => List.Select(Item);

            public override void DrawToSpriteBatch()
            {
            }

            public override void Destroy()
            {
                Button.Clicked -= OnClicked;
                base.Destroy();
            }

            private sealed class RowHitButton : ImageButton
            {
                internal RowHitButton() : base(WobbleAssets.WhiteBox)
                {
                }

                public override void DrawToSpriteBatch()
                {
                }
            }
        }
    }
}
