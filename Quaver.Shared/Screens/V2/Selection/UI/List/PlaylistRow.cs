using System;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Graphics.Containers;
using Wobble;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    internal sealed class PlaylistRow : PoolableSprite<Playlist>
    {
        private PlaylistCard Card { get; }

        internal PlaylistCard EditorCard => Card;

        public override int HEIGHT => PlaylistList.RowHeight + PlaylistList.RowGap;

        internal PlaylistRow(PlaylistList list, Playlist item, int index) : base(list, item, index)
        {
            Size = new ScalableVector2(Math.Max(1, list.ContentContainer.Width), PlaylistList.RowHeight);
            Tint = Color.Transparent;
            Card = new PlaylistCard(list.Skin, list.PlaylistConfig, list.CoverCache, list.Open, list.ShowContextMenu)
            {
                Parent = this,
                Size = Size
            };
            UpdateContent(item, index);
        }

        public override void UpdateContent(Playlist item, int index)
        {
            Item = item;
            Index = index;
            Width = Math.Max(1, Container.ContentContainer.Width);
            Card.Width = Width;
            Card.SetPlaylist(item);
        }

        internal void SetInputEnabled(bool enabled) => Card.SetInputEnabled(enabled);

        public override void Update(GameTime gameTime)
        {
            Card.SetInputEnabled(((PlaylistList)Container).CanInteractWithPointer && !RectangleF.Intersection(ScreenRectangle, Container.ScreenRectangle).IsEmpty);
            Card.SetSelected(PlaylistManager.Selected.Value == Item);
            base.Update(gameTime);
        }
    }
}
