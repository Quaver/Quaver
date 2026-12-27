using System;
using System.IO;
using Microsoft.Xna.Framework;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Backgrounds;
using Wobble.Graphics.Buttons;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Screens.Menu.UI.Jukebox;
using Wobble.Graphics;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Edit.Dialogs
{
    public class EditorChangeBackgroundDialog : YesNoDialog
    {
        private RoundedButton BannerButton { get; }

        /// <param name="screen"></param>
        /// <param name="file"></param>
        /// <exception cref="InvalidOperationException"></exception>
        public EditorChangeBackgroundDialog(EditScreen screen, string file) : base(
            LocalizationManager.Get("Screen_Editor_ChangeBackgroundOrBanner"),
            LocalizationManager.Get("Screen_Editor_ChangeBackgroundOrBannerMessage"))
        {
            YesButton.SetLabel(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                LocalizationManager.Get("Screen_Editor_Background"), 20, Color.White);
            YesAction += () => ChangeBackground(screen, file);

            const float scale = 0.90f;
            YesButton.Size = new ScalableVector2(YesButton.Width * scale, YesButton.Height * scale);
            NoButton.Size = new ScalableVector2(NoButton.Width * scale, NoButton.Height * scale);

            BannerButton = new RoundedButton((sender, args) => ChangeBanner(screen, file))
            {
                Parent = Panel,
                Size = YesButton.Size,
                Alignment = Alignment.BotCenter,
                Y = YesButton.Y,
                Tint = ConfirmColor
            };

            BannerButton.SetLabel(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                LocalizationManager.Get("Screen_Editor_Banner"), 20, Color.White);

            YesButton.X -= 80;
            NoButton.X = -YesButton.X;
        }

        /// <summary>
        /// </summary>
        public override void Close()
        {
            BannerButton.IsClickable = false;
            BannerButton.PerformHoverFade = false;
            base.Close();
        }

        /// <summary>
        ///     Changes the background file of the map
        /// </summary>
        /// <param name="screen"></param>
        /// <param name="file"></param>
        /// <exception cref="InvalidOperationException"></exception>
        private void ChangeBackground(EditScreen screen, string file)
        {
            try
            {
                var name = Path.GetFileName(file);
                var backgroundFile = screen.WorkingMap.BackgroundFile;
                var songFolder = GetSongFolder(screen);
                var copied = CopyFileToFolder(screen, file, out var destination);

                // Removes existing map background file if it exists.
                if (!string.IsNullOrEmpty(backgroundFile) && !SamePath(Path.Combine(songFolder, backgroundFile), destination))
                {
                    foreach (var map in screen.Map.Mapset.Maps)
                    {
                        if (map.Id == screen.Map.Id)
                            continue;

                        var qua = map.LoadQua();

                        // If background is in use by another map in the mapset, don't remove it.
                        if (qua.GetBackgroundPath() != null && qua.BackgroundFile == backgroundFile)
                            break;

                        File.Delete(Path.Combine(songFolder, backgroundFile));
                    }
                }

                screen.WorkingMap.BackgroundFile = name;
                screen.Map.BackgroundPath = name;
                screen.Save(true, true);

                NotificationManager.Show(NotificationLevel.Success,
                    LocalizationManager.Get("Screen_Editor_BackgroundChangedSuccessfully"));
                BackgroundHelper.Load(screen.Map, copied);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                NotificationManager.Show(NotificationLevel.Error,
                    LocalizationManager.Get("Screen_Editor_ChangeBackgroundError"));
            }
        }

        /// <summary>
        ///     Changes the banner file of the mapset
        /// </summary>
        /// <param name="screen"></param>
        /// <param name="file"></param>
        private void ChangeBanner(EditScreen screen, string file)
        {
            Close();

            DialogManager.Show(new LoadingDialog(LocalizationManager.Get("Screen_Editor_ChangingBanner"),
                LocalizationManager.Get("Screen_Editor_ChangingBannerMessage"), () =>
            {
                try
                {
                    var name = Path.GetFileName(file);
                    CopyFileToFolder(screen, file, out _);

                    // Go through each map in the set and update the banner.
                    // There's only one displayed banner, so there's no reason to have multiple files for this.
                    foreach (var map in screen.Map.Mapset.Maps)
                    {
                        // Skip the working map. This is handled manually below.
                        if (map == screen.Map)
                            continue;

                        var qua = map.LoadQua();
                        qua.BannerFile = name;
                        map.BannerPath = name;
                        qua.Save($"{ConfigManager.SongDirectory}/{map.Directory}/{map.Path}");

                        map.DifficultyProcessorVersion = "Needs Update";
                        MapDatabaseCache.UpdateMap(map);

                        if (!MapDatabaseCache.MapsToUpdate.Contains(map))
                            MapDatabaseCache.MapsToUpdate.Add(map);
                    }

                    // Get rid of the old banner if one exists
                    if (BackgroundHelper.MapsetBanners.ContainsKey(screen.Map.Directory))
                    {
                        var banner = BackgroundHelper.MapsetBanners[screen.Map.Directory];
                        banner.Dispose();
                        BackgroundHelper.MapsetBanners.Remove(screen.Map.Directory);
                    }

                    // Manually change the working map separately.
                    screen.WorkingMap.BannerFile = name;
                    screen.Map.BannerPath = name;
                    screen.Save(true, true);

                    NotificationManager.Show(NotificationLevel.Success,
                        LocalizationManager.Get("Screen_Editor_BannerChangedSuccessfully"));
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                    NotificationManager.Show(NotificationLevel.Error,
                        LocalizationManager.Get("Screen_Editor_ChangeBannerError"));
                }
            }));
        }

        /// <summary>
        ///     Gets the absolute song folder path for the current map.
        /// </summary>
        /// <param name="screen"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        private static string GetSongFolder(EditScreen screen)
        {
            if (ConfigManager.SongDirectory == null || string.IsNullOrEmpty(ConfigManager.SongDirectory.Value))
                throw new InvalidOperationException("Song directory is not configured.");

            return Path.Combine(ConfigManager.SongDirectory.Value, screen.Map.Directory);
        }

        /// <summary>
        ///     Copies the incoming file to the mapset directory unless it already refers to the destination file.
        /// </summary>
        /// <param name="screen"></param>
        /// <param name="file"></param>
        /// <param name="destination"></param>
        /// <returns>True if the file was copied; false if source and destination are the same file.</returns>
        private static bool CopyFileToFolder(EditScreen screen, string file, out string destination)
        {
            var name = Path.GetFileName(file);
            destination = Path.Combine(GetSongFolder(screen), name);

            if (SamePath(file, destination))
                return false;

            File.Copy(file, destination, true);
            return true;
        }

        private static bool SamePath(string first, string second)
        {
            var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
        }
    }
}
