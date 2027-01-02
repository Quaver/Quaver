using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    internal sealed partial class MultiplayerLobbySearchPanel
    {
        internal int OpenDropdownIndex => Dropdowns.FindIndex(dropdown => dropdown.Opened);

        internal void OpenDropdown(int index)
        {
            if (index >= 0 && index < Dropdowns.Count)
                Dropdowns[index].Open();
        }

        internal IEnumerable<SkinEditorTarget> GetSkinEditorTargets()
        {
            const string filter = "Screens.MultiplayerLobby.FilterStyle.";
            const string dropdown = "Screens.MultiplayerLobby.Dropdown.";
            V2DropdownBase OpenMenu() => Dropdowns.FirstOrDefault(item => item.Opened)!;

            SkinEditorTarget Controls(string id, string label, IEnumerable<Drawable> controls, params string[] paths) =>
                new(id, label, paths)
                {
                    ParentId = "lobby-search",
                    PreviewHitTest = () => controls.FirstOrDefault(control => control.IsHovered())!,
                    SelectedSurface = () => controls.FirstOrDefault()!
                };

            return new SkinEditorTarget[]
            {
                new("lobby-search", LocalizationManager.Get("SkinEditor_Component_SearchArea"),
                    filter + "BackgroundColor", this),
                new("lobby-search-field", "Search field", new[]
                {
                    filter + "ControlColor", filter + "TextColor", filter + "PlaceholderColor"
                }, SearchBox)
                {
                    ParentId = "lobby-search"
                },
                Controls("lobby-dropdown", "Dropdown", Dropdowns,
                    dropdown + "TriggerColor", dropdown + "TextColor", dropdown + "IconColor"),
                new("lobby-dropdown-menu", "Dropdown list", new[]
                {
                    dropdown + "ItemColor", dropdown + "HoverColor", dropdown + "SelectedItemColor",
                    dropdown + "TextColor", dropdown + "SelectedTextColor", dropdown + "ScrollbarColor"
                }, () => (OpenMenu() ?? Dropdowns.FirstOrDefault())?.Open())
                {
                    ParentId = "lobby-dropdown",
                    PreviewHitTest = () => (OpenMenu()?.EditorMenuSurface)!,
                    SelectedSurface = () => (OpenMenu()?.EditorMenuSurface)!
                }
            };
        }
    }
}
