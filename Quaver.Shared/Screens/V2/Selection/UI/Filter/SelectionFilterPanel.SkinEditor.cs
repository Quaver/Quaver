using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Filter
{
    internal sealed partial class SelectionFilterPanel
    {
        internal bool EditorExpanded => Expanded;
        private V2DropdownBase[] Dropdowns => new V2DropdownBase[]
        {
            KeymodeDropdown, SortDropdown, PlaylistSortDropdown, GameDropdown
        };

        internal int EditorOpenDropdown => Array.FindIndex(Dropdowns, dropdown => dropdown.Opened);

        internal void RestoreEditorState(bool expanded, int dropdown)
        {
            if (expanded)
            {
                Expand();
                ClearAnimations(AnimationProperty.Height);
                Height = ExpandedHeight;
                UpdateExpandedContentVisibility();
            }

            if (dropdown >= 0)
                Dropdowns[dropdown].Open();
        }

        internal IReadOnlyList<SkinEditorTarget> GetSkinEditorTargets()
        {
            var dropdowns = Dropdowns;
            V2DropdownBase OpenDropdown() => dropdowns.FirstOrDefault(dropdown => dropdown.Opened)!;

            var targets = new List<SkinEditorTarget>
            {
                new("selection-filters", LocalizationManager.Get("Screen_Editor_Filter"), "Screens.Selection.Filter.Background", () => Expand(), Background),
                new("selection-filter-search", "Search", new[]
                {
                    "Screens.Selection.Filter.ExpandButtonColor",
                    "Screens.Selection.Filter.SearchTextColor",
                    "Screens.Selection.Filter.SearchPlaceholderColor"
                }, SearchBox),
                new("selection-filter-random", "Random Button", new[]
                {
                    "Screens.Selection.Filter.ExpandButtonColor",
                    "Screens.Selection.Filter.ExpandIconColor"
                }, RandomButton),
                new("selection-filter-buttons", "Filter Tabs", new[]
                {
                    "Screens.Selection.Filter.ExpandButtonColor",
                    "Screens.Selection.Filter.SelectedControlColor",
                    "Screens.Selection.Filter.SearchTextColor"
                }, MapsetsButton, PlaylistsButton),
                new("selection-filter-expand", "Expand Button", new[]
                {
                    "Screens.Selection.Filter.ExpandButtonColor",
                    "Screens.Selection.Filter.ExpandIconColor"
                }, ExpandButton),
                new("selection-filter-range", "Difficulty Range", new[]
                {
                    "Screens.Selection.Filter.RangeTrackColor",
                    "Screens.Selection.Filter.RangeSelectedColor",
                    "Screens.Selection.Filter.RangeThumbColor"
                }, DifficultySlider),
                new("selection-filter-difficulty-input", "Difficulty Input", new[]
                {
                    "Screens.Selection.Filter.ExpandButtonColor",
                    "Screens.Selection.Filter.SearchTextColor"
                }, MinimumDifficultyInput, MaximumDifficultyInput),
                new("selection-filter-dropdowns", "Filter Dropdown", new[]
                {
                    "Screens.Selection.Filter.ExpandButtonColor",
                    "Shared.Dropdown.TextColor",
                    "Shared.Dropdown.IconColor"
                }, Dropdowns),
                new("selection-filter-dropdown-list", "Dropdown List", new[]
                    {
                        "Shared.Dropdown.ItemColor",
                        "Shared.Dropdown.HoverColor",
                        "Shared.Dropdown.SelectedItemColor",
                        "Shared.Dropdown.TextColor",
                        "Shared.Dropdown.SelectedTextColor",
                        "Shared.Dropdown.IconColor",
                        "Shared.Dropdown.DividerColor"
                    }, this)
                {
                    PreviewHitTest = () => (OpenDropdown()?.EditorMenuSurface)!,
                    SelectedSurface = () => (OpenDropdown()?.EditorMenuSurface)!
                },
                new("selection-filter-dropdown-scrollbar", "Dropdown Scrollbar", "Shared.Dropdown.ScrollbarColor", this)
                {
                    PreviewHitTest = () => (OpenDropdown()?.EditorScrollbarSurface)!,
                    SelectedSurface = () => (OpenDropdown()?.EditorScrollbarSurface)!
                },
            };
            foreach (var target in targets)
            {
                target.ParentId = target.Id.StartsWith("selection-filter-dropdown", StringComparison.Ordinal)
                    ? "Filters/Dropdown" : "Filters";
            }
            targets.Add(SkinEditorTarget.Group("Filters", "Filters", reveal: Expand));
            targets.Add(SkinEditorTarget.Group("Filters/Dropdown", "Dropdown", "Filters",
                () => RestoreEditorState(true, Math.Max(0, EditorOpenDropdown))));
            return targets;
        }
    }
}
