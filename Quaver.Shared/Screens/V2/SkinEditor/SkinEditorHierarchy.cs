using System;
using System.Collections.Generic;
using System.Linq;
using ImGuiNET;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Config;
using Quaver.Shared.Screens.Edit;
using Wobble.Graphics;
using Wobble.Graphics.ImGUI;
using Wobble.Input;
using Wobble.Window;
using NumericsVector2 = System.Numerics.Vector2;

namespace Quaver.Shared.Screens.V2.SkinEditor
{
    internal sealed class SkinEditorHierarchy : SpriteImGui
    {
        private sealed class Node
        {
            public string Label { get; }
            public string Path { get; }
            public string TargetId { get; }
            public List<Node> Children { get; } = new List<Node>();

            public Node(string label, string path, string targetId = null!)
            {
                Label = label;
                Path = path;
                TargetId = targetId;
            }
        }

        private readonly Action<string> selectTarget;
        private readonly Action<string> selectSurface;
        private readonly Node root = new Node(string.Empty, string.Empty);
        private readonly Dictionary<string, string> parents = new Dictionary<string, string>(StringComparer.Ordinal);
        private IReadOnlyList<SkinEditorSurface> surfaces = Array.Empty<SkinEditorSurface>();
        private string activeSurfaceId = null!;

        public bool IsOpen { get; private set; }

        public string SelectedTargetId { get; set; } = null!;

        public Rectangle WindowBounds { get; private set; }

        public bool IsPointerOverWindow => IsOpen &&
            (IsMouseHovered || WindowBounds.Contains(MouseManager.CurrentState.Position) ||
             IsMouseInputOwner && Mouse.GetState().LeftButton == ButtonState.Pressed);

        public SkinEditorHierarchy(Action<string> selectTarget, Action<string> selectSurface)
            : base(true, EditorImGuiOptions.GetOptions(), ConfigManager.EditorImGuiScalePercentage.Value / 100f)
        {
            this.selectTarget = selectTarget;
            this.selectSurface = selectSurface;
        }

        public void Open(IReadOnlyList<SkinEditorTarget> targets, IReadOnlyList<SkinEditorSurface> surfaces,
            string activeSurfaceId)
        {
            Refresh(targets);
            SetSurfaces(surfaces, activeSurfaceId);
            IsOpen = true;
        }

        public void SetSurfaces(IReadOnlyList<SkinEditorSurface> surfaces, string activeSurfaceId)
        {
            this.surfaces = surfaces;
            this.activeSurfaceId = activeSurfaceId;
        }

        public void Close()
        {
            IsOpen = false;
            WindowBounds = Rectangle.Empty;
        }

        public void Refresh(IReadOnlyList<SkinEditorTarget> targets)
        {
            root.Children.Clear();
            parents.Clear();
            var uniqueTargets = targets.GroupBy(target => target.Id, StringComparer.Ordinal)
                .Select(group => group.First()).ToArray();
            var nodes = new Dictionary<string, Node>(StringComparer.Ordinal);
            foreach (var target in uniqueTargets)
                nodes[target.Id] = new Node(target.Label, target.Id, target.IsGroup ? null! : target.Id);

            foreach (var target in uniqueTargets)
                parents[target.Id] = target.ParentId ?? FindDrawableParent(target, uniqueTargets);

            foreach (var target in uniqueTargets)
            {
                if (!nodes.TryGetValue(target.Id, out var node))
                    continue;

                var parentId = parents[target.Id];
                var cycle = false;
                for (var i = 0; i < uniqueTargets.Length && parentId != null; i++)
                {
                    if (parentId == target.Id)
                    {
                        cycle = true;
                        break;
                    }
                    parentId = parents.GetValueOrDefault(parentId);
                }

                if (!cycle && parents[target.Id] != null && nodes.TryGetValue(parents[target.Id], out var parent))
                    parent.Children.Add(node);
                else
                    root.Children.Add(node);
            }
        }

        public string GetParentId(string targetId) => parents.GetValueOrDefault(targetId)!;

        private static string FindDrawableParent(SkinEditorTarget target, IReadOnlyList<SkinEditorTarget> targets)
        {
            for (Drawable parent = target.Drawables.FirstOrDefault()?.Parent!; parent != null; parent = parent.Parent)
            {
                var match = targets.FirstOrDefault(candidate => candidate.Id != target.Id &&
                    candidate.Drawables.Any(drawable => ReferenceEquals(drawable, parent)));
                if (match != null)
                    return match.Id;
            }

            return null!;
        }

        protected override void RenderImguiLayout()
        {
            if (!IsOpen)
                return;

            var display = ImGui.GetIO().DisplaySize;
            ImGui.SetNextWindowPos(new NumericsVector2(12, 12), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSize(new NumericsVector2(310, Math.Max(160, Math.Min(620, display.Y - 24))), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSizeConstraints(new NumericsVector2(250, 160), new NumericsVector2(Math.Max(250, display.X - 24), Math.Max(160, display.Y - 24)));

            var open = IsOpen;
            var visible = ImGui.Begin("Components###SkinEditorHierarchy", ref open, ImGuiWindowFlags.NoCollapse);
            var position = ImGui.GetWindowPos();
            var size = ImGui.GetWindowSize();
            var scale = WindowManager.ScreenScale;
            WindowBounds = new Rectangle((int)(position.X / scale.X), (int)(position.Y / scale.Y),
                (int)Math.Ceiling(size.X / scale.X), (int)Math.Ceiling(size.Y / scale.Y));
            if (visible)
            {
                ImGui.TextWrapped("The hierarchy tree allows you to easily find components you want to edit. " +
                    "Click any item from this list to instantly select and view its option list.");
                ImGui.Separator();

                if (surfaces.Count > 1 && ImGui.BeginCombo("Screen", Array.Find(surfaces.ToArray(),
                        surface => surface.Id == activeSurfaceId)?.Label ?? surfaces[0].Label))
                {
                    foreach (var surface in surfaces)
                    {
                        if (ImGui.Selectable(surface.Label + "##" + surface.Id, surface.Id == activeSurfaceId))
                            selectSurface(surface.Id);
                    }
                    ImGui.EndCombo();
                }
                RenderNodes(root);
            }
            ImGui.End();

            if (!open)
                Close();
        }

        private void RenderNodes(Node parent)
        {
            foreach (var node in parent.Children)
            {
                var label = node.Label == parent.Label ? "Settings" : node.Label;
                if (node.Children.Count == 0 && node.TargetId != null)
                {
                    if (ImGui.Selectable($"{label}##{node.TargetId}", SelectedTargetId == node.TargetId))
                        selectTarget(node.TargetId);
                    continue;
                }

                var open = ImGui.TreeNodeEx($"{label}##{node.Path}",
                    ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.SpanAvailWidth |
                    (node.TargetId == SelectedTargetId ? ImGuiTreeNodeFlags.Selected : ImGuiTreeNodeFlags.None));
                
                if (node.TargetId != null && ImGui.IsItemClicked())
                    selectTarget(node.TargetId);
                
                if (!open)
                    continue;
                
                RenderNodes(node);
                ImGui.TreePop();
            }
        }
    }
}
