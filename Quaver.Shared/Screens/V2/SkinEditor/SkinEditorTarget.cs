using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.V2.SkinEditor
{
    internal sealed class SkinEditorSurface
    {
        public string Id { get; }

        public string Label { get; }

        public SkinEditorSurface(string id, string label)
        {
            Id = id;
            Label = label;
        }
    }

    internal sealed class SkinEditorRows<T> where T : class
    {
        private readonly string parent;
        private readonly Func<T> hovered;
        private readonly Func<T> visible;
        private readonly Action reveal;

        public SkinEditorRows(string parent, Func<T> hovered, Func<T> visible, Action reveal = null!)
        {
            this.parent = parent;
            this.hovered = hovered;
            this.visible = visible;
            this.reveal = reveal;
        }

        public SkinEditorTarget Part(string id, string label, Func<T, Drawable> part, params string[] paths) =>
            new SkinEditorTarget(id, label, paths)
            {
                ParentId = parent,
                PreviewHitTest = () => hovered() is T row ? part(row) : null!,
                SelectedSurface = () => visible() is T row ? part(row) : null!,
                RevealStep = reveal
            };
    }

    internal enum SkinEditorResizeAxis
    {
        Width,
        Scale
    }

    internal sealed class SkinEditorResizeBinding
    {
        public string PropertyPath { get; init; } = null!;

        public SkinEditorResizeAxis Axis { get; init; }

        public float MinValue { get; init; } = 1f;

        public float MaxValue { get; init; } = 4096f;

        public IReadOnlyList<SkinEditorProperty> Properties { get; init; } = null!;

        public Action<Drawable, float> ApplyLive { get; init; } = null!;
    }

    internal sealed class SkinEditorTarget
    {
        public string Id { get; }

        public string Label { get; }

        public string ParentId { get; set; } = null!;

        public bool UseCheckboxes { get; init; }

        public bool IsGroup { get; }

        public IReadOnlyList<string> ConfigPaths { get; }

        public IReadOnlyList<string> ExcludedConfigPaths { get; }

        public IReadOnlyList<Drawable> Drawables { get; }

        public Func<Drawable> PreviewHitTest { get; set; } = null!;

        public Func<Drawable> SelectedSurface { get; set; } = null!;

        public Action RevealStep { get; set; } = null!;

        /// <summary>
        ///     Optional dot-separated path to a <see cref="SkinV2PlacementConfig"/> controlling this target's anchor.
        /// </summary>
        public string PlacementPath { get; set; } = null!;

        /// <summary>
        ///     Optional container whose 9-point anchor positions this target attaches to.
        /// </summary>
        public Drawable AnchorContainer { get; set; } = null!;

        /// <summary>
        ///     Optional container used when comparing sibling draw layers (defaults to <see cref="AnchorContainer"/>).
        /// </summary>
        public Drawable LayerContainer { get; set; } = null!;

        /// <summary>
        ///     When true, this target is always kept above sibling elements and layer controls are hidden.
        /// </summary>
        public bool LockLayerToFront { get; set; }

        /// <summary>
        ///     When true, this target's placement is clamped so it stays fully inside its anchor container.
        /// </summary>
        public bool KeepWithinAnchorContainer { get; set; }

        /// <summary>
        ///     Optional layout-computed base offset added to the placement config for a given anchor.
        /// </summary>
        public Func<Alignment, Microsoft.Xna.Framework.Vector2> PlacementBaseOffset { get; set; } = null!;

        /// <summary>
        ///     Optional direct placement reference for dynamic targets (such as custom image elements).
        /// </summary>
        public SkinV2PlacementConfig PlacementOverride { get; set; } = null!;

        /// <summary>
        ///     Optional per-target inspector properties for dynamic targets not discovered from <see cref="SkinV2Config"/>.
        /// </summary>
        public IReadOnlyList<SkinEditorProperty> CustomProperties { get; set; } = null!;

        /// <summary>
        ///     Optional identifier indicating this target represents a removable custom element.
        /// </summary>
        public string CustomElementId { get; set; } = null!;

        /// <summary>
        ///     Optional resize binding enabling drag-to-resize handles when the editor layout is unlocked.
        /// </summary>
        public SkinEditorResizeBinding Resize { get; set; } = null!;

        private Action Selected { get; } = null!;

        public static SkinEditorTarget Group(string id, string label, string parentId = null!, Action reveal = null!) =>
            new SkinEditorTarget(id, label, parentId, reveal);

        private SkinEditorTarget(string id, string label, string parentId, Action reveal)
        {
            Id = id;
            Label = label;
            ParentId = parentId;
            ConfigPaths = Array.Empty<string>();
            ExcludedConfigPaths = Array.Empty<string>();
            Drawables = Array.Empty<Drawable>();
            Selected = reveal;
            IsGroup = true;
        }

        public SkinEditorTarget(string id, string label, string configPath, params Drawable[] drawables)
            : this(id, label, configPath, Array.Empty<string>(), drawables)
        {
        }

        public SkinEditorTarget(string id, string label, string configPath,
            IReadOnlyList<string> excludedConfigPaths, params Drawable[] drawables)
        {
            Id = id;
            Label = label;
            ConfigPaths = new[] { configPath };
            ExcludedConfigPaths = excludedConfigPaths ?? Array.Empty<string>();
            Drawables = drawables.Where(x => x != null).ToArray();
        }

        public SkinEditorTarget(string id, string label, string configPath, Action selected,
            params Drawable[] drawables) : this(id, label, configPath, drawables)
        {
            Selected = selected;
        }

        public SkinEditorTarget(string id, string label, IReadOnlyList<string> configPaths, params Drawable[] drawables) 
            : this(id, label, configPaths, Array.Empty<string>(), null!, drawables)
        {
        }

        public SkinEditorTarget(string id, string label, IReadOnlyList<string> configPaths, Action selected, params Drawable[] drawables)
            : this(id, label, configPaths, Array.Empty<string>(), selected, drawables)
        {
        }

        public SkinEditorTarget(string id, string label, IReadOnlyList<string> configPaths, IReadOnlyList<string> excludedConfigPaths, params Drawable[] drawables)
            : this(id, label, configPaths, excludedConfigPaths, null!, drawables)
        {
        }

        public SkinEditorTarget(string id, string label, IReadOnlyList<string> configPaths, IReadOnlyList<string> excludedConfigPaths, Action selected, params Drawable[] drawables)
            : this(id, label, configPaths?.FirstOrDefault() ?? throw new ArgumentException("At least one config path is required.", nameof(configPaths)), excludedConfigPaths, drawables)
        {
            ConfigPaths = configPaths.ToArray();
            Selected = selected;
        }

        public void Activate() => Selected?.Invoke();

        public bool IncludesConfigPath(string path) => ExcludedConfigPaths.All(excluded =>
            path != excluded && !path.StartsWith(excluded + ".", StringComparison.Ordinal));
    }

    internal interface ISkinV2EditorHost
    {
        string EditorGroupLabel { get; }

        Container PreviewRoot { get; }

        Container EditorRoot { get; }

        IReadOnlyList<SkinEditorTarget> EditorTargets { get; }

        void SetSkinEditorLayout(bool active);

        void ApplySkinEditorPreview(SkinV2Config config);

        void EnsureNavigation();
    }

    /// <summary>
    ///     Optional extension for a screen that can preview "multiple screens" at once (dialogs for example)
    /// </summary>
    internal interface ISkinV2MultiSurfaceEditorHost : ISkinV2EditorHost
    {
        IReadOnlyList<SkinEditorSurface> EditorSurfaces { get; }

        string ActiveEditorSurfaceId { get; }

        void SelectEditorSurface(string surfaceId, SkinV2Config config);
    }

    internal interface ISkinV2EditorTargetSelectionHost
    {
        void OnSkinEditorTargetSelected(string? targetId);
    }

    internal interface ISkinV2CustomElementsHost
    {
        Container CustomElementsContainer { get; }

        IList<SkinV2CustomImageConfig> GetCustomElements(SkinV2Config config);

        IReadOnlyList<(string Id, string Label, Drawable Drawable)> GetCustomAnchorTargets();

        void RefreshCustomElementPlacements();

        void RevealCustomAnchorTarget(string anchorId)
        {
        }
    }
}
