using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI
{
    internal sealed class PlaylistV2Dialog : ModalDialog
    {
        private Playlist Playlist { get; } = null!;
        private RoundedTextureCache CoverCache { get; }
        private Sprite Cover { get; }
        private SpriteTextPlus ImageHint { get; }
        private Texture2D PreviewImage { get; set; } = null!;
        private string BannerPath { get; set; } = null!;

        internal PlaylistV2Dialog(Playlist? playlist = null)
            : base(playlist == null ? "Create Playlist" : "Edit Playlist", "Drag a PNG or JPG image onto this window to set the playlist cover.")
        {
            Playlist = playlist!;
            CoverCache = new RoundedTextureCache(80, 80, 6, true);
            SetFormRightInset(10);

            var imagePanel = new Sprite
            {
                Size = new ScalableVector2(FormWidth, 100),
                Image = RoundedRectTextureCache.Get(FormWidth, 100, 8),
                Tint = SkinV2Color.Parse("#181E25FF")
            };
            AddContent(imagePanel, 100);

            Cover = new Sprite
            {
                Parent = imagePanel,
                Position = new ScalableVector2(10, 10),
                Size = new ScalableVector2(80, 80),
                UsePreviousSpriteBatchOptions = true
            };
            CoverCache.Bind(Cover, UserInterface.SelectionPlaylistPreview);

            ImageHint = new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), "Drag an image here (PNG/JPG)", 18)
            {
                Parent = imagePanel,
                Position = new ScalableVector2(105, 39),
                Tint = SkinV2Color.Parse("#C3C3C3FF"),
                UsePreviousSpriteBatchOptions = true
            };

            if (playlist != null && BackgroundHelper.GetPlaylistBannerPath(playlist) is { } existingPath)
                LoadPreview(existingPath);

            var name = AddTextInput("Name", (playlist?.Name)!, "Playlist name", 128, initiallyFocused: true);
            var description = AddTextInput("Description", (playlist?.Description)!, "Describe your playlist", 4096);

            AddButton(playlist == null ? "Create" : "Save", V2ModalButtonStyle.Confirm, modal =>
            {
                var playlistName = name.RawText?.Trim();
                if (string.IsNullOrWhiteSpace(playlistName))
                {
                    NotificationManager.Show(NotificationLevel.Error, "Enter a playlist name.");
                    return;
                }

                if (Playlist == null)
                {
                    PlaylistManager.AddPlaylist(new Playlist
                    {
                        Name = playlistName,
                        Description = description.RawText ?? string.Empty,
                        Creator = ConfigManager.Username.Value ?? "Player"
                    }, BannerPath);
                }
                else
                {
                    Playlist.Name = playlistName;
                    Playlist.Description = description.RawText ?? string.Empty;
                    PlaylistManager.EditPlaylist(Playlist, BannerPath);
                }

                modal.Close();
            });
            AddButton("Cancel", V2ModalButtonStyle.Cancel, modal => modal.Close());

            GameBase.Game.Window.FileDropped += OnFileDropped;
        }

        private void OnFileDropped(object? sender, string path)
        {
            if (DialogManager.Dialogs.FirstOrDefault() != this)
                return;

            var extension = Path.GetExtension(path);
            if (!File.Exists(path) || !string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                NotificationManager.Show(NotificationLevel.Error, "Drop a PNG or JPG image.");
                return;
            }

            if (LoadPreview(path))
                BannerPath = path;
        }

        private bool LoadPreview(string path)
        {
            try
            {
                var image = AssetLoader.LoadTexture2DFromFile(path);
                if (image == null)
                    return false;

                CoverCache.Bind(Cover, image);
                PreviewImage?.Dispose();
                PreviewImage = image;
                ImageHint.Text = Path.GetFileName(path);
                ImageHint.TruncateWithEllipsis((int)Math.Max(40, FormWidth - ImageHint.X - 10));
                return true;
            }
            catch (Exception exception)
            {
                Logger.Error(exception, LogType.Runtime);
                NotificationManager.Show(NotificationLevel.Error, "Could not load playlist image.");
                return false;
            }
        }

        public override void Destroy()
        {
            GameBase.Game.Window.FileDropped -= OnFileDropped;
            CoverCache.Unbind(Cover);
            CoverCache.Dispose();
            PreviewImage?.Dispose();
            base.Destroy();
        }
    }
}
