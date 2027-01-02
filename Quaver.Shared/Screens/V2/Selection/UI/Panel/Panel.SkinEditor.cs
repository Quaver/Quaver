using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel
{
    internal sealed partial class Panel
    {
        private LeaderboardPreview Preview { get; set; }
        internal bool IsLeaderboardDropdownOpen => LeaderboardTypeDropdown.Opened;
        internal bool IsJudgementDropdownOpen => ModifiersPanel?.IsDropdownOpen == true;

        internal void RestoreEditorDropdowns(bool leaderboard, bool judgement)
        {
            if (leaderboard)
                LeaderboardTypeDropdown.Open();
            if (judgement)
                ModifiersPanel?.OpenEditorDropdown();
        }

        internal void SetSkinEditorState(bool active, bool theater, string? target = null)
        {
            IsSkinEditorOpen = active;
            Preview = target switch
            {
                "selection-personal-best-empty" => LeaderboardPreview.EmptyPersonalBest,
                "selection-leaderboard-empty" => LeaderboardPreview.Empty,
                "selection-leaderboard-update-button" => LeaderboardPreview.Outdated,
                "selection-leaderboard" or "selection-leaderboard-text" or "selection-leaderboard-time" or
                    "selection-leaderboard-rating" or "selection-leaderboard-beatability" => LeaderboardPreview.Rows,
                _ when target?.StartsWith("selection-personal-best", StringComparison.Ordinal) == true => LeaderboardPreview.PersonalBest,
                _ => LeaderboardPreview.None
            };
            LeaderboardPanel?.SetPreview(Preview);
            TheaterSelection.SetEnabled(theater || target is "selection-theater" or "selection-theater-watch");
            LayoutModifierIcons();
            RefreshSelectedPanel();
        }

        internal IReadOnlyList<SkinEditorTarget> GetSkinEditorTargets()
        {
            var scores = new SkinEditorRows<LeaderboardRow>("Left Panel/Leaderboard/Leaderboard Row",
                () => (LeaderboardPanel?.Scores.HoveredRow)!, () => (LeaderboardPanel?.Scores.VisibleRow)!);
            var personalBest = new SkinEditorRows<LeaderboardRow>("Left Panel/Personal Best/Row",
                () => (LeaderboardPanel?.Footer.PersonalBestRow.HoveredRow)!,
                () => (LeaderboardPanel?.Footer.PersonalBestRow.VisibleRow)!);

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("Left Panel", "Left Panel"),
                SkinEditorTarget.Group("Left Panel/Leaderboard", "Leaderboard", "Left Panel",
                    () => ActivePanel.Value = SelectContainerPanel.Leaderboard),
                SkinEditorTarget.Group("Left Panel/Leaderboard/Leaderboard Row", "Leaderboard Row", "Left Panel/Leaderboard"),
                SkinEditorTarget.Group("Left Panel/Leaderboard/Theater", "Theater", "Left Panel/Leaderboard"),
                SkinEditorTarget.Group("Left Panel/Leaderboard/Dropdown", "Dropdown", "Left Panel/Leaderboard",
                    () => RestoreEditorDropdowns(true, false)),
                SkinEditorTarget.Group("Left Panel/Personal Best", "Personal Best", "Left Panel",
                    () => ActivePanel.Value = SelectContainerPanel.Leaderboard),
                SkinEditorTarget.Group("Left Panel/Personal Best/Row", "Row", "Left Panel/Personal Best"),
                SkinEditorTarget.Group("Left Panel/Modifiers", "Modifiers", "Left Panel",
                    () => ActivePanel.Value = SelectContainerPanel.Modifiers),
                SkinEditorTarget.Group("Left Panel/Modifiers/Judgement Dropdown", "Judgement Dropdown", "Left Panel/Modifiers",
                    () => RestoreEditorDropdowns(false, true)),
                new("selection-left-panel-header", "Panel Header", "Screens.Selection.LeftPanel.Header", Header) { ParentId = "Left Panel" },
                new("selection-left-panel-content", "Panel Content", "Screens.Selection.LeftPanel.Content", ContentBackground) { ParentId = "Left Panel/Leaderboard" },
                new("selection-left-panel-footer", "Panel Footer", "Screens.Selection.LeftPanel.Footer", FooterBackground) { ParentId = "Left Panel/Modifiers" },
                new("selection-left-panel-tabs", "Panel Tabs", new[]
                {
                    "Screens.Selection.LeftPanel.SelectedButtonColor",
                    "Screens.Selection.LeftPanel.UnselectedButtonColor",
                    "Screens.Selection.LeftPanel.TextColor"
                }, new Drawable[] { LeaderboardButton, ModifiersButton }) { ParentId = "Left Panel" },
                new("selection-reset-modifiers", "Reset Modifiers", "Screens.Selection.LeftPanel.TextColor", ResetModifiersButton) { ParentId = "Left Panel/Modifiers" },
                new("selection-map-preview-button", "Map Preview Button", new[]
                {
                    "Screens.Selection.LeftPanel.SelectedButtonColor",
                    "Screens.Selection.LeftPanel.UnselectedButtonColor"
                }, MapViewButton) { ParentId = "Left Panel" },
                scores.Part("selection-leaderboard", "Leaderboard Row", row => row.EditorSurface,
                    "Screens.Selection.Leaderboard.RowBackground",
                    "Screens.Selection.Leaderboard.RowHover"),
                scores.Part("selection-leaderboard-text", "Leaderboard Text", row => row.TextEditorSurface,
                    "Screens.Selection.Leaderboard.TextColor"),
                scores.Part("selection-leaderboard-time", "Leaderboard Time", row => row.TimeEditorSurface,
                    "Screens.Selection.Leaderboard.MetadataColor",
                    "Screens.Selection.Leaderboard.RecentScoreColor"),
                scores.Part("selection-leaderboard-rating", "Leaderboard Rating", row => row.RatingEditorSurface,
                    "Screens.Selection.Leaderboard.RatingColor"),
                scores.Part("selection-leaderboard-beatability", "Leaderboard Beatability", row => row.BeatabilityEditorSurface,
                    "Screens.Selection.Leaderboard.BeatableColor",
                    "Screens.Selection.Leaderboard.UnbeatableColor"),
                new("selection-leaderboard-scrollbar", "Leaderboard Scrollbar", new[]
                {
                    "Screens.Selection.Leaderboard.ScrollbarColor",
                    "Screens.Selection.Leaderboard.ScrollbarTrackColor"
                }, LeaderboardContent)
                {
                    ParentId = "Left Panel/Leaderboard",
                    PreviewHitTest = () => (LeaderboardPanel?.ScrollbarEditorSurface)!,
                    SelectedSurface = () => (LeaderboardPanel?.ScrollbarEditorSurface)!
                },
                new("selection-leaderboard-empty", "Leaderboard Empty State", "Screens.Selection.Leaderboard.TextColor", LeaderboardContent)
                {
                    ParentId = "Left Panel/Leaderboard",
                    PreviewHitTest = () => (LeaderboardPanel?.EmptyStateEditorSurface)!,
                    SelectedSurface = () => (LeaderboardPanel?.EmptyStateEditorSurface)!
                },
                new("selection-leaderboard-update-button", "Update Map Button", new[]
                {
                    "Screens.Selection.Leaderboard.UpdateButtonBackground",
                    "Screens.Selection.Leaderboard.TextColor"
                }, LeaderboardContent)
                {
                    ParentId = "Left Panel/Leaderboard",
                    PreviewHitTest = () => (LeaderboardPanel?.UpdateButtonEditorSurface)!,
                    SelectedSurface = () => (LeaderboardPanel?.UpdateButtonEditorSurface)!
                },
                new("selection-leaderboard-dropdown", "Leaderboard Dropdown", new[]
                {
                    "Screens.Selection.LeftPanel.SelectedButtonColor",
                    "Screens.Selection.Leaderboard.TextColor"
                }, LeaderboardTypeDropdown) { ParentId = "Left Panel/Leaderboard" },
                new("selection-theater", "Theater Toggle", new[]
                {
                    "Screens.Selection.LeftPanel.SelectedButtonColor",
                    "Screens.Selection.LeftPanel.UnselectedButtonColor"
                }, TheaterToggleButton) { ParentId = "Left Panel/Leaderboard/Theater" },
                new("selection-theater-watch", "Theater Watch", new[]
                {
                    "Screens.Selection.Leaderboard.WatchButtonBackground",
                    "Screens.Selection.LeftPanel.TextColor"
                }, TheaterWatchButton) { ParentId = "Left Panel/Leaderboard/Theater" },
                new("selection-personal-best", "Personal Best Background", "Screens.Selection.PersonalBest.Background",
                    PersonalBestBackground) { ParentId = "Left Panel/Personal Best" },
                new("selection-personal-best-label", "Personal Best Label", new[]
                {
                    "Screens.Selection.PersonalBest.LabelColor",
                    "Screens.Selection.PersonalBest.TextColor"
                }, Footer)
                {
                    ParentId = "Left Panel/Personal Best",
                    PreviewHitTest = () => (LeaderboardPanel?.PersonalBestLabelEditorSurface)!,
                    SelectedSurface = () => (LeaderboardPanel?.PersonalBestLabelEditorSurface)!
                },
                new("selection-personal-best-position", "Personal Best Position", new[]
                {
                    "Screens.Selection.PersonalBest.ComponentColor",
                    "Screens.Selection.PersonalBest.TextColor",
                    "Screens.Selection.PersonalBest.MetadataColor",
                    "Screens.Selection.PersonalBest.RatingColor"
                }, Footer)
                {
                    ParentId = "Left Panel/Personal Best",
                    PreviewHitTest = () => (LeaderboardPanel?.PersonalBestPositionEditorSurface)!,
                    SelectedSurface = () => (LeaderboardPanel?.PersonalBestPositionEditorSurface)!
                },
                personalBest.Part("selection-personal-best-row", "Personal Best Row", row => row.EditorSurface,
                    "Screens.Selection.PersonalBest.RowBackground",
                    "Screens.Selection.PersonalBest.RowHover"),
                personalBest.Part("selection-personal-best-row-text", "Personal Best Text", row => row.TextEditorSurface,
                    "Screens.Selection.PersonalBest.TextColor"),
                personalBest.Part("selection-personal-best-row-time", "Personal Best Time", row => row.TimeEditorSurface,
                    "Screens.Selection.PersonalBest.MetadataColor",
                    "Screens.Selection.PersonalBest.RecentScoreColor"),
                personalBest.Part("selection-personal-best-row-rating", "Personal Best Rating", row => row.RatingEditorSurface,
                    "Screens.Selection.PersonalBest.RatingColor"),
                personalBest.Part("selection-personal-best-row-beatability", "Personal Best Beatability", row => row.BeatabilityEditorSurface,
                    "Screens.Selection.PersonalBest.BeatableColor",
                    "Screens.Selection.PersonalBest.UnbeatableColor"),
                new("selection-personal-best-empty", "Personal Best Empty State", "Screens.Selection.PersonalBest.TextColor", Footer)
                {
                    ParentId = "Left Panel/Personal Best",
                    PreviewHitTest = () => (LeaderboardPanel?.PersonalBestEmptyEditorSurface)!,
                    SelectedSurface = () => (LeaderboardPanel?.PersonalBestEmptyEditorSurface)!
                },
                new("selection-modifiers", SelectionLocalization.Get("Modifiers"), new[]
                    {
                        "Screens.Selection.Modifiers.RowColor"
                    }, ModifiersContent)
                {
                    ParentId = "Left Panel/Modifiers",
                    PreviewHitTest = () => (ModifiersPanel?.RowEditorSurface)!,
                    SelectedSurface = () => (ModifiersPanel?.RepresentativeRowEditorSurface)!
                },
                new("selection-modifier-section", "Modifier Section", new[]
                {
                    "Screens.Selection.Modifiers.SectionColor",
                    "Screens.Selection.Modifiers.SectionTextColor",
                    "Screens.Selection.Modifiers.DescriptionColor",
                    "Screens.Selection.Modifiers.RowColor"
                }, ModifiersContent)
                {
                    ParentId = "Left Panel/Modifiers",
                    PreviewHitTest = () => (ModifiersPanel?.SectionEditorSurface)!,
                    SelectedSurface = () => (ModifiersPanel?.RepresentativeSectionEditorSurface)!
                },
                new("selection-judgement-dropdown", "Judgement Dropdown", new[]
                {
                    "Screens.Selection.Modifiers.RowColor",
                    "Screens.Selection.Modifiers.DropdownTextColor"
                }, ModifiersContent)
                {
                    ParentId = "Left Panel/Modifiers",
                    PreviewHitTest = () => (ModifiersPanel?.DropdownTriggerEditorSurface)!,
                    SelectedSurface = () => (ModifiersPanel?.DropdownTriggerEditorSurface)!
                },
                new("selection-judgement-dropdown-list", "Judgement Dropdown List", new[]
                {
                    "Screens.Selection.Modifiers.DropdownItemColor",
                    "Screens.Selection.Modifiers.DropdownHoverColor",
                    "Screens.Selection.Modifiers.DropdownSelectedItemColor",
                    "Screens.Selection.Modifiers.DropdownTextColor",
                    "Screens.Selection.Modifiers.DropdownDividerColor"
                }, ModifiersContent)
                {
                    ParentId = "Left Panel/Modifiers/Judgement Dropdown",
                    PreviewHitTest = () => (ModifiersPanel?.DropdownMenuEditorSurface)!,
                    SelectedSurface = () => (ModifiersPanel?.DropdownMenuEditorSurface)!
                },
                new("selection-judgement-dropdown-scrollbar", "Judgement Dropdown Scrollbar", "Screens.Selection.Modifiers.DropdownScrollbarColor",
                    ModifiersContent)
                {
                    ParentId = "Left Panel/Modifiers/Judgement Dropdown",
                    PreviewHitTest = () => (ModifiersPanel?.DropdownScrollbarEditorSurface)!,
                    SelectedSurface = () => (ModifiersPanel?.DropdownScrollbarEditorSurface)!
                },
                new("selection-leaderboard-dropdown-list", "Leaderboard Dropdown List",
                    new[]
                    {
                        "Shared.Dropdown.ItemColor",
                        "Shared.Dropdown.HoverColor",
                        "Shared.Dropdown.SelectedItemColor",
                        "Shared.Dropdown.DividerColor",
                        "Screens.Selection.Leaderboard.TextColor"
                    }, LeaderboardContent)
                {
                    ParentId = "Left Panel/Leaderboard/Dropdown",
                    PreviewHitTest = () => LeaderboardTypeDropdown.EditorMenuSurface,
                    SelectedSurface = () => LeaderboardTypeDropdown.EditorMenuSurface
                },
                new("selection-leaderboard-dropdown-scrollbar", "Leaderboard Dropdown Scrollbar", "Shared.Dropdown.ScrollbarColor",
                    LeaderboardContent)
                {
                    ParentId = "Left Panel/Leaderboard/Dropdown",
                    PreviewHitTest = () => LeaderboardTypeDropdown.EditorScrollbarSurface,
                    SelectedSurface = () => LeaderboardTypeDropdown.EditorScrollbarSurface
                },
            };
        }
    }
}
