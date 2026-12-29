using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Playlists;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Skinning.V2;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection
{
    internal sealed partial class SelectionScreenView
    {
        private (OrderMapsetsBy Sort, GroupMapsetsBy Group, Playlist Playlist, SelectContainerPanel Panel,
            Map Map, bool Theater, Score[] Scores) BeforeEditor;
        private string SelectedEditorTargetId { get; set; }

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            var filterExpanded = FilterPanel.EditorExpanded;
            var openFilterDropdown = FilterPanel.EditorOpenDropdown;
            var leaderboardDropdownOpen = LeftPanel.IsLeaderboardDropdownOpen;
            var judgementDropdownOpen = LeftPanel.IsJudgementDropdownOpen;
            RootConfig = config;
            Navigation = null;
            BuildContent(preserveListState: true);
            if (EditorLayoutActive)
            {
                ApplyLeftPanelSkinEditorState();
                FilterPanel.RestoreEditorState(filterExpanded, openFilterDropdown);
                LeftPanel.RestoreEditorDropdowns(leaderboardDropdownOpen, judgementDropdownOpen);
            }
            Navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
            ConfigureNavigation(Navigation);
            SetEditorTargets(Navigation);
        }

        public void SetSkinEditorLayout(bool active)
        {
            if (active && !EditorLayoutActive)
            {
                RightClickOptions?.Dismiss();
                BeforeEditor = (ConfigManager.SelectOrderMapsetsBy.Value, ConfigManager.SelectGroupMapsetsBy.Value,
                    SelectionScreen.OpenedPlaylist, SelectionScreen.ActiveLeftPanel.Value, MapManager.Selected.Value,
                    LeftPanel.TheaterSelection.Enabled, LeftPanel.TheaterSelection.SelectedScores.ToArray());
                ApplyLeftPanelSkinEditorState();
            }
            else if (!active && EditorLayoutActive)
            {
                SelectedEditorTargetId = null;
                if (ConfigManager.SelectOrderMapsetsBy.Value != BeforeEditor.Sort)
                    ConfigManager.SelectOrderMapsetsBy.Value = BeforeEditor.Sort;
                if (ConfigManager.SelectGroupMapsetsBy.Value != BeforeEditor.Group)
                    ConfigManager.SelectGroupMapsetsBy.Value = BeforeEditor.Group;
                SelectionScreen.ShowPlaylist(BeforeEditor.Playlist, animate: false);
                SelectionScreen.ActiveLeftPanel.Value = BeforeEditor.Panel;
                PreviewEmptyStates();
                LeftPanel.SetSkinEditorState(false, BeforeEditor.Theater);
                if (BeforeEditor.Theater && BeforeEditor.Map == MapManager.Selected.Value)
                {
                    foreach (var score in BeforeEditor.Scores)
                        if (!LeftPanel.TheaterSelection.IsSelected(score))
                            LeftPanel.TheaterSelection.Toggle(score);
                }
                BeforeEditor = default;
            }

            EditorLayoutActive = active;
            EditorRoot.Visible = active;
            UpdateEditorLayout();
        }

        public void OnSkinEditorTargetSelected(string? targetId)
        {
            SelectedEditorTargetId = targetId;
            if (!EditorLayoutActive)
                return;

            PreviewEmptyStates();
            ApplyLeftPanelSkinEditorState();
        }

        private void PreviewEmptyStates()
        {
            List.Visible = SelectedEditorTargetId != "selection-empty-state";
            List.UpdateWhenInvisible = List.Visible;
            EmptyState.Visible = !List.Visible || SelectionScreen.AvailableMapsets.Count == 0;
            PlaylistList.PreviewEmptyState(SelectedEditorTargetId == "selection-playlist-empty");
        }

        private void ApplyLeftPanelSkinEditorState()
        {
            LeftPanel.SetSkinEditorState(true, BeforeEditor.Theater, SelectedEditorTargetId);
        }

        private void RevealEditorRowMode(bool single)
        {
            if (SelectionScreen.UsesSingleDifficultyRows == single)
                return;

            ConfigManager.SelectOrderMapsetsBy.Value = single ? OrderMapsetsBy.Difficulty : OrderMapsetsBy.Artist;
        }

        private void SetEditorTargets(ScreenNavigation navigation)
        {
            Targets = new List<SkinEditorTarget>
            {
                new("selection-background", LocalizationManager.Get("SkinEditor_Component_Background"),
                    "Screens.Selection.Background", Background)
            };
            Targets.AddRange(LeftPanel.GetSkinEditorTargets());
            Targets.AddRange(FilterPanel.GetSkinEditorTargets());
            Targets.AddRange(List.GetSkinEditorTargets(() =>
            {
                if (ConfigManager.SelectGroupMapsetsBy.Value == GroupMapsetsBy.Playlists)
                    FilterPanel.SelectGroup(false);
            }, RevealEditorRowMode));
            Targets.AddRange(PlaylistList.GetSkinEditorTargets(PlaylistHeader, () =>
            {
                SelectionScreen.ClosePlaylist();
                FilterPanel.SelectGroup(true);
            }));
            Targets.Add(new SkinEditorTarget("selection-empty-state", "Empty State",
                "Screens.Selection.Details.SecondaryTextColor", EmptyState) { ParentId = "Mapset List" });
            Targets.Add(new SkinEditorTarget("footer-music-player-selection-stats", "Stat Panel", new[]
            {
                "Shared.MusicPlayer.SelectionStatsDisplay",
                "Shared.MusicPlayer.SelectionStatsBackgroundColor",
                "Shared.MusicPlayer.SelectionStatsColor",
                "Shared.MusicPlayer.SelectionStats"
            }, navigation.SelectionStatsEditorSurface)
            {
                UseCheckboxes = true,
                ParentId = "jukebox"
            });
            Targets.Add(new SkinEditorTarget("selection-jukebox-background", "Jukebox Background",
                "Shared.MusicPlayer.BackgroundColor", navigation.MusicPlayerBackgroundEditorSurface) { ParentId = "jukebox" });
            Targets.Add(new SkinEditorTarget("selection-jukebox-controls", "Jukebox Controls",
                "Shared.MusicPlayer.ForegroundColor", navigation.MusicPlayerControlsEditorSurface) { ParentId = "jukebox" });
            Targets.Add(new SkinEditorTarget("selection-jukebox-title", "Jukebox Title",
                "Shared.MusicPlayer.ForegroundColor", navigation.MusicPlayerTitleEditorSurface) { ParentId = "jukebox" });
            Targets.Add(new SkinEditorTarget("selection-jukebox-time", "Jukebox Time",
                "Shared.MusicPlayer.SecondaryForegroundColor", navigation.MusicPlayerTimeEditorSurface) { ParentId = "jukebox" });
            Targets.AddRange(navigation.GetSkinEditorTargets().Where(target => target.Id != "footer-music-player"));
        }
    }
}
