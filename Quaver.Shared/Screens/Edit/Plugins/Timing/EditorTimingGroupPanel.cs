using System;
using System.Collections.Generic;
using System.Linq;
using Force.DeepCloner;
using ImGuiNET;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Config;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Edit.Actions;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.PlaceBatch;
using Quaver.Shared.Screens.Edit.Actions.TimingGroups.Create;
using Quaver.Shared.Screens.Edit.Actions.TimingGroups.Remove;
using Quaver.Shared.Screens.Edit.Actions.TimingGroups.Rename;
using Quaver.Shared.Screens.Edit.Dialogs;
using Quaver.Shared.Screens.Edit.UI.Playfield;
using Wobble;
using Wobble.Graphics.ImGUI;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;
using Wobble.Managers;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace Quaver.Shared.Screens.Edit.Plugins.Timing
{
    public class EditorTimingGroupPanel : SpriteImGui, IEditorPlugin, IColoredImGuiTitle
    {
        private float _progress;

        /// <summary>
        /// </summary>
        private EditScreen Screen { get; set; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public string Name { get; } = LocalizationManager.Get("Screen_Editor_TimingGroupEditor");

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public string Author { get; } = "WilliamQiufeng";

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public string Description { get; set; } = "";

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public bool IsBuiltIn { get; set; } = true;

        public string Directory { get; set; } = null!;

        public bool IsWorkshop { get; set; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public bool IsActive { get; set; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public bool IsWindowHovered { get; private set; }

        /// <summary>
        /// </summary>
        private HashSet<string> SelectedTimingGroups { get; } = new();

        /// <summary>
        /// </summary>
        private HashSet<string> Clipboard { get; } = new();

        private bool _lastNameEditError;

        public Color TitleColor => PaulToulColorGenerator.ColorScheme[9];

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="screen"></param>
        public EditorTimingGroupPanel(EditScreen screen) : base(false, EditorImGuiOptions.GetOptions(), screen.ImGuiScale)
        {
            Screen = screen;
            Initialize();
            Screen.ActionManager.TimingGroupRenamed += ActionManagerOnTimingGroupRenamed;
            Screen.ActionManager.TimingGroupDeleted += ActionManagerOnTimingGroupDeleted;
        }

        private void ActionManagerOnTimingGroupDeleted(object? sender, EditorTimingGroupRemovedEventArgs e)
        {
            SelectedTimingGroups.Remove(e.Id);
            Clipboard.Remove(e.Id);
        }

        private void ActionManagerOnTimingGroupRenamed(object? sender, EditorTimingGroupRenamedEventArgs e)
        {
            if (SelectedTimingGroups.Contains(e.OldId))
            {
                SelectedTimingGroups.Remove(e.OldId);
                SelectedTimingGroups.Add(e.NewId);
            }

            if (Clipboard.Contains(e.OldId))
            {
                Clipboard.Remove(e.OldId);
                Clipboard.Add(e.NewId);
            }
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public void Initialize()
        {
            SelectedTimingGroups.Clear();

            SelectedTimingGroups.Add(Qua.DefaultScrollGroupId);
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        protected override void RenderImguiLayout()
        {
            if (Screen.WorkingMap.TimingGroups == null)
                return;

            ImGui.SetNextWindowSizeConstraints(new Vector2(356, 0), new Vector2(600, float.MaxValue));
            ImGui.PushFont(Options.Fonts.First().Context);
            ((IColoredImGuiTitle)this).ImGuiPushTitleColors();
            var open = IsActive;
            ImGui.Begin(Name, ref open);

            DrawHeaderText();

            DrawObjectColoringToggle();

            DrawAddButton();
            ImGui.SameLine();
            DrawRemoveButton();
            ImGui.SameLine();
            DrawSelectNotesButton();
            DrawMoveObjectsButton();
            DrawSelectTimingGroupOfSelectedNotesButton();

            if (SelectedTimingGroups.All(x =>
                    Screen.WorkingMap.TimingGroups.TryGetValue(x, out var v) && v is ScrollGroup))
                DrawScrollGroupOptions();

            ImGui.Dummy(new Vector2(0, 10));

            DrawNameInput();

            var isHovered = ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();

            DrawSelectedCountLabel();

            ImGui.Dummy(new Vector2(0, 10));
            DrawTable();

            IsWindowHovered = IsWindowHovered || isHovered;

            ImGui.End();
            ((IColoredImGuiTitle)this).ImGuiPushTitleColors();
            IsActive = open;
        }

        private static void DrawObjectColoringToggle()
        {
            var colorByTimingGroup = ConfigManager.EditorObjectColoring.Value == HitObjectColoring.TimingGroup;
            if (ImGui.Checkbox(LocalizationManager.Get("Screen_Editor_ColorObjectsByTimingGroup"), ref colorByTimingGroup))
            {
                ConfigManager.EditorObjectColoring.Value = colorByTimingGroup
                    ? HitObjectColoring.TimingGroup
                    : HitObjectColoring.None;
            }
        }

        private void DrawMoveObjectsButton()
        {
            ImGui.BeginDisabled(Screen.SelectedHitObjects.Value.Count == 0 || SelectedTimingGroups.Count != 1);
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_MoveSelectedObjectsToGroup")))
            {
                Screen.ActionManager.MoveObjectsToTimingGroup(Screen.SelectedHitObjects.Value, SelectedTimingGroups.First());
            }
            ImGui.EndDisabled();
        }

        private void DrawSelectTimingGroupOfSelectedNotesButton()
        {
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_SelectTimingGroupOfSelectedNotes")))
            {
                if (Screen.SelectedHitObjects.Value.Count == 0)
                {
                    NotificationManager.Show(NotificationLevel.Warning,
                        LocalizationManager.Get("Screen_Editor_NoNotesSelected"));
                    return;
                }
                var groups = Screen.SelectedHitObjects.Value
                    .Select(h => h.TimingGroup)
                    .Distinct()
                    .ToList();
                var newGroupId = groups.First();
                if (groups.Count > 1)
                {
                    if (SelectedTimingGroups.Count == 1)
                    {
                        // Cycle through the groups
                        var currentGroupIndex = groups.IndexOf(SelectedTimingGroups.First());
                        newGroupId = groups[(currentGroupIndex + 1) % groups.Count];
                    }
                }

                SelectedTimingGroups.Clear();
                SelectedTimingGroups.Add(newGroupId);
                Screen.SelectedScrollGroupId = newGroupId;
                NotificationManager.Show(NotificationLevel.Success,
                    LocalizationManager.Get("Screen_Editor_SelectedTimingGroup", newGroupId));
            }
        }

        private void DrawSelectNotesButton()
        {
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_SelectNotes")))
            {
                if (KeyboardManager.IsCtrlDown() || KeyboardManager.IsShiftDown())
                {
                    Screen.SelectedHitObjects.AddRange(Screen.WorkingMap.HitObjects
                        .Where(note => SelectedTimingGroups.Contains(note.TimingGroup)
                                       && !Screen.SelectedHitObjects.Value.Contains(note)).ToList());
                }
                else
                {
                    Screen.SelectedHitObjects.Clear();
                    Screen.SelectedHitObjects.AddRange(Screen.WorkingMap.HitObjects
                        .Where(note => SelectedTimingGroups.Contains(note.TimingGroup)).ToList());
                }
            }

            ImGui.SetItemTooltip(LocalizationManager.Get("Screen_Editor_SelectNotesInTimingGroupsTooltip"));

            ImGui.SameLine();

            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_FilterSelection")))
            {
                var filtered = Screen.SelectedHitObjects.Value
                    .Where(h => SelectedTimingGroups.Contains(h.TimingGroup))
                    .ToList();
                Screen.SelectedHitObjects.Clear();
                Screen.SelectedHitObjects.AddRange(filtered);
            }

            ImGui.SetItemTooltip(LocalizationManager.Get("Screen_Editor_FilterSelectionTooltip"));
        }

        /// <summary>
        /// </summary>
        private void DrawHeaderText()
        {
            ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1f),
                LocalizationManager.Get("Screen_Editor_WhatIsThis"));
            if (ImGui.BeginItemTooltip())
            {
                ImGui.PushTextWrapPos(300);
                ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_TimingGroupHelp"));
                ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_TimingGroupInteractionHelp"));
                ImGui.PopTextWrapPos();
                ImGui.EndTooltip();
            }
        }

        /// <summary>
        /// </summary>
        private void DrawAddButton()
        {
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Add")))
            {
                var newGroupId = Screen.AddNewTimingGroup();
                SelectedTimingGroups.Clear();
                SelectedTimingGroups.Add(newGroupId);

                ImGui.SetKeyboardFocusHere(3); // Focus third input after the button, which is the multiplier
            }
        }

        /// <summary>
        /// </summary>
        private void DrawRemoveButton()
        {
            ImGui.BeginDisabled(SelectedTimingGroups.Count == 0 ||
                                SelectedTimingGroups.Contains(Qua.DefaultScrollGroupId) ||
                                SelectedTimingGroups.Contains(Qua.GlobalScrollGroupId));
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Remove")))
            {
                Screen.ActionManager.PerformBatch(SelectedTimingGroups.Select(
                        IEditorAction (id) =>
                            new EditorActionRemoveTimingGroup(Screen.ActionManager, Screen.WorkingMap, id,
                                Screen.WorkingMap.TimingGroups[id], null!))
                    .ToList());

                SelectedTimingGroups.Clear();
            }

            ImGui.EndDisabled();
        }

        private void DrawScrollGroupOptions()
        {
            if (SelectedTimingGroups.Count == 1)
            {
                if (ImGui.Button(LocalizationManager.Get("Screen_Editor_EditInSvEditor")))
                {
                    var svPanel =
                        (EditorScrollVelocityPanel)Screen.BuiltInPlugins[EditorBuiltInPlugin.ScrollVelocityEditor];
                    Screen.SelectedScrollGroupId = SelectedTimingGroups.First();
                    svPanel.IsActive = true;
                }
            }
        }

        private void DrawNameInput()
        {
            if (SelectedTimingGroups.Count != 1)
                return;

            ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_Name"));

            if (_lastNameEditError)
            {
                ImGui.TextColored(new Vector4(255, 0, 0, 255),
                    LocalizationManager.Get("Screen_Editor_InvalidName"));
            }

            var id = SelectedTimingGroups.First();
            var newId = id;
            var hint = LocalizationManager.Get("Screen_Editor_TimingGroupNamePlaceholder");
            var inputTextFlags = ImGuiInputTextFlags.EnterReturnsTrue;

            if (id is Qua.DefaultScrollGroupId or Qua.GlobalScrollGroupId)
            {
                inputTextFlags |= ImGuiInputTextFlags.ReadOnly;
                hint = LocalizationManager.Get("Screen_Editor_TimingGroupCannotBeRenamed");
            }

            ImGui.BeginDisabled(id is Qua.DefaultScrollGroupId or Qua.GlobalScrollGroupId);
            if (ImGui.InputTextWithHint("##Name", hint, ref newId, 256,
                    inputTextFlags))
            {
                _lastNameEditError = !Screen.ActionManager.RenameTimingGroup(id, newId);
            }

            ImGui.EndDisabled();
        }

        private void DrawColorEdit(string id, TimingGroup timingGroup, ImGuiColorEditFlags colorOptions, string prefix)
        {
            var color = timingGroup.GetColor();
            var colorVec3 = new Vector4(color.R, color.G, color.B, 255) / 256;

            if (ImGui.ColorButton($"##{prefix}", colorVec3, colorOptions))
            {
                if (id != Qua.DefaultScrollGroupId)
                    DialogManager.Show(new EditorChangeTimingGroupColorDialog(id, timingGroup, Screen.ActionManager));
            }

            if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            {
                if (id != Qua.DefaultScrollGroupId)
                {
                    var rng = Random.Shared;
                    var col = new Color(rng.Next(255), rng.Next(255), rng.Next(255));
                    Screen.ActionManager.ChangeTimingGroupColor(id, col);
                }
            }
        }

        /// <summary>
        /// </summary>
        private void DrawSelectedCountLabel()
        {
            ImGui.Dummy(new Vector2(0, 10));
            var count = SelectedTimingGroups.Count;
            var labelText = count > 1
                ? LocalizationManager.Get("Screen_Editor_TimingGroupsSelected", count)
                : "";
            ImGui.Text(labelText);
        }

        /// <summary>
        /// </summary>
        private unsafe void DrawTable()
        {
            if (!ImGui.BeginTable("##TGTable", 3, ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchSame))
            {
                IsWindowHovered = ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();
                return;
            }

            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Id"));
            ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Color"));
            ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Visible"));
            ImGui.TableHeadersRow();
            var clipperRaw = new ImGuiListClipper();
            var clipper = new ImGuiListClipperPtr(&clipperRaw);
            clipper.Begin(Screen.WorkingMap.TimingGroups.Count);

            while (clipper.Step())
            {
                foreach (var (id, timingGroup) in Screen.WorkingMap.TimingGroups.Take(clipper.DisplayStart..clipper.DisplayEnd))
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    // https://github.com/ocornut/imgui/blob/master/docs/FAQ.md#q-why-is-my-widget-not-reacting-when-i-click-on-it
                    // allows all SVs with same truncated time to be selected, instead of just the first in list
                    ImGui.PushID(id);

                    var isSelected = SelectedTimingGroups.Contains(id);

                    if (!isSelected)
                        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(100, 100, 100, 0));

                    if (ImGui.Button(id))
                    {
                        // User holds down control, so add/remove it from the currently list of selected points
                        if (KeyboardManager.IsCtrlDown())
                        {
                            if (isSelected)
                                SelectedTimingGroups.Remove(id);
                            else
                                SelectedTimingGroups.Add(id);
                        }
                        else
                        {
                            if (isSelected)
                            {
                                var hitObjectInfo = Screen.WorkingMap.GetTimingGroupObjects(id).FirstOrDefault();
                                if (hitObjectInfo != null)
                                    Screen.Track.Seek(hitObjectInfo.StartTime);
                            }

                            SelectedTimingGroups.Clear();
                            SelectedTimingGroups.Add(id);

                            if (timingGroup is ScrollGroup)
                                Screen.SelectedScrollGroupId = id;
                        }
                    }

                    RenderSpecialTimingGroupTooltip(id);

                    if (!isSelected)
                        ImGui.PopStyleColor();
                    ImGui.TableNextColumn();
                    const ImGuiColorEditFlags colorOptions = ImGuiColorEditFlags.Float | ImGuiColorEditFlags.NoInputs |
                                                             ImGuiColorEditFlags.NoPicker;
                    DrawColorEdit(id, timingGroup, colorOptions, $"Column_{id}");
                    ImGui.TableNextColumn();

                    var visible = !timingGroup.Hidden;
                    if (ImGui.Checkbox("##Visible", ref visible))
                    {
                        if (KeyboardManager.IsShiftDown())
                        {
                            if (visible)
                            {
                                foreach (var (_, tg) in Screen.WorkingMap.TimingGroups)
                                    tg.Hidden = true;
                            }
                            else
                            {
                                // We are shift unticking a group. If this is the only ticked group,
                                // Make all other groups visible. Otherwise, make them all invisible.
                                // In this action the ticked group will still be visible
                                var b = Screen.WorkingMap.TimingGroups.Values.Count(tg => !tg.Hidden) != 1;
                                foreach (var (_, tg) in Screen.WorkingMap.TimingGroups)
                                    tg.Hidden = b;
                            }

                            timingGroup.Hidden = false;
                        }
                        else
                            timingGroup.Hidden = !visible;
                    }

                    ImGui.PopID();
                }
            }
            _progress = ImGui.GetScrollY() / ImGui.GetScrollMaxY();

            if (float.IsNaN(_progress))
                _progress = 0;

            IsWindowHovered = ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();
            HandleInput();
            ImGui.EndTable();
        }

        private void RenderSpecialTimingGroupTooltip(string id)
        {
            switch (id)
            {
                case Qua.DefaultScrollGroupId:
                    ImGui.SetItemTooltip(LocalizationManager.Get("Screen_Editor_DefaultTimingGroupTooltip"));
                    break;
                case Qua.GlobalScrollGroupId:
                    ImGui.SetItemTooltip(LocalizationManager.Get("Screen_Editor_GlobalTimingGroupTooltip"));
                    break;
            }
        }

        private void HandleInput()
        {
            if (!IsWindowHovered)
                return;

            if (KeyboardManager.IsCtrlDown())
            {
                // Select all
                if (KeyboardManager.IsUniqueKeyPress(Keys.A))
                {
                    SelectedTimingGroups.Clear();
                    SelectedTimingGroups.UnionWith(Screen.WorkingMap.TimingGroups.Keys);
                }
                // Deselect
                else if (KeyboardManager.IsUniqueKeyPress(Keys.D))
                {
                    SelectedTimingGroups.Clear();
                }
            }

            if (KeyboardManager.IsUniqueKeyPress(Keys.Delete))
            {
                if (SelectedTimingGroups.Count != 0)
                {
                    Screen.ActionManager.PerformBatch(SelectedTimingGroups.Select(
                            IEditorAction (id) =>
                                new EditorActionRemoveTimingGroup(Screen.ActionManager, Screen.WorkingMap, id,
                                    Screen.WorkingMap.TimingGroups[id], null!))
                        .ToList());
                    SelectedTimingGroups.Clear();
                }
            }

            if (KeyboardManager.IsUniqueKeyPress(Keys.C))
                CopyToClipboard();

            if (KeyboardManager.IsUniqueKeyPress(Keys.V))
                PasteClipboard();
        }

        /// <summary>
        /// </summary>
        private void CopyToClipboard()
        {
            Clipboard.Clear();

            if (SelectedTimingGroups.Count != 0)
                Clipboard.UnionWith(SelectedTimingGroups);
        }

        /// <summary>
        /// </summary>
        private void PasteClipboard()
        {
            if (Clipboard.Count == 0)
                return;

            Screen.ActionManager.PerformBatch(
                GeneratePasteActions(true, KeyboardManager.IsShiftDown()).ToList());
        }

        private IEnumerable<IEditorAction> GeneratePasteActions(bool offset, bool cloneObjects)
        {
            var objectMap = cloneObjects
                ? Screen.WorkingMap.GetTimingGroupObjects(Clipboard.ToHashSet())
                : new Dictionary<string, List<HitObjectInfo>>();
            var minTime = objectMap.SelectMany(kv => kv.Value.Select(o => o.StartTime)).Append(int.MaxValue).Min();
            var difference = (int)Math.Round(Screen.Track.Time - minTime, MidpointRounding.AwayFromZero);

            foreach (var originalTimingGroupId in Clipboard)
            {
                if (!Screen.WorkingMap.TimingGroups.TryGetValue(originalTimingGroupId, out var point))
                    continue;

                var clonedGroup = point.DeepClone();
                var newId = EditorPluginUtils.GenerateTimingGroupId(originalTimingGroupId + "_");

                var childHitObjects = objectMap.GetValueOrDefault(originalTimingGroupId, new List<HitObjectInfo>())
                    .DeepClone();
                foreach (var childHitObject in childHitObjects)
                {
                    childHitObject.TimingGroup = newId;
                    if (offset)
                    {
                        if (childHitObject.IsLongNote)
                            childHitObject.EndTime += difference;
                        childHitObject.StartTime += difference;
                    }
                }

                if (offset)
                    childHitObjects.RemoveAll(h =>
                        h.StartTime > Screen.Track.Length || h.EndTime > Screen.Track.Length);

                if (offset && clonedGroup is ScrollGroup scrollGroup)
                {
                    foreach (var sv in scrollGroup.ScrollVelocities)
                    {
                        sv.StartTime += difference;
                    }

                    scrollGroup.ScrollVelocities.RemoveAll(sv => sv.StartTime > Screen.Track.Length);
                }

                yield return new EditorActionPlaceHitObjectBatch(Screen.ActionManager, Screen.WorkingMap,
                    childHitObjects);

                yield return new EditorActionCreateTimingGroup(Screen.ActionManager, Screen.WorkingMap, newId,
                    clonedGroup,
                    childHitObjects);
            }
        }

        public override void Destroy()
        {
            Screen.ActionManager.TimingGroupRenamed -= ActionManagerOnTimingGroupRenamed;
            Screen.ActionManager.TimingGroupDeleted -= ActionManagerOnTimingGroupDeleted;
            base.Destroy();
        }
    }
}
