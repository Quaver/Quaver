using System;
using System.Collections.Generic;
using System.Linq;
using ImGuiNET;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.Edit;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics.ImGUI;
using Wobble.Managers;
using Wobble.Window;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector4 = System.Numerics.Vector4;

namespace Quaver.Shared.Screens.V2.SkinEditor
{
    internal sealed class SkinEditorGradientPicker : SpriteImGui
    {
        private const ImGuiColorEditFlags PickerFlags =
            ImGuiColorEditFlags.DisplayRGB |
            ImGuiColorEditFlags.DisplayHex |
            ImGuiColorEditFlags.InputRGB |
            ImGuiColorEditFlags.Uint8 |
            ImGuiColorEditFlags.AlphaBar |
            ImGuiColorEditFlags.AlphaPreviewHalf;

        private const float MinStopGap = 0.001f;
        private const float BarHeight = 32f;
        private const float TrackHeight = 22f;
        private const float MarkerRadius = 6f;

        private sealed class GradientStopItem
        {
            public float Position;
            public NumericsVector4 Color;
        }

        private readonly List<GradientStopItem> stops = new List<GradientStopItem>();
        private Action<List<SkinV2GradientStopConfig>> changed = null!;
        private Action? copy;
        private Action? paste;
        private bool canPaste;
        private string title = "Gradient";
        private int selectedIndex;
        private int draggingIndex = -1;
        private float dragGrabOffset;
        private bool dirty;
        private bool positionWindow;

        public bool IsOpen { get; private set; }

        public SkinEditorGradientPicker()
            : base(true, EditorImGuiOptions.GetOptions(),
                ConfigManager.EditorImGuiScalePercentage.Value / 100f)
        {
        }

        public void Open(string label, IEnumerable<SkinV2GradientStopConfig> initialStops,
            Action<List<SkinV2GradientStopConfig>> onChanged, Action onCopy, Action onPaste, bool hasGradient)
        {
            title = string.IsNullOrWhiteSpace(label) ? "Gradient" : label;
            stops.Clear();
            foreach (var stop in initialStops.OrderBy(x => x.Position))
            {
                var parsed = SkinV2Color.Parse(stop.Color);
                stops.Add(new GradientStopItem
                {
                    Position = Math.Clamp(stop.Position, 0f, 1f),
                    Color = new NumericsVector4(
                        parsed.R / 255f,
                        parsed.G / 255f,
                        parsed.B / 255f,
                        parsed.A / 255f)
                });
            }

            selectedIndex = 0;
            draggingIndex = -1;
            changed = onChanged;
            copy = onCopy;
            paste = onPaste;
            canPaste = hasGradient;
            dirty = false;
            positionWindow = true;
            IsOpen = stops.Count >= 2;
        }

        public void Close()
        {
            CommitPendingChanges();
            IsOpen = false;
            draggingIndex = -1;
            changed = null!;
            copy = null;
            paste = null;
        }

        protected override void RenderImguiLayout()
        {
            if (!IsOpen || stops.Count < 2)
                return;

            if (positionWindow)
            {
                ImGui.SetNextWindowPos(
                    new NumericsVector2(WindowManager.Width / 2f, WindowManager.Height / 2f),
                    ImGuiCond.Appearing, new NumericsVector2(0.5f, 0.5f));
                positionWindow = false;
            }

            var open = IsOpen;
            ImGui.SetNextWindowSizeConstraints(
                new NumericsVector2(340, 0),
                new NumericsVector2(float.MaxValue, float.MaxValue));
            var visible = ImGui.Begin(title + "###SkinEditorGradientPicker", ref open,
                ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings);
            var hovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.RootAndChildWindows);
            if (visible)
            {
                selectedIndex = Math.Clamp(selectedIndex, 0, stops.Count - 1);
                if (ImGui.Button("Copy gradient"))
                {
                    CommitPendingChanges();
                    copy?.Invoke();
                    canPaste = true;
                }

                ImGui.SameLine();
                ImGui.BeginDisabled(!canPaste);
                if (ImGui.Button("Paste gradient"))
                    paste?.Invoke();
                ImGui.EndDisabled();

                RenderGradientBar();
                RenderStopControls();
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();
                RenderColorPicker();

                if (dirty && !ImGui.IsMouseDown(ImGuiMouseButton.Left) && !ImGui.IsAnyItemActive())
                    CommitPendingChanges();
            }
            ImGui.End();

            if (!open || ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !hovered && !ImGui.IsAnyItemActive())
                Close();
        }

        private void RenderGradientBar()
        {
            var drawList = ImGui.GetWindowDrawList();
            var width = Math.Max(220f, ImGui.GetContentRegionAvail().X);
            var barStart = ImGui.GetCursorScreenPos();
            var barEnd = new NumericsVector2(barStart.X + width, barStart.Y + BarHeight);

            DrawCheckerboard(drawList, barStart, barEnd, 8f);
            DrawGradientSegments(drawList, barStart, width, BarHeight);
            drawList.AddRect(barStart, barEnd, ImGui.GetColorU32(ImGuiCol.Border), 0f, ImDrawFlags.None, 1f);

            ImGui.InvisibleButton("##GradientBar", new NumericsVector2(width, BarHeight));
            if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
            {
                var t = Math.Clamp((ImGui.GetMousePos().X - barStart.X) / width, 0f, 1f);
                TryAddStopAt(t);
            }

            var trackStart = new NumericsVector2(barStart.X, barEnd.Y);
            var trackEnd = new NumericsVector2(barStart.X + width, barEnd.Y + TrackHeight);
            ImGui.SetCursorScreenPos(trackStart);
            ImGui.InvisibleButton("##GradientTrack", new NumericsVector2(width, TrackHeight));
            var trackHovered = ImGui.IsItemHovered();
            var mousePos = ImGui.GetMousePos();

            if (trackHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                var hit = FindClosestStop(mousePos.X, barStart.X, width, 12f);
                if (hit >= 0)
                {
                    selectedIndex = hit;
                    draggingIndex = hit;
                    dragGrabOffset = mousePos.X - (barStart.X + stops[hit].Position * width);
                }
            }
            else if (trackHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right) && stops.Count > 2)
            {
                var hit = FindClosestStop(mousePos.X, barStart.X, width, 12f);
                if (hit >= 0)
                    RemoveStop(hit);
            }

            if (draggingIndex >= 0 && draggingIndex < stops.Count)
            {
                if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
                {
                    if (ImGui.IsMouseDragging(ImGuiMouseButton.Left))
                    {
                        var (minPos, maxPos, canEdit) = GetPositionBounds(draggingIndex);
                        if (canEdit)
                        {
                            var rawPos = (mousePos.X - dragGrabOffset - barStart.X) / width;
                            var clamped = ClampPosition(rawPos, minPos, maxPos);
                            if (Math.Abs(stops[draggingIndex].Position - clamped) > 0.00001f)
                            {
                                stops[draggingIndex].Position = clamped;
                                dirty = true;
                            }
                        }
                    }
                }
                else
                {
                    draggingIndex = -1;
                    CommitPendingChanges();
                }
            }

            for (var i = 0; i < stops.Count; i++)
                DrawStopMarker(drawList, barStart.X + stops[i].Position * width, barEnd.Y, i == selectedIndex, stops[i].Color);

            ImGui.SetCursorScreenPos(new NumericsVector2(barStart.X, trackEnd.Y + 4f));
        }

        private void RenderStopControls()
        {
            var selected = stops[selectedIndex];
            var (minPos, maxPos, canEdit) = GetPositionBounds(selectedIndex);
            var pos = selected.Position;
            var format = maxPos - minPos < 0.01f ? "%.4f" : "%.3f";
            ImGui.SetNextItemWidth(130f);
            if (!canEdit)
                ImGui.BeginDisabled();
            if (ImGui.SliderFloat("##StopPosition", ref pos, minPos, maxPos, format) && canEdit)
            {
                selected.Position = ClampPosition(pos, minPos, maxPos);
                dirty = true;
            }
            if (ImGui.IsItemDeactivatedAfterEdit())
                CommitPendingChanges();
            if (!canEdit)
                ImGui.EndDisabled();

            ImGui.SameLine();
            if (ImGui.Button(LocalizationManager.Get("SkinEditor_AddStop")))
                AddStopInLargestGap();

            ImGui.SameLine();
            var canRemove = stops.Count > 2;
            if (!canRemove)
                ImGui.BeginDisabled();
            if (ImGui.Button("−##RemoveStop") && canRemove)
                RemoveStop(selectedIndex);
            if (!canRemove)
                ImGui.EndDisabled();
        }

        private void RenderColorPicker()
        {
            var stop = stops[selectedIndex];
            var col = stop.Color;
            if (ImGui.ColorPicker4("##GradientStopColor", ref col, PickerFlags))
            {
                stop.Color = col;
                dirty = true;
            }

            if (ImGui.IsItemDeactivatedAfterEdit())
                CommitPendingChanges();
        }

        private void DrawGradientSegments(ImDrawListPtr drawList, NumericsVector2 start, float width, float height)
        {
            var firstX = start.X + stops[0].Position * width;
            var firstCol = ImGui.ColorConvertFloat4ToU32(stops[0].Color);
            if (firstX > start.X)
            {
                drawList.AddRectFilled(
                    start,
                    new NumericsVector2(firstX, start.Y + height),
                    firstCol);
            }

            for (var i = 0; i < stops.Count - 1; i++)
            {
                var leftX = start.X + stops[i].Position * width;
                var rightX = start.X + stops[i + 1].Position * width;
                var leftCol = ImGui.ColorConvertFloat4ToU32(stops[i].Color);
                var rightCol = ImGui.ColorConvertFloat4ToU32(stops[i + 1].Color);
                drawList.AddRectFilledMultiColor(
                    new NumericsVector2(leftX, start.Y),
                    new NumericsVector2(rightX, start.Y + height),
                    leftCol, rightCol, rightCol, leftCol);
            }

            var last = stops[stops.Count - 1];
            var lastX = start.X + last.Position * width;
            var lastCol = ImGui.ColorConvertFloat4ToU32(last.Color);
            if (lastX < start.X + width)
            {
                drawList.AddRectFilled(
                    new NumericsVector2(lastX, start.Y),
                    new NumericsVector2(start.X + width, start.Y + height),
                    lastCol);
            }
        }

        private static void DrawCheckerboard(ImDrawListPtr drawList, NumericsVector2 start,
            NumericsVector2 end, float cellSize)
        {
            var light = ImGui.ColorConvertFloat4ToU32(new NumericsVector4(0.32f, 0.32f, 0.32f, 1f));
            var dark = ImGui.ColorConvertFloat4ToU32(new NumericsVector4(0.20f, 0.20f, 0.20f, 1f));
            drawList.AddRectFilled(start, end, dark);

            for (var y = start.Y; y < end.Y; y += cellSize)
            {
                var row = (int) Math.Floor((y - start.Y) / cellSize);
                for (var x = start.X; x < end.X; x += cellSize)
                {
                    var col = (int) Math.Floor((x - start.X) / cellSize);
                    if ((row + col) % 2 != 0)
                        continue;

                    drawList.AddRectFilled(
                        new NumericsVector2(x, y),
                        new NumericsVector2(Math.Min(x + cellSize, end.X), Math.Min(y + cellSize, end.Y)),
                        light);
                }
            }
        }

        private static void DrawStopMarker(ImDrawListPtr drawList, float x, float topY,
            bool selected, NumericsVector4 color)
        {
            var opaque = new NumericsVector4(color.X, color.Y, color.Z, 1f);
            var fillCol = ImGui.ColorConvertFloat4ToU32(opaque);
            var outlineCol = ImGui.ColorConvertFloat4ToU32(selected
                ? new NumericsVector4(0.12f, 0.73f, 1f, 1f)
                : new NumericsVector4(0.85f, 0.88f, 0.92f, 0.9f));

            var tip = new NumericsVector2(x, topY + 1f);
            var left = new NumericsVector2(x - MarkerRadius, topY + 8f);
            var right = new NumericsVector2(x + MarkerRadius, topY + 8f);
            drawList.AddTriangleFilled(tip, left, right, outlineCol);

            var boxMin = new NumericsVector2(x - MarkerRadius, topY + 8f);
            var boxMax = new NumericsVector2(x + MarkerRadius, topY + 8f + MarkerRadius * 1.9f);
            drawList.AddRectFilled(boxMin, boxMax, fillCol, 2f);
            drawList.AddRect(boxMin, boxMax, outlineCol, 2f, ImDrawFlags.None, selected ? 2f : 1f);
        }

        private int FindClosestStop(float mouseX, float barStartX, float width, float maxDistance)
        {
            var bestIndex = -1;
            var bestDistance = maxDistance;
            for (var i = 0; i < stops.Count; i++)
            {
                var dist = Math.Abs(mouseX - (barStartX + stops[i].Position * width));
                if (dist <= bestDistance)
                {
                    bestDistance = dist;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private (float min, float max, bool canEdit) GetPositionBounds(int index)
        {
            var current = stops[index].Position;
            var left = index == 0 ? 0f : stops[index - 1].Position;
            var right = index == stops.Count - 1 ? 1f : stops[index + 1].Position;

            var minGap = Math.Min(MinStopGap, (current - left) * 0.5f);
            var maxGap = Math.Min(MinStopGap, (right - current) * 0.5f);
            var min = index == 0 ? 0f : left + Math.Max(0f, minGap);
            var max = index == stops.Count - 1 ? 1f : right - Math.Max(0f, maxGap);

            var canEdit = min < max &&
                          (index == 0 || min > left) &&
                          (index == stops.Count - 1 || max < right);
            return canEdit ? (min, max, true) : (current, current, false);
        }

        private static float ClampPosition(float rawPos, float minPos, float maxPos)
        {
            var clamped = Math.Clamp(rawPos, minPos, maxPos);
            return maxPos - minPos >= MinStopGap * 2f
                ? RoundPosition(clamped, minPos, maxPos)
                : clamped;
        }

        private void TryAddStopAt(float t)
        {
            var position = MathF.Round(Math.Clamp(t, 0f, 1f), 3);
            if (stops.Any(x => Math.Abs(x.Position - position) < MinStopGap * 2f))
                return;

            var color = SampleColor(position);
            var insertIndex = stops.FindIndex(x => x.Position > position);
            if (insertIndex < 0)
                insertIndex = stops.Count;

            stops.Insert(insertIndex, new GradientStopItem { Position = position, Color = color });
            selectedIndex = insertIndex;
            dirty = true;
            CommitPendingChanges();
        }

        private void AddStopInLargestGap()
        {
            var bestGap = -1f;
            var bestLeft = 0;
            for (var i = 0; i < stops.Count - 1; i++)
            {
                var gap = stops[i + 1].Position - stops[i].Position;
                if (gap > bestGap)
                {
                    bestGap = gap;
                    bestLeft = i;
                }
            }

            if (bestGap < MinStopGap * 2f)
                return;

            var position = (stops[bestLeft].Position + stops[bestLeft + 1].Position) / 2f;
            var (minPos, maxPos) = (stops[bestLeft].Position + MinStopGap, stops[bestLeft + 1].Position - MinStopGap);
            position = RoundPosition(position, minPos, maxPos);

            var newItem = new GradientStopItem
            {
                Position = position,
                Color = SampleColor(position)
            };
            stops.Insert(bestLeft + 1, newItem);
            selectedIndex = bestLeft + 1;
            dirty = true;
            CommitPendingChanges();
        }

        private void RemoveStop(int index)
        {
            if (stops.Count <= 2 || index < 0 || index >= stops.Count)
                return;

            stops.RemoveAt(index);
            selectedIndex = Math.Clamp(selectedIndex, 0, stops.Count - 1);
            draggingIndex = -1;
            dirty = true;
            CommitPendingChanges();
        }

        private NumericsVector4 SampleColor(float t)
        {
            if (t <= stops[0].Position)
                return stops[0].Color;

            for (var i = 0; i < stops.Count - 1; i++)
            {
                var left = stops[i];
                var right = stops[i + 1];
                if (t > right.Position)
                    continue;

                var span = right.Position - left.Position;
                var amount = span <= 0f ? 0f : (t - left.Position) / span;
                return NumericsVector4.Lerp(left.Color, right.Color, amount);
            }

            return stops[stops.Count - 1].Color;
        }

        private static float RoundPosition(float value, float min, float max) =>
            Math.Clamp(MathF.Round(value, 3), min, max);

        private void CommitPendingChanges()
        {
            if (!dirty)
                return;

            dirty = false;
            var result = stops
                .OrderBy(x => x.Position)
                .Select(x => new SkinV2GradientStopConfig(x.Position, ToHexAlpha(x.Color)))
                .ToList();
            changed?.Invoke(result);
        }

        private static string ToHexAlpha(NumericsVector4 value) =>
            SkinV2Color.ToHexAlpha(new Color(
                ToByte(value.X),
                ToByte(value.Y),
                ToByte(value.Z),
                ToByte(value.W)));

        private static byte ToByte(float value) =>
            (byte) Math.Round(Math.Clamp(value, 0f, 1f) * byte.MaxValue,
                MidpointRounding.AwayFromZero);
    }
}
