using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Sprites.Text;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     Bounded pool of multiplayer lobby rows styled after the V2 Download mapset list.
    /// </summary>
    internal sealed class MultiplayerGameList : PoolableScrollContainer<MultiplayerGame>
    {
        private SkinStoreV2Lease Skin { get; }
        private SkinV2MultiplayerLobbyGameListConfig Config { get; }
        internal SkinV2MultiplayerLobbyGameRowConfig RowConfig { get; }
        internal MapsetRowSurfaceCache SurfaceCache { get; private set; }
        private int SurfaceCacheWidth { get; set; }
        internal RoundedTextureCache PartialBannerCache { get; }

        private Func<MultiplayerGame> GetSelectedGame { get; }
        private Action<MultiplayerGame> OnSelectGame { get; }
        private Action<MultiplayerGame> OnJoinGame { get; }
        private Action<MultiplayerGame> OnRightClickGame { get; }
        private Func<bool> CanHandleInput { get; }

        internal SpriteTextPlus EmptyText { get; }
        private bool ShowingPreviewEmpty { get; set; }
        private string LastClickedId { get; set; } = null!;
        private long LastClickTime { get; set; }
        private Vector2 LastClickPosition { get; set; }
        private float LastClickScrollY { get; set; }

        internal bool CanInteractWithPointer => !ShowingPreviewEmpty && CanHandleInput() && !V2DropdownRegistry.HasActiveDropdown && IsHovered();
        internal float ContentWidth => V2Scrollbar.GetContentWidth(this);
        internal int RowGap => Config.Gap;
        internal MapsetPillFills Pills { get; }
        internal SkinV2Fill InProgressPill { get; }
        internal SkinV2Fill RulesetPill { get; }
        internal SkinV2Fill LockPill { get; }
        internal SkinV2Fill DifficultyPill { get; }
        internal SkinV2Fill PlayersPill { get; }
        internal float StatusPillWidth { get; private set; }

        internal MultiplayerGame SelectedGame => GetSelectedGame();

        internal MultiplayerGameList(
            SkinStoreV2Lease skin,
            SkinV2MultiplayerLobbyGameListConfig config,
            SkinV2MultiplayerLobbyGameRowConfig rowConfig,
            Func<MultiplayerGame> getSelectedGame,
            Action<MultiplayerGame> onSelectGame,
            Action<MultiplayerGame> onJoinGame,
            Action<MultiplayerGame> onRightClickGame,
            Func<bool> canHandleInput)
            : base(new List<MultiplayerGame>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            Skin = skin;
            Config = config;
            RowConfig = rowConfig;
            GetSelectedGame = getSelectedGame;
            OnSelectGame = onSelectGame;
            OnJoinGame = onJoinGame;
            OnRightClickGame = onRightClickGame;
            CanHandleInput = canHandleInput;

            Pills = new MapsetPillFills(skin, rowConfig);
            InProgressPill = SkinV2FillRenderer.Resolve(skin, rowConfig.InProgressPill);
            RulesetPill = SkinV2FillRenderer.Resolve(skin, rowConfig.RulesetPill);
            LockPill = SkinV2FillRenderer.Resolve(skin, rowConfig.LockPill);
            DifficultyPill = SkinV2FillRenderer.Resolve(skin, rowConfig.DifficultyPill);
            PlayersPill = SkinV2FillRenderer.Resolve(skin, rowConfig.PlayersPill);
            UpdatePillWidths();

            SurfaceCacheWidth = rowConfig.Width;
            SurfaceCache = CreateSurfaceCache(SurfaceCacheWidth);
            PartialBannerCache = new RoundedTextureCache(
                rowConfig.PartialBannerWidth,
                rowConfig.PartialBannerHeight,
                rowConfig.PartialBannerCornerRadius,
                true);

            CapturesMouseWheelInput = true;
            ScrollSpeed = config.ScrollSpeed;
            TimeToCompleteScroll = config.ScrollMilliseconds;
            EasingType = Easing.OutQuint;
            Tint = Color.Transparent;
            V2Scrollbar.Apply(this, config.ScrollbarWidth,
                SkinV2Color.Parse(config.ScrollbarColor),
                SkinV2Color.Parse(config.ScrollbarTrackColor),
                config.ScrollbarWidth / 2f);

            EmptyText = new SpriteTextPlus(
                FontManager.GetWobbleFont(rowConfig.Font),
                MultiplayerLobbyLocalization.Get("NoGamesFound"),
                config.StatusFontSize)
            {
                Parent = this,
                Alignment = Alignment.MidCenter,
                TextAlignment = TextAlignment.Center,
                Tint = SkinV2Color.Parse(config.StatusTextColor)
            };

            UpdateEmptyState();
        }

        internal void SetGames(IReadOnlyList<MultiplayerGame> games, bool preserveScroll, bool rebuildPool = false)
        {
            if (!preserveScroll)
                LastClickedId = null!;

            if (preserveScroll && !rebuildPool && Pool != null && PoolSize > 0 &&
                games.Count == AvailableItems.Count && IsSameIds(games))
            {
                for (var i = 0; i < games.Count; i++)
                    AvailableItems[i] = games[i];

                foreach (var row in Pool)
                {
                    if (row.Index >= 0 && row.Index < AvailableItems.Count &&
                        !ReferenceEquals(row.Item, AvailableItems[row.Index]))
                        row.UpdateContent(AvailableItems[row.Index], row.Index);
                }

                UpdateEmptyState();
                return;
            }

            var previousY = preserveScroll ? ContentContainer.Y : 0;
            if (Pool != null)
                DestroyPool();

            AvailableItems = games.ToList();
            PoolStartingIndex = 0;
            PoolSize = Math.Max(1, (int) Math.Ceiling(Math.Max(1, Height) / (RowConfig.Height + Config.Gap)) +
                                    Config.OverscanRows + 2);
            ContentContainer.Width = ContentWidth;
            ContentContainer.Animations.Clear();
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = 0;
            CreatePool();

            var restoredY = MathHelper.Clamp(previousY,
                Math.Min(0, Height - ContentContainer.Height), 0);
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = restoredY;
            HandlePoolShifting();
            UpdateEmptyState();
        }

        internal void Resize(ScalableVector2 size)
        {
            var widthChanged = Math.Abs(Width - size.X.Value) >= 0.5f;
            if (!widthChanged && Math.Abs(Height - size.Y.Value) < 0.5f)
                return;

            var previousY = ContentContainer.Y;
            Size = size;
            EmptyText.MaxWidth = Math.Max(120, Width - 48);

            MapsetRowSurfaceCache? previousSurfaceCache = null;
            var contentWidth = Math.Max(1, (int) Math.Round(ContentWidth));
            if (contentWidth != SurfaceCacheWidth)
            {
                previousSurfaceCache = SurfaceCache;
                SurfaceCacheWidth = contentWidth;
                SurfaceCache = CreateSurfaceCache(contentWidth);
            }

            var poolSize = Math.Max(1, (int) Math.Ceiling(Math.Max(1, Height) / (RowConfig.Height + Config.Gap)) +
                                       Config.OverscanRows + 2);
            if (Pool == null || widthChanged || PoolSize != poolSize || previousSurfaceCache != null)
            {
                UpdatePillWidths();
                SetGames(AvailableItems, true, rebuildPool: true);
                previousSurfaceCache?.Dispose();
                return;
            }

            previousSurfaceCache?.Dispose();
            RecalculateContainerHeight();
            var restoredY = MathHelper.Clamp(previousY,
                Math.Min(0, Height - ContentContainer.Height), 0);
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = restoredY;
        }

        internal bool IsSelected(MultiplayerGame? game) =>
            game != null && SelectedGame?.Id == game.Id;

        internal void MoveSelection(int direction)
        {
            if (AvailableItems.Count == 0)
                return;

            var selectedId = SelectedGame?.Id;
            var selectedIndex = string.IsNullOrEmpty(selectedId)
                ? -1
                : AvailableItems.FindIndex(game => game.Id == selectedId);

            int nextIndex;
            if (selectedIndex < 0)
                nextIndex = direction >= 0 ? 0 : AvailableItems.Count - 1;
            else
                nextIndex = Math.Clamp(selectedIndex + direction, 0, AvailableItems.Count - 1);

            OnSelectGame(AvailableItems[nextIndex]);

            var stride = RowConfig.Height + Config.Gap;
            var rowTop = nextIndex * stride;
            var rowBottom = rowTop + RowConfig.Height;
            var viewportTop = -TargetY;
            if (rowTop < viewportTop)
                ScrollTo(-rowTop, 200);
            else if (rowBottom > viewportTop + Height)
                ScrollTo(Height - rowBottom, 200);
        }

        internal void HandleRowClick(MultiplayerGame game)
        {
            if (game == null)
                return;

            const long doubleClickMilliseconds = 400;
            const float maximumClickDistanceSquared = 16 * 16;
            var now = Environment.TickCount64;
            var position = MouseManager.CurrentState.Position;
            var doubleClick = LastClickedId == game.Id &&
                              now - LastClickTime <= doubleClickMilliseconds &&
                              Vector2.DistanceSquared(position, LastClickPosition) <= maximumClickDistanceSquared &&
                              Math.Abs(ContentContainer.Y - LastClickScrollY) <= 2;

            LastClickedId = (doubleClick ? null : game.Id)!;
            LastClickTime = now;
            LastClickPosition = position;
            LastClickScrollY = ContentContainer.Y;

            OnSelectGame(game);
            if (doubleClick && !SkinEditorController.PreviewActive)
                OnJoinGame(game);
        }

        internal void HandleRowRightClick(MultiplayerGame game)
        {
            if (game == null || SkinEditorController.PreviewActive)
                return;

            OnSelectGame(game);
            OnRightClickGame(game);
        }

        public override void Update(GameTime gameTime)
        {
            InputEnabled = !ShowingPreviewEmpty && CanHandleInput() && !V2DropdownRegistry.HasActiveDropdown;
            base.Update(gameTime);
        }

        public override void RecalculateContainerHeight(bool usePoolCount = false)
        {
            var count = usePoolCount ? Pool.Count : AvailableItems.Count;
            ContentContainer.Height = Math.Max(Height,
                RowConfig.Height * count + Config.Gap * Math.Max(0, count - 1));
        }

        protected override PoolableSprite<MultiplayerGame> CreateObject(MultiplayerGame item, int index) =>
            new MultiplayerGameRow(this, item, index);

        public override void Destroy()
        {
            base.Destroy();
            SurfaceCache.Dispose();
            PartialBannerCache.Dispose();
        }

        internal void PreviewEmptyState(bool visible)
        {
            if (ShowingPreviewEmpty == visible)
                return;

            ShowingPreviewEmpty = visible;
            ContentContainer.Visible = !visible;
            UpdateEmptyState();
        }

        private void UpdateEmptyState() => EmptyText.Visible = ShowingPreviewEmpty || AvailableItems.Count == 0;

        private bool IsSameIds(IReadOnlyList<MultiplayerGame> games)
        {
            for (var i = 0; i < AvailableItems.Count; i++)
            {
                if (AvailableItems[i].Id != games[i].Id)
                    return false;
            }

            return true;
        }

        private MapsetRowSurfaceCache CreateSurfaceCache(int width) =>
            new MapsetRowSurfaceCache(Skin, RowConfig, RowConfig.Height,
                Math.Max(0, Math.Min(width - 1, RowConfig.LeftBorderWidth)), width);

        private void UpdatePillWidths()
        {
            var font = FontManager.GetWobbleFont(RowConfig.Font);
            var previousSize = font.FontSize;
            var renderScale = Math.Max(1f, Math.Max(WindowManager.ScreenScale.X, WindowManager.ScreenScale.Y));

            float MeasureText(string text, int fontSize)
            {
                font.FontSize = fontSize * renderScale;
                return (float) Math.Ceiling(font.Store.MeasureString(text).X) / renderScale;
            }

            try
            {
                var inProgressWidth = MeasureText(
                    MultiplayerLobbyLocalization.Get("InProgress").ToUpperInvariant(),
                    RowConfig.PillFontSize) + RowConfig.PillHorizontalPadding;
                var lockedWidth = MeasureText(
                    MultiplayerLobbyLocalization.Get("Locked").ToUpperInvariant(),
                    RowConfig.PillFontSize) + RowConfig.PillHorizontalPadding;
                StatusPillWidth = Math.Max(RowConfig.PillMinimumWidth, Math.Max(inProgressWidth, lockedWidth));
            }
            finally
            {
                font.FontSize = previousSize;
            }
        }
    }
}
