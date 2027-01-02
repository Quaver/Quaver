using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using ImGuiNET;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Helpers;
using Quaver.API.Maps;
using Quaver.API.Maps.Structures;
using Quaver.Shared.Helpers;
using Wobble.Graphics.ImGUI;
using Wobble.Input;
using Wobble.Managers;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace Quaver.Shared.Screens.Edit.Plugins.Timing
{
    public class EditorScrollSpeedFactorPanel : SpriteImGui, IEditorPlugin, IColoredImGuiTitle
    {
        private float _progress;

        /// <summary>
        /// </summary>
        private EditScreen Screen { get; }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public string Name { get; } = LocalizationManager.Get("Screen_Editor_ScrollSpeedFactorEditor");

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public string Author { get; } = "Swan";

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
        private int? NeedsToScrollToFirstSelectedSv { get; set; }

        /// <summary>
        /// </summary>
        private int? NeedsToScrollToLastSelectedSv { get; set; }

        /// <summary>
        /// </summary>
        private List<ScrollSpeedFactorInfo> SelectedScrollSpeedFactors { get; } = new List<ScrollSpeedFactorInfo>();

        /// <summary>
        /// </summary>
        private List<ScrollSpeedFactorInfo> Clipboard { get; } = new List<ScrollSpeedFactorInfo>();

        public string SelectedScrollGroupId
        {
            get => Screen.SelectedScrollGroupId;
            set => Screen.SelectedScrollGroupId = value;
        }

        /// <summary>
        ///     When not null, <see cref="SelectedScrollGroupId"/> will be set to this value next
        /// </summary>
        /// <seealso cref="SelectTimingGroup"/>
        private string PendingSelectScrollGroupId { get; set; } = null!;

        /// <summary>
        ///     ImGui saves the last tab selection, so we add this to prevent selection cycling.
        /// </summary>
        private bool SelectionCooldown { get; set; }

        /// <summary>
        ///     Keep track of the last selected id since draw.
        ///     This is used to detect if the selected group has been changed
        ///     in EditScreen
        /// </summary>
        private string LastSelectedScrollGroupId { get; set; } = Qua.DefaultScrollGroupId;

        public ScrollGroup SelectedScrollGroup => Screen.SelectedScrollGroup;

        public Color TitleColor => PaulToulColorGenerator.ColorScheme[11];

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="screen"></param>
        public EditorScrollSpeedFactorPanel(EditScreen screen) : base(false, EditorImGuiOptions.GetOptions(), screen.ImGuiScale)
        {
            Screen = screen;
            Initialize();
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public void Initialize()
        {
            SelectedScrollSpeedFactors.Clear();

            var point = Screen.WorkingMap.GetScrollSpeedFactorAt(Screen.Track.Time);

            if (point != null)
            {
                SelectedScrollSpeedFactors.Add(point);

                if (point != SelectedScrollGroup.ScrollSpeedFactors.First())
                    NeedsToScrollToFirstSelectedSv = 0;
            }
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        protected override void RenderImguiLayout()
        {
            ImGui.SetNextWindowSizeConstraints(new Vector2(356, 0), new Vector2(600, float.MaxValue));
            ImGui.PushFont(Options.Fonts.First().Context);
            ((IColoredImGuiTitle)this).ImGuiPushTitleColors();
            var open = IsActive;
            ImGui.Begin(Name, ref open);

            DrawHeaderText();
            ImGui.Dummy(new Vector2(0, 10));

            DrawTabBar();

            DrawSelectCurrentSSFButton();
            ImGui.Dummy(new Vector2(0, 10));

            DrawAddButton();
            ImGui.SameLine();
            DrawRemoveButton();

            ImGui.Dummy(new Vector2(0, 10));

            if (SelectedScrollSpeedFactors.Count <= 1)
                DrawTimeTextbox();
            else
                DrawMoveOffsetByTextbox();

            ImGui.Dummy(new Vector2(0, 10));
            DrawMultiplierTextbox();

            var isHovered = ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();

            ImGui.Dummy(new Vector2(0, 10));
            DrawSelectedCountLabel();

            DrawTable();

            IsWindowHovered = IsWindowHovered || isHovered;

            ImGui.End();
            ((IColoredImGuiTitle)this).ImGuiPopTitleColors();
            IsActive = open;
        }

        private void DrawTabBar()
        {
            if (Screen.WorkingMap.TimingGroups == null)
                return;

            if (LastSelectedScrollGroupId != SelectedScrollGroupId)
                SelectionCooldown = true;

            PendingSelectScrollGroupId = SelectedScrollGroupId;
            if (ImGui.BeginTabBar("Groups", ImGuiTabBarFlags.FittingPolicyScroll))
            {
                foreach (var (id, timingGroup) in Screen.WorkingMap.TimingGroups)
                {
                    if (timingGroup is not ScrollGroup)
                        continue;

                    var flags = SelectedScrollGroupId == id
                        ? ImGuiTabItemFlags.SetSelected
                        : ImGuiTabItemFlags.None;

                    if (id is Qua.DefaultScrollGroupId or Qua.GlobalScrollGroupId)
                        flags |= ImGuiTabItemFlags.Leading;

                    if (ImGuiFix.BeginTabItem($"{id}##TabItem", ref Unsafe.NullRef<bool>(), flags))
                    {
                        if (PendingSelectScrollGroupId != id
                            && SelectedScrollGroupId != id
                            && !SelectionCooldown)
                            SelectTimingGroup(id);
                        ImGui.EndTabItem();
                    }
                }

                if (ImGui.TabItemButton("+##CreateGroup", ImGuiTabItemFlags.Trailing))
                {
                    var newGroupId = EditorPluginUtils.GenerateTimingGroupId();

                    var rgb = new byte[3];
                    Random.Shared.NextBytes(rgb);

                    Screen.ActionManager.CreateTimingGroup(newGroupId,
                        new ScrollGroup
                        {
                            InitialScrollVelocity = 1,
                            ScrollSpeedFactors =
                                new List<ScrollSpeedFactorInfo> { new() { Multiplier = 1, StartTime = 0 } },
                            ColorRgb = $"{rgb[0]},{rgb[1]},{rgb[2]}"
                        },
                        Screen.SelectedHitObjects.Value);
                    SelectTimingGroup(newGroupId);
                }

                ImGui.EndTabBar();
            }

            if (SelectionCooldown)
                SelectionCooldown = false;

            if (PendingSelectScrollGroupId != null && PendingSelectScrollGroupId != SelectedScrollGroupId)
            {
                SelectedScrollGroupId = PendingSelectScrollGroupId;
                PendingSelectScrollGroupId = null!;
                SelectionCooldown = true;
            }

            LastSelectedScrollGroupId = SelectedScrollGroupId;
        }

        public void SelectTimingGroup(string id)
        {
            SelectionCooldown = true;
            PendingSelectScrollGroupId = id;
            SelectedScrollSpeedFactors.Clear();
        }

        /// <summary>
        /// </summary>
        private void DrawHeaderText()
        {
            ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_ScrollSpeedFactorHelp"));
            ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1), LocalizationManager.Get("Screen_Editor_HelpLink"));
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.PushTextWrapPos(300);
                ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_ScrollSpeedFactorMultiplierHelp"));
                ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_ScrollPointInteractionHelp", LocalizationManager.Get("Screen_Editor_Ssf")));
                ImGui.PopTextWrapPos();
                ImGui.EndTooltip();
            }
            ImGui.SameLine();
            ShowDifferenceText();
        }

        private static void ShowDifferenceText()
        {
            ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1),
                LocalizationManager.Get("Screen_Editor_DifferenceFromSv"));
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.PushTextWrapPos(300);
                ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_SvVsSsfTooltip"));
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
                var currentPoint = SelectedScrollGroup.GetScrollSpeedFactorAt(Screen.Track.Time);
                var multiplier = currentPoint?.Multiplier ?? 1;

                SelectedScrollSpeedFactors.Clear();

                var ssf = new ScrollSpeedFactorInfo() { StartTime = (float)Screen.Track.Time, Multiplier = multiplier };

                Screen.ActionManager.PlaceScrollSpeedFactor(ssf, SelectedScrollGroup);
                SelectedScrollSpeedFactors.Add(ssf);
                NeedsToScrollToFirstSelectedSv = SelectedScrollGroup.ScrollSpeedFactors.IndexOf(ssf);
                ImGui.SetKeyboardFocusHere(3); // Focus third input after the button, which is the multiplier
            }
        }

        /// <summary>
        /// </summary>
        private void DrawRemoveButton()
        {
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_Remove")))
            {
                if (SelectedScrollSpeedFactors.Count == 0)
                    return;

                var lastPoint = SelectedScrollSpeedFactors.Last();

                Screen.ActionManager.RemoveScrollSpeedFactorBatch(new List<ScrollSpeedFactorInfo>(SelectedScrollSpeedFactors),
                    SelectedScrollGroup);

                var newPoint = SelectedScrollGroup.ScrollSpeedFactors.FindLast(x => x.StartTime <= lastPoint.StartTime);

                SelectedScrollSpeedFactors.Clear();

                if (newPoint != null)
                {
                    if (!SelectedScrollSpeedFactors.Contains(newPoint))
                        SelectedScrollSpeedFactors.Add(newPoint);
                    NeedsToScrollToFirstSelectedSv = SelectedScrollGroup.ScrollSpeedFactors.IndexOf(newPoint);
                }
                else if (SelectedScrollGroup.ScrollSpeedFactors.Count > 0)
                {
                    var point = SelectedScrollGroup.ScrollSpeedFactors.First();

                    if (!SelectedScrollSpeedFactors.Contains(point))
                        SelectedScrollSpeedFactors.Add(point);

                    NeedsToScrollToFirstSelectedSv = 0;
                }
            }
        }

        /// <summary>
        /// </summary>
        private void DrawSelectCurrentSSFButton()
        {
            if (ImGui.Button(LocalizationManager.Get("Screen_Editor_SelectCurrentScrollPoint", LocalizationManager.Get("Screen_Editor_Ssf"))))
            {
                var currentPointIndex = SelectedScrollGroup.ScrollSpeedFactors.IndexAtTime((float)Screen.Track.Time);
                if (currentPointIndex >= 0)
                {
                    var currentPoint = SelectedScrollGroup.ScrollSpeedFactors[currentPointIndex];
                    NeedsToScrollToLastSelectedSv = currentPointIndex;

                    var newSelection = new List<ScrollSpeedFactorInfo>() { currentPoint };

                    if (KeyboardManager.IsCtrlDown() || KeyboardManager.IsShiftDown())
                        newSelection.AddRange(SelectedScrollSpeedFactors);

                    if (KeyboardManager.IsShiftDown() && SelectedScrollSpeedFactors.Count > 0)
                    {
                        var sorted = SelectedScrollSpeedFactors.OrderBy(x => x.StartTime);
                        var min = sorted.First().StartTime;
                        var max = sorted.Last().StartTime;
                        if (currentPoint.StartTime < min)
                        {
                            var ssfsInRange = SelectedScrollGroup.ScrollSpeedFactors
                                .Where(v => v.StartTime >= currentPoint.StartTime && v.StartTime <= min);
                            newSelection.AddRange(ssfsInRange);
                        }
                        else if (currentPoint.StartTime > max)
                        {
                            var ssfsInRange = SelectedScrollGroup.ScrollSpeedFactors
                                .Where(v => v.StartTime >= max && v.StartTime <= currentPoint.StartTime);
                            newSelection.AddRange(ssfsInRange);
                        }
                    }

                    SelectedScrollSpeedFactors.Clear();
                    SelectedScrollSpeedFactors.AddRange(newSelection.Distinct());
                }
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.PushTextWrapPos(ImGui.GetFontSize() * 25);
                ImGui.Text(LocalizationManager.Get("Screen_Editor_SelectCurrentScrollPointTooltip", LocalizationManager.Get("Screen_Editor_Ssf")));
                ImGui.PopTextWrapPos();
                ImGui.EndTooltip();
            }
        }

        /// <summary>
        /// </summary>
        private void DrawTimeTextbox()
        {
            var time = 0f;
            var format = "";

            const float minTime = -100_000;

            if (SelectedScrollSpeedFactors.Count == 1)
            {
                var point = SelectedScrollSpeedFactors.First();

                time = point.StartTime;
                format = $"{time}";
            }

            ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_Time"));

            if (ImGui.InputFloat("##Time", ref time, 1, 0.1f, format,
                    ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll | ImGuiInputTextFlags.CharsDecimal))
            {
                var ssf = SelectedScrollSpeedFactors.First();

                Screen.ActionManager.ChangeScrollSpeedFactorOffsetBatch(new List<ScrollSpeedFactorInfo> { ssf },
                    Math.Max(time - ssf.StartTime, minTime));
            }
        }

        /// <summary>
        /// </summary>
        private void DrawMoveOffsetByTextbox()
        {
            var time = 0f;
            var format = "";

            ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_MoveTimesBy"));

            if (ImGui.InputFloat("##MoveTimesBy", ref time, 1, 0.1f, format, ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.CharsDecimal))
                Screen.ActionManager.ChangeScrollSpeedFactorOffsetBatch(
                    new List<ScrollSpeedFactorInfo>(SelectedScrollSpeedFactors), time);
        }

        /// <summary>
        /// </summary>
        private void DrawMultiplierTextbox()
        {
            var multiplier = 0f;
            var format = "";

            const float maxSsf = 1000;

            if (SelectedScrollSpeedFactors.Count == 1)
            {
                var point = SelectedScrollSpeedFactors.First();

                multiplier = point.Multiplier;
                format = $"{multiplier}";
            }
            // All points are the same bpm
            else if (SelectedScrollSpeedFactors.Count > 1 &&
                     SelectedScrollSpeedFactors.All(x => x.Multiplier == SelectedScrollSpeedFactors.First().Multiplier))
            {
                multiplier = SelectedScrollSpeedFactors.First().Multiplier;
                format = $"{multiplier}";
            }

            ImGui.TextWrapped(LocalizationManager.Get("Screen_Editor_Multiplier"));

            if (ImGui.InputFloat("##Multiplier", ref multiplier, 1, 0.1f, format,
                    ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll | ImGuiInputTextFlags.CharsDecimal))
                Screen.ActionManager.ChangeScrollSpeedFactorMultiplierBatch(
                    new List<ScrollSpeedFactorInfo>(SelectedScrollSpeedFactors), Math.Clamp(multiplier, -maxSsf, maxSsf));
        }

        /// <summary>
        /// </summary>
        private void DrawSelectedCountLabel()
        {
            var count = SelectedScrollSpeedFactors.Count;
            var labelText = count > 1
                ? LocalizationManager.Get("Screen_Editor_ScrollSpeedFactorsSelected", count)
                : "";
            ImGui.Text(labelText);
        }

        /// <summary>
        /// </summary>
        private unsafe void DrawTable()
        {
            if (!ImGui.BeginTable("##SSFTable", 2, ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchSame))
            {
                IsWindowHovered = ImGui.IsWindowHovered() || ImGui.IsAnyItemFocused();
                return;
            }

            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Time"));
            ImGui.TableSetupColumn(LocalizationManager.Get("Screen_Editor_Multiplier"));
            ImGui.TableHeadersRow();
            if ((NeedsToScrollToFirstSelectedSv.HasValue || NeedsToScrollToLastSelectedSv.HasValue) &&
                SelectedScrollSpeedFactors.Count != 0 &&
                Screen.WorkingMap.TimingPoints.Count == 0)
            {
                ImGui.SetScrollHereY(-0.025f);
                NeedsToScrollToFirstSelectedSv = null;
                NeedsToScrollToLastSelectedSv = null;
            }

            var clipperRaw = new ImGuiListClipper();
            var clipper = new ImGuiListClipperPtr(&clipperRaw);
            clipper.Begin(SelectedScrollGroup.ScrollSpeedFactors.Count);

            if (NeedsToScrollToLastSelectedSv.HasValue)
            {
                clipper.IncludeItemByIndex(NeedsToScrollToLastSelectedSv.Value);
            }

            if (NeedsToScrollToFirstSelectedSv.HasValue)
            {
                clipper.IncludeItemByIndex(NeedsToScrollToFirstSelectedSv.Value);
            }

            while (clipper.Step())
            {
                for (var i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    // https://github.com/ocornut/imgui/blob/master/docs/FAQ.md#q-why-is-my-widget-not-reacting-when-i-click-on-it
                    // allows all SSFs with same truncated time to be selected, instead of just the first in list
                    ImGui.PushID(i);

                    var ssf = SelectedScrollGroup.ScrollSpeedFactors[i];

                    var isSelected = SelectedScrollSpeedFactors.Contains(ssf);

                    if (!isSelected)
                        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(100, 100, 100, 0));

                    if (SelectedScrollSpeedFactors.Count != 0)
                    {
                        // Last selected takes precedence over first selected, since it's initiated via a button press
                        if (NeedsToScrollToLastSelectedSv.HasValue &&
                            SelectedScrollSpeedFactors[^1] == ssf &&
                            !NeedsToScrollToFirstSelectedSv.HasValue)
                        {
                            ImGui.SetScrollHereY(-0.025f);
                            NeedsToScrollToLastSelectedSv = null;
                        }
                        else if (NeedsToScrollToFirstSelectedSv.HasValue && SelectedScrollSpeedFactors[0] == ssf)
                        {
                            ImGui.SetScrollHereY(-0.025f);
                            NeedsToScrollToFirstSelectedSv = null;
                        }
                    }

                    string hour = "";
                    if (Screen.Track.Length >= 1000 * 60 * 60)
                    {
                        hour = @"h\:";
                    }
                    if (ImGui.Button(TimeSpan.FromMilliseconds(ssf.StartTime).ToString(hour + @"mm\:ss\.fff")))
                    {
                        // User holds down control, so add/remove it from the currently list of selected points
                        if (KeyboardManager.IsCtrlDown())
                        {
                            if (isSelected)
                                SelectedScrollSpeedFactors.Remove(ssf);
                            else if (!SelectedScrollSpeedFactors.Contains(ssf))
                                SelectedScrollSpeedFactors.Add(ssf);
                        }
                        // User holds down shift, so range select if the clicked element is outside of the bounds of the currently selected points
                        else if (KeyboardManager.CurrentState.IsKeyDown(Keys.LeftShift) ||
                                 KeyboardManager.CurrentState.IsKeyDown(Keys.RightShift))
                        {
                            var min = SelectedScrollSpeedFactors.MinBy(s => s.StartTime)!.StartTime;
                            var max = SelectedScrollSpeedFactors.MaxBy(s => s.StartTime)!.StartTime;

                            if (ssf.StartTime < min)
                            {
                                var ssfsInRange = SelectedScrollGroup.ScrollSpeedFactors
                                    .Where(v => v.StartTime >= ssf.StartTime && v.StartTime < min);

                                SelectedScrollSpeedFactors.AddRange(ssfsInRange);
                            }
                            else if (ssf.StartTime > max)
                            {
                                var ssfsInRange = SelectedScrollGroup.ScrollSpeedFactors
                                    .Where(v => v.StartTime > max && v.StartTime <= ssf.StartTime);

                                SelectedScrollSpeedFactors.AddRange(ssfsInRange);
                            }
                        }
                        else
                        {
                            if (isSelected)
                                Screen.Track.Seek(ssf.StartTime);

                            SelectedScrollSpeedFactors.Clear();
                            SelectedScrollSpeedFactors.Add(ssf);
                        }
                    }

                    if (!isSelected)
                        ImGui.PopStyleColor();

                    ImGui.TableNextColumn();
                    ImGui.TextWrapped($"{ssf.Multiplier:0.00}x");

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

        private void HandleInput()
        {
            if (!IsWindowHovered)
                return;

            if (KeyboardManager.IsCtrlDown())
            {
                // Select all
                if (KeyboardManager.IsUniqueKeyPress(Keys.A))
                {
                    SelectedScrollSpeedFactors.Clear();
                    SelectedScrollSpeedFactors.AddRange(SelectedScrollGroup.ScrollSpeedFactors);
                }
                // Deselect
                else if (KeyboardManager.IsUniqueKeyPress(Keys.D))
                {
                    SelectedScrollSpeedFactors.Clear();
                }
            }

            if (KeyboardManager.IsUniqueKeyPress(Keys.Delete))
            {
                if (SelectedScrollSpeedFactors.Count != 0)
                {
                    Screen.ActionManager.RemoveScrollSpeedFactorBatch(
                        new List<ScrollSpeedFactorInfo>(SelectedScrollSpeedFactors), SelectedScrollGroup);
                    SelectedScrollSpeedFactors.Clear();
                }
            }

            if (KeyboardManager.IsUniqueKeyPress(Keys.X))
                CutClipboard();

            if (KeyboardManager.IsUniqueKeyPress(Keys.C))
                CopyToClipboard();

            if (KeyboardManager.IsUniqueKeyPress(Keys.V))
                PasteClipboard();
        }

        /// <summary>
        /// </summary>
        private void CutClipboard()
        {
            Clipboard.Clear();
            Clipboard.AddRange(SelectedScrollSpeedFactors);
            Screen.ActionManager.RemoveScrollSpeedFactorBatch(new List<ScrollSpeedFactorInfo>(SelectedScrollSpeedFactors),
                SelectedScrollGroup);
            SelectedScrollSpeedFactors.Clear();
        }

        /// <summary>
        /// </summary>
        private void CopyToClipboard()
        {
            Clipboard.Clear();

            if (SelectedScrollSpeedFactors.Count != 0)
                Clipboard.AddRange(SelectedScrollSpeedFactors);
        }

        /// <summary>
        /// </summary>
        private void PasteClipboard()
        {
            if (Clipboard.Count == 0)
                return;

            var clonedObjects = new List<ScrollSpeedFactorInfo>();

            var pasteTime = Clipboard.Select(x => x.StartTime).Min();
            var difference = (int)Math.Round(Screen.Track.Time - pasteTime, MidpointRounding.AwayFromZero);

            foreach (var obj in Clipboard)
            {
                var point = new ScrollSpeedFactorInfo()
                {
                    StartTime = obj.StartTime + difference,
                    Multiplier = obj.Multiplier
                };

                clonedObjects.Add(point);
            }

            clonedObjects = clonedObjects.OrderBy(x => x.StartTime).ToList();

            Screen.ActionManager.PlaceScrollSpeedFactorBatch(clonedObjects, SelectedScrollGroup);
            SelectedScrollSpeedFactors.Clear();
            SelectedScrollSpeedFactors.AddRange(clonedObjects);
            NeedsToScrollToFirstSelectedSv = SelectedScrollGroup.ScrollSpeedFactors.IndexOf(clonedObjects[0]);
        }
    }
}
