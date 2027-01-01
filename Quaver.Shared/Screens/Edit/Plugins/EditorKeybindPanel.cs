using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Config;
using Quaver.Shared.Input;
using Quaver.Shared.Screens.Edit.Input;
using Wobble.Managers;
using Wobble.Graphics.ImGUI;
using Wobble.Input;
using Wobble.Logging;
using Wobble.Platform;

namespace Quaver.Shared.Screens.Edit.Plugins;

public class EditorKeybindPanel : SpriteImGui, IEditorPlugin
{
    public EditorKeybindPanel(EditScreen screen) : base(false, EditorImGuiOptions.GetOptions(), screen.ImGuiScale)
    {
        Screen = screen;
        Initialize();
    }

    public bool IsActive { get; set; }
    public bool IsWindowHovered { get; private set; }
    public string Name => LocalizationManager.Get("Screen_Editor_KeybindEditor");
    public string Author => "WilliamQiufeng";
    public string Description { get; set; } = LocalizationManager.Get("Screen_Editor_KeybindEditorDescription");
    public bool IsBuiltIn { get; set; } = true;
    public string Directory { get; set; } = null!;
    public bool IsWorkshop { get; set; }

    private GenericKeyState PreviousKeyState { get; set; } = null!;

    /// <summary>
    /// </summary>
    private EditScreen Screen { get; }

    private EditorKeybindActions? SelectedAction { get; set; }

    /// <summary>
    ///     If null, nothing happens.
    ///     Otherwise if <see cref="SelectedAction"/> is not null, we will record the next keybind.
    ///     The current value of <see cref="RebindingKeybind"/> will be changed to the next keybind
    ///     for the <see cref="SelectedAction"/>.
    /// </summary>
    private Keybind RebindingKeybind { get; set; } = null!;

    private readonly Keybind _emptyKeybind = new(Keys.None);

    private string _searchQuery = "";

    /// <summary>
    ///     If <see cref="_emptyKeybind"/>, we will record the next key input to be filtered.
    ///     If null, don't apply this filter.
    ///     Otherwise only actions with this keybind will be shown.
    /// </summary>
    private Keybind SearchKeybind { get; set; } = null!;

    /// <summary>
    /// </summary>
    private HashSet<Keybind> ConflictingKeybinds { get; set; } = new();

    /// <summary>
    ///     The entries to show in the table
    ///     If null, use Screen.InputManager.InputConfig.Keybinds
    ///     Otherwise use this
    /// </summary>
    private List<KeyValuePair<EditorKeybindActions, KeybindList>> ShownInputConfigKeybinds { get; set; } = null!;

    /// <summary>
    ///     When the input system get reset, we need to know this.
    /// </summary>
    private ulong LastInputConfigVersion { get; set; }

    public void Initialize()
    {
    }

    protected override void RenderImguiLayout()
    {
        ImGui.SetNextWindowSizeConstraints(new Vector2(450, 0), new Vector2(450, float.MaxValue));
        ImGui.PushFont(Options.Fonts.First().Context);
        var open = IsActive;
        ImGui.Begin(Name, ref open);
        IsWindowHovered = ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();

        DrawDescription();

        if (ImGui.Button(LocalizationManager.Get("Screen_Editor_ShowKeybindFile")))
        {
            try
            {
                Utils.NativeUtils.HighlightInFileManager($"{ConfigManager.GameDirectory.Value}/editor_keys.yaml");
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }
        }

        ImGui.Dummy(new Vector2(10, 10));

        if (LastInputConfigVersion != Screen.InputManager.InputConfig.Version)
        {
            SearchKeybind = null!;
            _searchQuery = "";
            FindConflictingKeybinds();
        }

        DrawEdit();

        DrawTable();

        HandleInput();

        ImGui.End();
        LastInputConfigVersion = Screen.InputManager.InputConfig.Version;
        IsActive = open;
    }

    private void DrawDescription()
    {
        ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_KeybindEditorHelpSelectAction"));
        ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_KeybindEditorHelpChangeOrRemove"));
        ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_KeybindEditorHelpAdd"));
    }

    private void HandleInput()
    {
        var currentKeyState = new GenericKeyState(GenericKeyManager.GetPressedKeys());
        var keys = currentKeyState.UniqueKeyPresses(PreviousKeyState ?? new GenericKeyState(Array.Empty<GenericKey>()));
        PreviousKeyState = currentKeyState;

        if (Equals(SearchKeybind, _emptyKeybind))
        {
            if (keys.Count > 0)
            {
                SearchKeybind = keys.First();
                ApplyFilter();
                return;
            }
        }

        if (RebindingKeybind == null || SelectedAction == null)
            return;
        if (keys.Count > 0)
        {
            var inputConfigKeybind = Screen.InputManager.InputConfig.GetOrDefault(SelectedAction.Value);
            inputConfigKeybind.Remove(RebindingKeybind);
            inputConfigKeybind.Add(keys.First());
            FlushConfig();
            RebindingKeybind = null!;
        }
    }

    private void DrawEdit()
    {
        var selected = SelectedAction.HasValue;
        var selectedAction = selected
            ? SelectedAction.ToString()
            : LocalizationManager.Get("Screen_Editor_None");
        ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_SelectedKeybind", selectedAction));
        ImGui.BeginDisabled(!selected);

        var inputConfig = Screen.InputManager.InputConfig;
        if (ImGui.Button(LocalizationManager.Get("Screen_Editor_ResetToDefault")))
        {
            inputConfig.SetKeybindsForAction(SelectedAction!.Value, Screen.InputManager.InputConfig.DefaultKeybindsFor(SelectedAction!.Value));
            FlushConfig();
        }

        if (ImGui.BeginTable("Keys", 2, ImGuiTableFlags.None))
        {
            if (selected)
            {
                ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Keys"));
                ImGui.TableHeadersRow();
                var keybinds = inputConfig.GetOrDefault(SelectedAction!.Value).ToList();
                if (Equals(RebindingKeybind, _emptyKeybind))
                    keybinds.Add(_emptyKeybind);
                foreach (var keybind in keybinds)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    var isKeybindRebinding = Equals(RebindingKeybind, keybind);
                    if (isKeybindRebinding)
                    {
                        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1, 0, 0, 1));
                        ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_EnterNewKeybind"));
                        ImGui.PopStyleColor();
                    }
                    else
                    {
                        ImGui.TextWrapped(keybind.ToString());

                        ImGui.TableNextColumn();

                        // Don't allow input when search keybind is being recorded
                        ImGui.BeginDisabled(Equals(SearchKeybind, _emptyKeybind) || RebindingKeybind != null);
                        if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Change") +
                                         $"##{SelectedAction.Value}_{keybind}"))
                        {
                            RebindingKeybind = keybind;
                            PreviousKeyState = new GenericKeyState(new GenericKey[]
                                { new() { MouseButton = MouseButton.Left } });
                        }

                        ImGui.SameLine();
                        if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Remove") +
                                         $"##{SelectedAction.Value}_{keybind}"))
                        {
                            inputConfig.RemoveKeybindFromAction(SelectedAction.Value, keybind);
                            FlushConfig();
                        }

                        ImGui.SameLine();
                        var free = keybind.Modifiers.Contains(KeyModifiers.Free);
                        if (ImGui.Checkbox(LocalizationManager.Get("Screen_Editor_Free") +
                                           $"##{SelectedAction.Value}_{keybind}", ref free))
                        {
                            var newKeybind = new Keybind(keybind.Modifiers, keybind.Key);
                            if (!newKeybind.Modifiers.Add(KeyModifiers.Free))
                                newKeybind.Modifiers.Remove(KeyModifiers.Free);

                            inputConfig.RemoveKeybindFromAction(SelectedAction.Value, keybind);
                            inputConfig.AddKeybindToAction(SelectedAction.Value, newKeybind);
                            FlushConfig();
                        }

                        ImGui.SetItemTooltip(LocalizationManager.Get("Screen_Editor_FreeKeybindTooltip"));

                        ImGui.EndDisabled();
                    }
                }
            }

            IsWindowHovered = IsWindowHovered || ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();
            ImGui.EndTable();
        }

        if (!Equals(RebindingKeybind, _emptyKeybind))
        {
            if (ImGui.Button("+"))
            {
                RebindingKeybind = _emptyKeybind;
            }
        }


        ImGui.EndDisabled();
    }

    private void FlushConfig()
    {
        Screen.InputManager.InputConfig.SaveToConfig();
        Screen.ResetInputManager();
        ApplyFilter();
        FindConflictingKeybinds();
    }

    private void ApplyFilter()
    {
        if (string.IsNullOrWhiteSpace(_searchQuery) && SearchKeybind == null)
        {
            ShownInputConfigKeybinds = null!;
            return;
        }

        ShownInputConfigKeybinds = Screen.InputManager.InputConfig.ReadOnlyKeybinds.Where(
            entry =>
                entry.Key.ToString().ToLower().Contains(_searchQuery.ToLower())
                && (SearchKeybind == null || Equals(SearchKeybind, _emptyKeybind) ||
                    entry.Value.Contains(SearchKeybind))
        ).ToList();
    }

    private void FindConflictingKeybinds()
    {
        ConflictingKeybinds.Clear();
        var existingKeybinds = new HashSet<Keybind>();
        foreach (var (_, keybinds) in Screen.InputManager.InputConfig.ReadOnlyKeybinds)
        {
            ConflictingKeybinds.UnionWith(existingKeybinds.Intersect(keybinds));
            existingKeybinds.UnionWith(keybinds);
        }
    }

    private unsafe void DrawTable()
    {
        if (ImGui.InputTextWithHint("##Search", LocalizationManager.Get("Screen_Editor_SearchActions"),
                ref _searchQuery, 100))
        {
            ApplyFilter();
        }

        DrawKeybindSearch();

        if (!ImGui.BeginTable("Keybinds", 2, ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersH)) return;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Name"));
        ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Keybind"));
        ImGui.TableHeadersRow();
        var clipperRaw = new ImGuiListClipper();
        var clipper = new ImGuiListClipperPtr(&clipperRaw);

        var inputConfigKeybinds = ShownInputConfigKeybinds ?? Screen.InputManager.InputConfig.ReadOnlyKeybinds.ToList();
        clipper.Begin(inputConfigKeybinds.Count);
        while (clipper.Step())
        {
            for (var i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
            {
                var (action, keybindList) = inputConfigKeybinds[i];
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                var selected = SelectedAction == action;
                if (!selected)
                    ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(100, 100, 100, 0));

                if (ImGui.Button($"{action}"))
                {
                    SelectedAction = action;
                }

                if (!selected)
                    ImGui.PopStyleColor();
                ImGui.TableNextColumn();

                var conflicting = ConflictingKeybinds.Overlaps(keybindList);
                if (conflicting)
                    ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1, 0, 0, 1));
                ImGui.TextWrapped(string.Join(", ", keybindList));
                if (conflicting)
                    ImGui.PopStyleColor();
            }
        }

        IsWindowHovered = IsWindowHovered || ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();

        ImGui.EndTable();
    }

    private void DrawKeybindSearch()
    {
        var waitingForInput = Equals(SearchKeybind, _emptyKeybind);
        ImGui.BeginDisabled(waitingForInput);

        var str = SearchKeybind?.ToString() ?? "";
        var flags = ImGuiInputTextFlags.EnterReturnsTrue;
        if (waitingForInput)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1, 0, 0, 1));
            flags |= ImGuiInputTextFlags.ReadOnly;
            str = LocalizationManager.Get("Screen_Editor_InputKeybindToSearch");
        }

        if (ImGui.InputTextWithHint("##SearchKeybind", LocalizationManager.Get("Screen_Editor_SearchKeybind"),
                ref str, 20, flags))
        {
            SearchKeybind = (string.IsNullOrWhiteSpace(str) || !Keybind.TryParse(str, out var newSearchKeybind)
                ? null
                : newSearchKeybind)!;
            ApplyFilter();
        }

        ImGui.PopStyleColor();
        ImGui.SameLine();

        // Don't allow input when a keybind is being rebound
        ImGui.BeginDisabled(RebindingKeybind != null);
        if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Input")))
        {
            SearchKeybind = _emptyKeybind;
            PreviousKeyState = new GenericKeyState(new GenericKey[]
                { new() { MouseButton = MouseButton.Left } });
        }

        ImGui.SameLine();
        if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Clear")))
        {
            SearchKeybind = null!;
            ApplyFilter();
        }

        ImGui.EndDisabled();

        ImGui.EndDisabled();
    }
}
