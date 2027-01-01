using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    internal sealed partial class DownloadingSearchPanel
    {
        private List<V2DropdownBase> Dropdowns { get; } = new();
        private List<RoundedButton> Buttons { get; } = new();
        private List<RoundedButton> RankedButtons { get; } = new();
        private Drawable DifficultySlider { get; set; } = null!;
        internal int OpenDropdownIndex => Dropdowns.FindIndex(dropdown => dropdown.Opened);

        internal void OpenDropdown(int index)
        {
            if (index >= 0 && index < Dropdowns.Count)
                Dropdowns[index].Open();
        }

        internal IEnumerable<SkinEditorTarget> GetSkinEditorTargets()
        {
            const string filter = "Screens.Downloading.FilterStyle.";
            const string dropdown = "Screens.Downloading.Dropdown.";
            V2DropdownBase OpenMenu() => Dropdowns.FirstOrDefault(item => item.Opened)!;

            // The filter rebuilds its controls when a toggle changes.
            SkinEditorTarget Controls(string id, string label, IEnumerable<Drawable> controls, params string[] paths) =>
                new(id, label, paths)
                {
                    ParentId = "download-search",
                    PreviewHitTest = () => controls.FirstOrDefault(control => control.IsHovered())!,
                    SelectedSurface = () => controls.FirstOrDefault()!
                };

            return new SkinEditorTarget[]
            {
                new("download-search", LocalizationManager.Get("SkinEditor_Component_SearchArea"),
                    filter + "BackgroundColor", this),
                Controls("download-fields", "Search and difficulty fields", Textboxes,
                    filter + "ControlColor", filter + "TextColor", filter + "PlaceholderColor"),
                Controls("download-buttons", "Filter buttons", Buttons,
                    filter + "ControlColor", filter + "SelectedControlColor", filter + "TextColor"),
                Controls("download-ranked", "Ranked status buttons", RankedButtons,
                    filter + "ControlColor", filter + "TextColor", filter + "RankedControlColor",
                    filter + "UnrankedControlColor", filter + "ClanRankedControlColor"),
                new("download-range", "Difficulty slider", new[]
                {
                    filter + "RangeTrackColor", filter + "RangeSelectedColor", filter + "RangeThumbColor"
                })
                {
                    ParentId = "download-search",
                    PreviewHitTest = () => DifficultySlider,
                    SelectedSurface = () => DifficultySlider
                },
                Controls("download-dropdown", "Dropdown", Dropdowns,
                    dropdown + "TriggerColor", dropdown + "TextColor", dropdown + "IconColor"),
                new("download-dropdown-menu", "Dropdown list", new[]
                {
                    dropdown + "ItemColor", dropdown + "HoverColor", dropdown + "SelectedItemColor",
                    dropdown + "TextColor", dropdown + "SelectedTextColor", dropdown + "ScrollbarColor"
                }, () => (OpenMenu() ?? Dropdowns.FirstOrDefault())?.Open())
                {
                    ParentId = "download-dropdown",
                    PreviewHitTest = () => (OpenMenu()?.EditorMenuSurface)!,
                    SelectedSurface = () => (OpenMenu()?.EditorMenuSurface)!
                }
            };
        }
    }
}
