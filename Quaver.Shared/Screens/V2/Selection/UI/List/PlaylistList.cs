using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Sprites.Text;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    /// <summary>
    ///     Displays the playlist menu before a playlist's maps are opened
    /// </summary>
    internal sealed partial class PlaylistList : PoolableScrollContainer<Playlist>
    {
        internal const int RowHeight = 100;
        internal const int RowGap = 10;

        private Action<Playlist> OpenPlaylist { get; }
        private Action<Playlist> ShowMenu { get; }
        private Func<bool> CanHandleInput { get; }
        private Func<bool> CanHandlePointerInput { get; }
        private SkinV2SelectionListConfig Config { get; }
        internal SkinV2SelectionPlaylistConfig PlaylistConfig { get; }
        internal SkinStoreV2Lease Skin { get; }
        internal RoundedTextureCache CoverCache { get; }
        private bool IsActive { get; set; }
        private bool IsFiltered { get; set; }
        internal bool CanInteract => IsActive && AvailableItems.Count > 0 && CanHandleInput();
        internal bool CanInteractWithPointer => CanInteract && CanHandlePointerInput() && IsHovered();
        private SpriteTextPlus EmptyState { get; }

        internal event Action? Scrolled;

        internal PlaylistList(SkinStoreV2Lease skin, SkinV2SelectionListConfig config, SkinV2SelectionPlaylistConfig playlistConfig, RoundedTextureCache coverCache,
            Func<bool> canHandleInput, Func<bool> canHandlePointerInput, Action<Playlist> openPlaylist, Action<Playlist> showMenu)
            : base(new List<Playlist>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            Config = config;
            Skin = skin;
            PlaylistConfig = playlistConfig;
            CoverCache = coverCache;
            CanHandleInput = canHandleInput;
            CanHandlePointerInput = canHandlePointerInput;
            OpenPlaylist = openPlaylist;
            ShowMenu = showMenu;
            CapturesMouseWheelInput = true;
            EasingType = Easing.OutQuint;
            TimeToCompleteScroll = config.ScrollMilliseconds;
            ScrollSpeed = config.ScrollSpeed;
            Tint = Color.Transparent;
            V2Scrollbar.Apply(this, config.ScrollbarWidth, SkinV2Color.Parse(playlistConfig.ScrollbarColor), SkinV2Color.Parse(playlistConfig.ScrollbarTrackColor), config.ScrollbarWidth / 2f);

            EmptyState = new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), "No playlists created!", 24)
            {
                Parent = this,
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(playlistConfig.EmptyTextColor),
                Visible = false
            };
        }

        internal void SetActive(bool active)
        {
            IsActive = active;
            Visible = active;
            UpdateWhenInvisible = active;
            InputEnabled = active;

            if (Pool == null)
                return;

            foreach (var row in Pool.OfType<PlaylistRow>())
                row.SetInputEnabled(active);
        }

        internal void SetPlaylists(List<Playlist> playlists, bool isFiltered = false)
        {
            if (Pool != null)
                DestroyPool();

            AvailableItems = playlists;
            PoolStartingIndex = 0;
            PoolSize = Math.Max(1, (int)Math.Ceiling(Height / (RowHeight + RowGap)) + Math.Max(2, Config.OverscanRows) + 2);
            ContentContainer.Width = V2Scrollbar.GetContentWidth(this);
            ContentContainer.Animations.Clear();
            ContentContainer.Y = 0;
            TargetY = 0;
            PreviousTargetY = 0;
            PreviousContentContainerY = 0;
            CreatePool();
            UpdateEmptyState(isFiltered);
            SetActive(IsActive);
        }

        internal void UpdateEmptyState(bool isFiltered)
        {
            IsFiltered = isFiltered;
            EmptyState.Text = isFiltered ? "No playlists found!" : "No playlists created!";
            EmptyState.Visible = AvailableItems.Count == 0;
        }

        internal void RefreshContent()
        {
            if (Pool == null)
                return;

            foreach (var row in Pool.OfType<PlaylistRow>())
                row.UpdateContent(row.Item, row.Index);
        }

        internal void Resize(ScalableVector2 size)
        {
            var widthChanged = Math.Abs(Width - size.X.Value) > 0.5f;
            var previousY = ContentContainer.Y;
            Size = size;
            ContentContainer.Width = V2Scrollbar.GetContentWidth(this);
            var poolSize = Math.Max(1, (int)Math.Ceiling(Height / (RowHeight + RowGap)) + Math.Max(2, Config.OverscanRows) + 2);

            if (Pool == null || widthChanged || PoolSize != poolSize)
            {
                SetPlaylists(AvailableItems, IsFiltered);
                ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = MathHelper.Clamp(previousY, Math.Min(0, Height - ContentContainer.Height), 0);
                HandlePoolShifting();
                return;
            }

            RecalculateContainerHeight();
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = MathHelper.Clamp(previousY, Math.Min(0, Height - ContentContainer.Height), 0);
        }

        internal void MoveSelection(int direction)
        {
            if (AvailableItems.Count == 0)
                return;

            var index = AvailableItems.IndexOf(PlaylistManager.Selected.Value);
            index = Math.Clamp(index + direction, 0, AvailableItems.Count - 1);
            PlaylistManager.Selected.Value = AvailableItems[index];
            ScrollTo(Height / 2f - GetItemOffset(index) - RowHeight / 2f, Config.ScrollMilliseconds);
        }

        internal void Open(Playlist playlist)
        {
            if (IsActive)
                OpenPlaylist(playlist);
        }

        internal void ShowContextMenu(Playlist playlist)
        {
            if (IsActive)
                ShowMenu(playlist);
        }

        public override void Update(GameTime gameTime)
        {
            InputEnabled = CanInteract;
            var previousTargetY = TargetY;
            base.Update(gameTime);
            if (Scrollbar.Y > 0)
                Scrollbar.Y = 0;

            var userScrolled = MouseManager.IsScrolling || IsScrollbarDragging || IsMiddleMouseDragging || KeyboardManager.IsUniqueKeyPress(Keys.PageUp) || KeyboardManager.IsUniqueKeyPress(Keys.PageDown);
            if (userScrolled && Math.Abs(TargetY - previousTargetY) > 0.001f)
                Scrolled?.Invoke();
        }

        public override void DrawToSpriteBatch()
        {
        }

        public override void RecalculateContainerHeight(bool usePoolCount = false)
        {
            var count = usePoolCount ? Pool.Count : AvailableItems.Count;
            ContentContainer.Height = Math.Max(Height, count * (RowHeight + RowGap) - (count > 0 ? RowGap : 0));
        }

        protected override float GetItemOffset(int index) => index * (RowHeight + RowGap);

        protected override int GetMiddleObjectIndex() => (int)((-ContentContainer.Y + Height / 2f) / (RowHeight + RowGap));

        protected override PoolableSprite<Playlist> CreateObject(Playlist item, int index) => new PlaylistRow(this, item, index);
    }
}
