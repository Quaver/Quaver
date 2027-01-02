using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Replays;
using Quaver.Server.Client.Objects;
using Quaver.Server.Client.Structures;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Selection.UI.Leaderboard.Dialogs;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Maps;
using Quaver.Shared.Screens.Selection.UI.Mapsets;
using Quaver.Shared.Screens.Selection.UI.Playlists.Dialogs;
using Quaver.Shared.Screens.Selection.UI.Playlists.Management.Maps;
using Quaver.Shared.Screens.Selection.UI.Playlists.Management.Mapsets;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Screens.V2.Selection.UI;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Platform;

namespace Quaver.Shared.Screens.V2.Selection
{
    /// <summary>
    ///     Hosts the action menus for mapset, difficulty and leaderboard rows.
    /// </summary>
    internal sealed class SelectionRightClickOptions
    {
        private SelectionScreen Screen { get; }
        private Container OverlayHost { get; }
        private SkinV2DropdownConfig Style { get; }
        private V2DropdownBase CurrentMenu { get; set; } = null!;

        internal SelectionRightClickOptions(SelectionScreen screen, Container overlayHost)
        {
            Screen = screen;
            OverlayHost = overlayHost;
            Style = new SkinV2DropdownConfig
            {
                Height = 40,
                ItemHeight = 40,
                HorizontalPadding = 10,
                CornerRadius = 6,
                IconSize = 30,
                Font = SkinV2FontWeightsConfig.Bold,
                FontSize = 18,
                TriggerColor = "#161D26FF",
                ItemColor = SkinV2DropdownConfig.DefaultItemColor,
                HoverColor = "#174E76FF",
                SelectedItemColor = "#256EAAFF",
                TextColor = "#FFFFFFFF",
                IconColor = "#FFFFFFFF"
            };

            MapManager.Selected.ValueChanged += OnSelectedMapChanged;
            ConfigManager.LeaderboardSection.ValueChanged += OnLeaderboardSectionChanged;
            Screen.ActiveLeftPanel.ValueChanged += OnActivePanelChanged;
        }

        internal void Dispose()
        {
            Dismiss();
            MapManager.Selected.ValueChanged -= OnSelectedMapChanged;
            ConfigManager.LeaderboardSection.ValueChanged -= OnLeaderboardSectionChanged;
            Screen.ActiveLeftPanel.ValueChanged -= OnActivePanelChanged;
        }

        private void OnSelectedMapChanged(object? sender, BindableValueChangedEventArgs<Map> args) => Dismiss();

        private void OnLeaderboardSectionChanged(object? sender, BindableValueChangedEventArgs<LeaderboardType> args) => Dismiss();

        private void OnActivePanelChanged(object? sender, BindableValueChangedEventArgs<SelectContainerPanel> args) => Dismiss();

        internal void ShowMap(SelectionListEntry entry)
        {
            if (!Screen.CanHandleInput || Screen.HasOpenSkinEditor)
                return;

            var map = entry.IsDifficulty || Screen.UsesSingleDifficultyRows
                ? entry.Difficulty ?? entry.Mapset.Maps.FirstOrDefault()
                : null;

            if (map == null && entry.Mapset.Maps.Count == 0)
                return;

            var options = map == null ? GetMapsetOptions() : GetMapOptions();
            Show(options, action => PerformMapAction(entry.Mapset, map!, action));
        }

        internal void ShowScore(Score score)
        {
            if (!Screen.CanHandleInput || Screen.HasOpenSkinEditor || score == null)
                return;

            Show(GetScoreOptions(score), action => PerformScoreAction(score, action));
        }

        internal void ShowPlaylist(Playlist playlist)
        {
            if (!Screen.CanHandleInput || Screen.HasOpenSkinEditor || playlist == null)
                return;

            var options = new List<DropdownEntry<PlaylistAction>>
            {
                Option(PlaylistAction.Play, "Play", Color.White),
                Option(PlaylistAction.Edit, "Edit", "#F2994A"),
                Option(PlaylistAction.Delete, "Delete", "#FF6868"),
                Option(PlaylistAction.ExportZip, "Export To Zip", "#99D1F8"),
                Option(PlaylistAction.ExportPlaylist, "Export Playlist", "#27B06E"),
                Option(PlaylistAction.Copy, "Copy Playlist", "#0FBAE5")
            };

            if (playlist.IsOnlineMapPool())
                options.Add(Option(PlaylistAction.Sync, "Sync Map Pool", "#27B06E"));

            if (playlist.PlaylistGame == MapGame.Quaver && (playlist.OnlineMapPoolCreatorId == -1 || playlist.OnlineMapPoolCreatorId == OnlineManager.Self?.OnlineUser.Id))
                options.Add(Option(PlaylistAction.Upload, "Upload Playlist", "#FFE76B"));

            Show(options, action => PerformPlaylistAction(playlist, action));
        }

        private void PerformPlaylistAction(Playlist playlist, PlaylistAction action)
        {
            switch (action)
            {
                case PlaylistAction.Play:
                    if (Screen.OpenedPlaylist != playlist)
                        Screen.OpenPlaylist(playlist);
                    break;
                case PlaylistAction.Edit:
                    if (playlist.PlaylistGame != MapGame.Quaver ||
                        playlist.IsOnlineMapPool() && playlist.OnlineMapPoolCreatorId != OnlineManager.Self?.OnlineUser.Id)
                    {
                        NotificationManager.Show(NotificationLevel.Error, "You cannot edit this playlist.");
                        return;
                    }

                    DialogManager.Show(new PlaylistV2Dialog(playlist));
                    break;
                case PlaylistAction.Delete:
                    if (playlist.PlaylistGame != MapGame.Quaver)
                    {
                        NotificationManager.Show(NotificationLevel.Error, "You cannot delete a playlist loaded from another game.");
                        return;
                    }

                    DialogManager.Show(new DeletePlaylistDialog(playlist));
                    break;
                case PlaylistAction.Sync:
                    if (playlist.IsOnlineMapPool())
                        DialogManager.Show(new SyncPlaylistDialog(playlist));
                    break;
                case PlaylistAction.ExportZip:
                    DialogManager.Show(new ExportPlaylistDialog(playlist, Playlist.ExportMode.Zip));
                    break;
                case PlaylistAction.ExportPlaylist:
                    DialogManager.Show(new ExportPlaylistDialog(playlist, Playlist.ExportMode.Playlist));
                    break;
                case PlaylistAction.Upload:
                    DialogManager.Show(new UploadPlaylistConfirmationDialog(playlist));
                    break;
                case PlaylistAction.Copy:
                    PlaylistManager.CopyPlaylist(playlist);
                    break;
            }
        }

        internal void Dismiss()
        {
            CurrentMenu?.Destroy();
            CurrentMenu = null!;
        }

        private void Show<T>(IReadOnlyList<DropdownEntry<T>> options, Action<T> selected)
        {
            Dismiss();
            var menu = new ActionMenu<T>(options, Style, OverlayHost, selected)
            {
                Parent = OverlayHost,
                Position = new ScalableVector2(MouseManager.CurrentState.X - OverlayHost.AbsolutePosition.X,
                    MouseManager.CurrentState.Y - OverlayHost.AbsolutePosition.Y),
                MaxVisibleItems = 9
            };
            CurrentMenu = menu;
            menu.Open();
        }

        private static IReadOnlyList<DropdownEntry<MapAction>> GetMapsetOptions() => new List<DropdownEntry<MapAction>>
        {
            Option(MapAction.Play, "Play", Color.White),
            Option(MapAction.Edit, "Edit", "#F2994A"),
            Option(MapAction.AddToPlaylist, "Add To Playlist", "#27B06E"),
            Option(MapAction.DeleteMapset, "Delete Mapset", "#FF6868"),
            Option(MapAction.ExportMapset, "Export", "#99D1F8"),
            Option(MapAction.OpenFolder, "Open Folder", "#DFC0FA"),
            Option(MapAction.OnlineListing, "Online Listing", "#FFE76B")
        };

        private static IReadOnlyList<DropdownEntry<MapAction>> GetMapOptions() => new List<DropdownEntry<MapAction>>
        {
            Option(MapAction.Play, "Play", Color.White),
            Option(MapAction.Edit, "Edit", "#F2994A"),
            Option(MapAction.AddToPlaylist, "Add To Playlist", "#27B06E"),
            Option(MapAction.DeleteMap, "Delete Map", "#FF6868"),
            Option(MapAction.DeleteMapset, "Delete Mapset", "#FF6868"),
            Option(MapAction.DeleteLocalScores, "Delete Local Scores", "#FF6868"),
            Option(MapAction.ExportMapset, "Export Mapset", "#0787E3"),
            Option(MapAction.OpenFolder, "Open Folder", "#9B51E0"),
            Option(MapAction.OnlineListing, "Online Listing", "#FFE76B")
        };

        private void PerformMapAction(Mapset mapset, Map map, MapAction action)
        {
            var firstMap = mapset.Maps.FirstOrDefault();
            var target = map ?? (mapset.Maps.Contains(MapManager.Selected.Value) ? MapManager.Selected.Value : firstMap);
            if (target == null)
                return;

            switch (action)
            {
                case MapAction.Play:
                    Screen.SelectMap(target);
                    if (map == null)
                        ((SelectionScreenView) Screen.View).OpenMapset(target);
                    else
                        Screen.ExitToGameplay();
                    break;
                case MapAction.Edit:
                    Screen.SelectMap((map ?? firstMap)!);
                    Screen.ExitToEditor();
                    break;
                case MapAction.OnlineListing:
                    MapManager.ViewOnlineListing(target);
                    break;
                case MapAction.AddToPlaylist:
                    ShowPlaylists(mapset, map!);
                    break;
                case MapAction.DeleteMap:
                    DialogManager.Show(new DeleteMapDialog(map!, map!.Mapset.Maps.IndexOf(map!)));
                    break;
                case MapAction.DeleteMapset:
                    DialogManager.Show(new DeleteMapsetDialog(firstMap!.Mapset, Screen.AvailableMapsets.IndexOf(mapset)));
                    break;
                case MapAction.DeleteLocalScores:
                    DialogManager.Show(new DeleteLocalScoresDialog(map!));
                    break;
                case MapAction.ExportMapset:
                    ThreadScheduler.Run(() =>
                    {
                        NotificationManager.Show(NotificationLevel.Info, "Exporting mapset to zip archive. Please wait!");
                        target.Mapset.ExportToZip();
                        NotificationManager.Show(NotificationLevel.Success,
                            $"Successfully exported {target.Artist} - {target.Title}!");
                    });
                    break;
                case MapAction.OpenFolder:
                    target.OpenFolder();
                    break;
            }
        }

        private void ShowPlaylists(Mapset mapset, Map map)
        {
            var playlists = PlaylistManager.Playlists.Where(playlist => playlist.PlaylistGame == MapGame.Quaver).ToList();
            if (playlists.Count == 0)
            {
                DialogManager.Show(new PlaylistV2Dialog());
                return;
            }

            var options = playlists.Select(playlist =>
            {
                var selected = map == null
                    ? playlist.Maps.Any(item => item.Mapset == mapset.Maps[0].Mapset)
                    : playlist.Maps.Any(item => item == map || item.Md5Checksum == map.Md5Checksum);
                return (DropdownEntry<Playlist>) new DropdownOption<Playlist>(playlist,
                    $"{(selected ? "✓ " : "")}{playlist.Name}", Color.White);
            }).ToList();

            Show(options, playlist =>
            {
                if (map != null)
                {
                    var item = new CheckboxItemPlaylistMap(playlist, map);
                    item.IsSelected = !item.GetSelectedState();
                    item.OnToggle();
                }
                else
                {
                    var item = new CheckboxItemPlaylistMapset(playlist, mapset.Maps[0].Mapset);
                    item.IsSelected = !item.GetSelectedState();
                    item.OnToggle();
                }
            });
        }

        private static IReadOnlyList<DropdownEntry<ScoreAction>> GetScoreOptions(Score score)
        {
            var options = new List<DropdownEntry<ScoreAction>>();
            if (OnlineManager.CurrentGame == null)
            {
                options.Add(Option(ScoreAction.ViewResults, "View Results", Color.White));
                options.Add(Option(ScoreAction.WatchReplay, "Watch Replay", "#DFC0FA"));
            }

            if (score.IsOnline)
            {
                options.Add(Option(ScoreAction.DownloadReplay, "Download Replay", "#0FBAE5"));
                options.Add(Option(ScoreAction.PlayerProfile, "Player Profile", "#27B06E"));
                options.Add(Option(ScoreAction.SteamProfile, "Steam Profile", "#99D1F8"));
                var friend = OnlineManager.FriendsList?.Contains(score.PlayerId) == true;
                options.Add(Option(friend ? ScoreAction.RemoveFriend : ScoreAction.AddFriend,
                    friend ? "Remove Friend" : "Add Friend", friend ? "#FF6868" : "#27B06E"));
            }
            else
            {
                options.Add(Option(ScoreAction.ExportReplay, "Export Replay", "#99D1F8"));
                options.Add(Option(ScoreAction.Delete, "Delete", "#FF6868"));
            }

            return options;
        }

        private void PerformScoreAction(Score score, ScoreAction action)
        {
            var replayPath = $"{ConfigManager.DataDirectory.Value}/r/{score.Id}.qr";
            switch (action)
            {
                case ScoreAction.ViewResults:
                    Screen.Exit(() => QuaverScreenFactory.CreateResults(MapManager.Selected.Value, score));
                    break;
                case ScoreAction.WatchReplay:
                    if (score.IsOnline)
                    {
                        DialogManager.Show(new LoadingDialog("Downloading Replay", "Fetching online replay! Please wait...", () =>
                        {
                            var replay = score.DownloadOnlineReplay();
                            if (replay == null)
                            {
                                NotificationManager.Show(NotificationLevel.Error, "The replay you have tried to download failed. It may be unavailable.");
                                return;
                            }

                            Screen.Exit(() => QuaverScreenFactory.CreateMapLoading(new List<Score>(), replay));
                        }));
                    }
                    else if (File.Exists(replayPath))
                        Screen.Exit(() => QuaverScreenFactory.CreateMapLoading(new List<Score>(), new Replay(replayPath)));
                    else
                        NotificationManager.Show(NotificationLevel.Error, "The replay file could not be found!");
                    break;
                case ScoreAction.DownloadReplay:
                    DialogManager.Show(new LoadingDialog("Downloading Replay", "Fetching online replay! Please wait...", () =>
                    {
                        if (score.DownloadOnlineReplay(false) == null)
                        {
                            NotificationManager.Show(NotificationLevel.Error, "The replay you have tried to download failed. It may be unavailable.");
                            return;
                        }

                        Utils.NativeUtils.HighlightInFileManager($"{ConfigManager.DataDirectory}/Downloads/{score.Id}.qr");
                    }));
                    break;
                case ScoreAction.ExportReplay:
                    if (File.Exists(replayPath))
                        Utils.NativeUtils.HighlightInFileManager(replayPath);
                    else
                        NotificationManager.Show(NotificationLevel.Error, "The replay file could not be found!");
                    break;
                case ScoreAction.Delete:
                    DialogManager.Show(new DeleteScoreDialog(score));
                    break;
                case ScoreAction.PlayerProfile:
                    BrowserHelper.OpenURL($"https://quavergame.com/users/{score.PlayerId}");
                    break;
                case ScoreAction.SteamProfile:
                    BrowserHelper.OpenURL($"https://steamcommunity.com/profiles/{score.SteamId}");
                    break;
                case ScoreAction.AddFriend:
                    OnlineManager.AddFriend(GetUserFromScore(score));
                    break;
                case ScoreAction.RemoveFriend:
                    OnlineManager.RemoveFriend(GetUserFromScore(score));
                    break;
            }
        }

        private static User GetUserFromScore(Score score) => new(new OnlineUser
        {
            Id = score.PlayerId,
            SteamId = score.SteamId,
            Username = score.Name
        });

        private static DropdownOption<T> Option<T>(T value, string label, string color) =>
            new(value, label, ColorHelper.HexToColor(color));

        private static DropdownOption<T> Option<T>(T value, string label, Color color) => new(value, label, color);

        private sealed class ActionMenu<T> : V2Dropdown<T>
        {
            private Action<T> Selected { get; }

            internal ActionMenu(IReadOnlyList<DropdownEntry<T>> options, SkinV2DropdownConfig style, Container overlayHost, Action<T> selected)
                : base(200, options, FontManager.GetWobbleFont(style.Font), style, overlayHost)
            {
                Selected = selected;
                OptionSelected += OnOptionSelected;
            }

            private void OnOptionSelected(object? sender, DropdownOptionEventArgs<T> args) => Selected(args.Option.Value);

            public override void Destroy()
            {
                OptionSelected -= OnOptionSelected;
                base.Destroy();
            }
        }

        private enum MapAction
        {
            Play,
            Edit,
            AddToPlaylist,
            DeleteMap,
            DeleteMapset,
            DeleteLocalScores,
            ExportMapset,
            OpenFolder,
            OnlineListing
        }

        private enum ScoreAction
        {
            ViewResults,
            WatchReplay,
            DownloadReplay,
            ExportReplay,
            PlayerProfile,
            SteamProfile,
            AddFriend,
            RemoveFriend,
            Delete
        }

        private enum PlaylistAction
        {
            Play,
            Edit,
            Delete,
            Sync,
            ExportZip,
            ExportPlaylist,
            Upload,
            Copy
        }
    }
}
