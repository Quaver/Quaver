using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard;
using Quaver.Shared.Screens.V2.SkinEditor;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    internal sealed partial class DownloadingLeaderboardPanel
    {
        private bool EditorPreview { get; set; }

        internal void SetEditorPreview(bool active)
        {
            if (EditorPreview == active)
                return;

            EditorPreview = active;
            if (!active)
                TypeDropdown.CloseImmediately();
            UpdateDifficultyList();
            MapPreviewContent?.SetEditorPreview(active);
            if (ShowingMapPreview)
                ShowMapPreview();
            else
                ShowTab(ShowingLeaderboard || !InfoTab.Visible);
            RequestScores();
        }

        internal IEnumerable<SkinEditorTarget> GetSkinEditorTargets()
        {
            const string panel = "Screens.Downloading.LeftPanel.";
            const string dropdown = "Screens.Downloading.LeaderboardDropdown.";
            const string scores = "Screens.Downloading.Leaderboard.";
            const string difficulty = "Screens.Downloading.Difficulty.";
            var rows = new SkinEditorRows<LeaderboardRow>("download-leaderboard",
                () => Scores.HoveredRow, () => Scores.VisibleRow);

            var difficulties = new SkinEditorRows<DownloadingDifficultyList.DifficultyRow>("download-difficulties",
                () => (InfoList.IsHovered() ? InfoList.Pool.OfType<DownloadingDifficultyList.DifficultyRow>()
                    .FirstOrDefault(item => item.Visible && item.IsHovered()) : null)!,
                () => InfoList.Pool.OfType<DownloadingDifficultyList.DifficultyRow>().FirstOrDefault(item =>
                    item.Visible && item.ScreenRectangle.Intersects(InfoList.ScreenRectangle))!);

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("download-panel", "Left Panel"),
                new("download-header", "Panel header", panel + "Header", Header) { ParentId = "download-panel" },
                new("download-content", "Panel content", panel + "Content", Content) { ParentId = "download-panel" },
                new("download-tabs", "Panel tabs", new[]
                {
                    panel + "SelectedButtonColor", panel + "UnselectedButtonColor", panel + "TextColor"
                }, InfoTab, LeaderboardTab) { ParentId = "download-panel" },
                new("download-map-preview-button", "Map Preview Button", new[]
                {
                    panel + "SelectedButtonColor", panel + "UnselectedButtonColor"
                }, MapViewButton) { ParentId = "download-panel" },
                SkinEditorTarget.Group("download-leaderboard", "Leaderboard", "download-panel", () => ShowTab(true)),
                new("download-type", "Leaderboard dropdown", new[]
                {
                    dropdown + "TriggerColor", dropdown + "TextColor", dropdown + "IconColor"
                }, TypeDropdown) { ParentId = "download-leaderboard" },
                new("download-type-list", "Leaderboard dropdown list", new[]
                {
                    dropdown + "ItemColor", dropdown + "HoverColor", dropdown + "SelectedItemColor",
                    dropdown + "TextColor", dropdown + "SelectedTextColor"
                }, TypeDropdown.Open)
                {
                    ParentId = "download-type",
                    PreviewHitTest = () => (TypeDropdown.Opened ? TypeDropdown.EditorMenuSurface : null)!,
                    SelectedSurface = () => TypeDropdown.EditorMenuSurface
                },
                rows.Part("download-score", "Score row", item => item.EditorSurface, scores + "RowBackground", scores + "RowHover"),
                rows.Part("download-score-text", "Score text", item => item.TextEditorSurface, scores + "TextColor"),
                rows.Part("download-score-date", "Score date", item => item.TimeEditorSurface, scores + "MetadataColor", scores + "RecentScoreColor"),
                rows.Part("download-score-rating", "Rating", item => item.RatingEditorSurface, scores + "RatingColor"),
                new("download-score-scroll", "Scrollbar", new[] { scores + "ScrollbarColor", scores + "ScrollbarTrackColor" },
                    Scores.Scrollbar, Scores.ScrollbarBackground) { ParentId = "download-leaderboard" },
                SkinEditorTarget.Group("download-difficulties", "Difficulty List", "download-panel", () => ShowTab(false)),
                difficulties.Part("download-difficulty", "Difficulty row", item => item,
                    difficulty + "Background", difficulty + "HoveredBackgroundColor",
                    difficulty + "SelectedBackgroundColor"),
                difficulties.Part("download-rating", "Difficulty rating", item => item.RatingPill, difficulty + "DifficultyPill"),
                difficulties.Part("download-ln", "Long notes", item => !item.LongNoteIcon.Visible
                    ? item : item.LongNoteIcon.IsHovered() ? item.LongNoteIcon : item.LongNoteValue, difficulty + "ShowLongNoteStat", difficulty + "DifficultyStatColor"),
                new("download-difficulty-scroll", "Scrollbar", new[]
                {
                    difficulty + "ScrollbarColor", difficulty + "ScrollbarTrackColor"
                }, InfoList.Scrollbar, InfoList.ScrollbarBackground) { ParentId = "download-difficulties" }
            };
        }
    }
}
