using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard
{
    internal sealed class LeaderboardList : PoolableScrollContainer<Score>
    {
        internal SkinV2Fill RowBackground { get; }
        internal SkinV2Fill RowHover { get; }
        private SkinV2SelectionLeaderboardConfig Config { get; }
        internal LeaderboardTheaterSelection TheaterSelection { get; }
        private Action<Score> ShowScoreMenu { get; }
        private Action<Score> ViewScoreAction { get; }
        private bool UsesScrollbar { get; }
        private bool SupportsEmptyMessage { get; }
        private bool DisplayEmptyMessage { get; set; }
        private bool IsActive { get; set; }
        private Score LeftPressedScore { get; set; } = null!;
        private Score RightPressedScore { get; set; } = null!;
        private bool LeftPressStartedWithDropdownOpen { get; set; }
        private bool RightPressStartedWithDropdownOpen { get; set; }
        private float ItemStride => Config.RowHeight + Config.Gap;
        private SpriteTextPlus EmptyMessage { get; }

        internal RoundedTextureCache AvatarCache { get; }
        internal LeaderboardRowsView RowsView { get; }
        internal bool ShowRank { get; }
        internal bool ShowBeatability { get; }
        internal bool IsScrollAreaHovered => UsesScrollbar && IsActive && IsHovered();
        internal bool IsSelectionActive => IsActive && TheaterSelection.Enabled;
        internal bool CanOpenContextMenu => IsActive && IsHovered();

        internal LeaderboardRow HoveredRow => Pool.OfType<LeaderboardRow>()
            .FirstOrDefault(row => row.Visible && row.ContainsPointer())!;
        internal LeaderboardRow VisibleRow => Pool.OfType<LeaderboardRow>().FirstOrDefault(row => row.Visible &&
            row.ScreenRectangle.Bottom > ScreenRectangle.Top && row.ScreenRectangle.Top < ScreenRectangle.Bottom)!;
        internal Drawable EmptyStateEditorSurface => EmptyMessage;

        internal LeaderboardList(SkinStoreV2Lease skin, SkinV2SelectionLeaderboardConfig config, Action<Score> showScoreMenu,
            Action<Score>? viewScore = null, bool showBeatability = true)
            : this(skin, config, new LeaderboardTheaterSelection(), showScoreMenu, viewScore: viewScore, showBeatability: showBeatability)
        {
        }

        internal LeaderboardList(SkinStoreV2Lease skin, SkinV2SelectionLeaderboardConfig config, LeaderboardTheaterSelection theaterSelection, Action<Score> showScoreMenu, bool usesScrollbar = true, bool showRank = true, bool supportsEmptyMessage = true, Action<Score>? viewScore = null, bool showBeatability = true)
            : base(new List<Score>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            Config = config;
            RowBackground = SkinV2FillRenderer.Resolve(skin, config.RowBackground);
            RowHover = SkinV2FillRenderer.Resolve(skin, config.RowHover);
            TheaterSelection = theaterSelection;
            ShowScoreMenu = showScoreMenu;
            ViewScoreAction = viewScore ?? ViewScore;
            UsesScrollbar = usesScrollbar;
            ShowRank = showRank;
            ShowBeatability = showBeatability;
            SupportsEmptyMessage = supportsEmptyMessage;
            DisplayEmptyMessage = supportsEmptyMessage;
            AvatarCache = new RoundedTextureCache((int) Config.AvatarSize, (int) Config.AvatarSize, Config.CornerRadius);
            
            RowsView = new LeaderboardRowsView(ContentContainer, Config);
            EmptyMessage = new SpriteTextPlus(FontManager.GetWobbleFont(Config.Font), SelectionLocalization.Get("No scores available. Be the first!").ToUpper(), Config.FontSize)
            {
                Parent = RowsView.TextLayer,
                Tint = SkinV2Color.Parse(Config.TextColor),
                Visible = false,
                UsePreviousSpriteBatchOptions = true
            };

            Tint = Color.Transparent;
            CapturesMouseWheelInput = UsesScrollbar;
            AllowScrollbarDragging = UsesScrollbar;
            AllowMiddleMouseDragging = UsesScrollbar;
            EasingType = Easing.OutQuint;
            TimeToCompleteScroll = 1200;
            ScrollSpeed = 220;

            if (UsesScrollbar)
                V2Scrollbar.Apply(this, Config.ScrollbarWidth, SkinV2Color.Parse(Config.ScrollbarColor), SkinV2Color.Parse(Config.ScrollbarTrackColor), Config.ScrollbarWidth / 2f);

            CreatePool();
            RowsView.Resize(ContentContainer.Size);
            TheaterSelection.Changed += OnTheaterSelectionChanged;

            RefreshEmptyState();
        }

        public override void Update(GameTime gameTime)
        {
            InputEnabled = IsScrollAreaHovered && DialogManager.IsInputAllowed(this) && !V2DropdownRegistry.HasActiveDropdown && !KeyboardManager.IsAltDown();

            if (MouseManager.IsUniquePress(MouseButton.Left))
            {
                LeftPressStartedWithDropdownOpen = V2DropdownRegistry.HasActiveDropdown;
                LeftPressedScore = (LeftPressStartedWithDropdownOpen ? null : GetScoreUnderPointer())!;
            }

            if (MouseManager.IsUniquePress(MouseButton.Right))
            {
                RightPressStartedWithDropdownOpen = V2DropdownRegistry.HasActiveDropdown;
                RightPressedScore = (RightPressStartedWithDropdownOpen ? null : GetScoreUnderPointer())!;
            }

            base.Update(gameTime);

            foreach (var row in Pool.OfType<LeaderboardRow>())
                row.UpdateHover();

            if (MouseManager.IsUniqueClick(MouseButton.Left))
            {
                var score = GetScoreUnderPointer();
                if (!LeftPressStartedWithDropdownOpen && !V2DropdownRegistry.HasActiveDropdown && ReferenceEquals(score, LeftPressedScore) && score != null)
                {
                    if (IsSelectionActive)
                        TheaterSelection.Toggle(score);
                    else
                        ViewScoreAction(score);
                }

                LeftPressedScore = null!;
                LeftPressStartedWithDropdownOpen = false;
            }

            if (MouseManager.IsUniqueClick(MouseButton.Right))
            {
                var score = GetScoreUnderPointer();
                if (!RightPressStartedWithDropdownOpen && ReferenceEquals(score, RightPressedScore) && score != null)
                    ShowContextMenu(score);

                RightPressedScore = null!;
                RightPressStartedWithDropdownOpen = false;
            }
        }

        private Score GetScoreUnderPointer()
        {
            if (SkinEditorController.PreviewActive || !CanOpenContextMenu || !DialogManager.IsInputAllowed(this) ||
                (!GameBase.Game.IsActive && !MouseManager.IsSyntheticInputEnabled))
                return null!;

            return (Pool.OfType<LeaderboardRow>().FirstOrDefault(row => row.Visible && row.ContainsPointer())?.Item)!;
        }

        private static void ViewScore(Score score)
        {
            if (OnlineManager.CurrentGame != null || GameBase.Game is not QuaverGame game || game.CurrentScreen is not SelectionScreen screen || !screen.CanHandleInput)
                return;

            screen.Exit(() => QuaverScreenFactory.CreateResults(MapManager.Selected.Value, score));
        }

        internal void SetActive(bool active)
        {
            IsActive = active;
            Visible = active;
            if (!active)
            {
                LeftPressedScore = null!;
                LeftPressStartedWithDropdownOpen = false;
                RightPressedScore = null!;
                RightPressStartedWithDropdownOpen = false;
            }
            foreach (var row in Pool.OfType<LeaderboardRow>())
                row.RefreshSelection();
        }

        internal void ShowContextMenu(Score score)
        {
            if (CanOpenContextMenu)
                ShowScoreMenu(score);
        }

        /// <summary>
        ///     Rebinds all of the rows to a fetched score list
        /// </summary>
        internal void SetScores(List<Score> scores, bool displayEmptyMessage = true)
        {
            DisplayEmptyMessage = displayEmptyMessage;
            RebuildPool(scores ?? new List<Score>(), true);

            ContentContainer.Animations.Clear();
            ContentContainer.Y = 0;
            TargetY = 0;
            PreviousTargetY = 0;
            PreviousContentContainerY = 0;
        }

        internal void ApplySize(ScalableVector2 size)
        {
            var widthChanged = Math.Abs(Width - size.X.Value) > 0.5f;
            Size = size;
            ContentContainer.Width = UsesScrollbar ? V2Scrollbar.GetContentWidth(this) : Width;

            var requiredPoolSize = CalculatePoolSize(size.Y.Value, Config.RowHeight, Config.Gap);
            if (requiredPoolSize != PoolSize || widthChanged)
            {
                PoolSize = requiredPoolSize;
                RebuildPool(AvailableItems.ToList(), false);
                return;
            }

            RecalculateContainerHeight();
            RowsView.Resize(ContentContainer.Size);
            RefreshEmptyState();
        }

        public override void RecalculateContainerHeight(bool usePoolCount = false)
        {
            var itemCount = usePoolCount ? Pool.Count : AvailableItems.Count;
            var height = itemCount == 0 ? Height : Config.RowHeight * itemCount + Config.Gap * Math.Max(0, itemCount - 1);

            ContentContainer.Height = Math.Max(Height, height);
        }

        protected override float GetItemOffset(int index) => index * ItemStride;

        protected override int GetMiddleObjectIndex() => (int) ((-ContentContainer.Y + Height / 2f - PaddingTop) / ItemStride);

        protected override PoolableSprite<Score> CreateObject(Score item, int index) => new LeaderboardRow(this, item, index, Config);

        public override void Destroy()
        {
            TheaterSelection.Changed -= OnTheaterSelectionChanged;
            base.Destroy();

            RowsView.Dispose();
            AvatarCache.Dispose();
        }

        private void RebuildPool(List<Score> scores, bool rebuildTextAtlas)
        {
            DestroyPool();

            if (rebuildTextAtlas)
                RowsView.SetScores(scores);

            AvailableItems = scores;
            PoolStartingIndex = 0;

            CreatePool();
            RowsView.Resize(ContentContainer.Size);
            RefreshEmptyState();
        }

        private void RefreshEmptyState()
        {
            EmptyMessage.Visible = SupportsEmptyMessage && DisplayEmptyMessage && AvailableItems.Count == 0;
            EmptyMessage.UpdateWhenInvisible = EmptyMessage.Visible;
            if (!EmptyMessage.Visible)
                return;

            EmptyMessage.Position = new ScalableVector2(
                (ContentContainer.Width - EmptyMessage.Width) / 2f,
                (Height - EmptyMessage.Height) / 2f);
        }

        private void OnTheaterSelectionChanged()
        {
            foreach (var row in Pool.OfType<LeaderboardRow>())
                row.RefreshSelection();
        }

        private static int CalculatePoolSize(float height, float rowHeight, float rowGap) => Math.Max(1, (int) Math.Ceiling(Math.Max(1, height) / Math.Max(1, rowHeight + rowGap)) + 2);
    }
}
