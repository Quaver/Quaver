using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Form;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Assets;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Form;
using Wobble.Graphics.UI.Navigation;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Platform;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.SkinEditor
{
    internal sealed class SkinEditorOverlay : Container
    {
        private static readonly Color PanelColor = new Color(18, 26, 37);
        private static readonly Color HeaderColor = new Color(24, 30, 37);
        private static readonly Color OptionRowColor = new Color(24, 29, 37);
        private static readonly Color FieldColor = new Color(32, 44, 58);
        private static readonly Color AccentColor = new Color(31, 187, 255);
        private static readonly Color MutedColor = new Color(160, 175, 193);
        private const double PreviewDebounceMilliseconds = 100;
        private const float InspectorHeight = 600;
        private const float InspectorRowWidth = SkinEditorController.RightPanelWidth - 20;
        private const float AssetHeight = 260;
        private static readonly HashSet<string> LocalizedPropertyNames = new HashSet<string>(
            new[]
            {
                "Type", "SolidColor", "Path", "Fit", "Stops", "AngleDegrees", "X", "Y",
                "RadialRadius", "Effect", "PrimaryColor", "SecondaryColor", "Primary", "Secondary",
                "Tertiary", "Image", "Color", "HoverColor", "AccentColor", "TextColor",
                "FallbackImage", "BackgroundColor", "ForegroundColor",
                "OfflineStatusColor", "Scale", "Width", "NavigationHeaderGap",
                "AnimationDurationMilliseconds", "HeaderColor", "ContentColor", "NotificationsIcon",
                "UsersIcon", "SongRequestsIcon", "HeaderHeight",
                "Padding", "Gap", "ButtonWidth", "ButtonHeight", "CornerRadius", "IconSize",
                "Font", "FontSize", "SelectedColor", "UnselectedColor", "ClearIcon", "ContentPadding",
                "ControlHeight", "ClearButtonWidth", "EmptyMessageFontSize", "ControlColor",
                "ControlHoverColor", "SelectedControlColor", "AccentTextColor", "SearchWidth",
                "FilterWidth", "SearchIconSize", "SearchIconInset", "FeedButtonWidth",
                "TwitchIcon", "AlertsButtonWidth", "TwitchButtonWidth", "ActionGap", "TwitchIconWidth",
                "TwitchIconHeight", "TwitchColor", "PositionOffsetX", "PositionOffsetY", "SlideFromLeft"
            }, StringComparer.Ordinal);

        private readonly ISkinV2EditorHost host;
        private readonly SkinEditorSession session;
        private readonly Func<bool> save;
        private readonly Action close;
        private readonly Action editMetadata;
        private readonly Action copyWorkshop;
        private readonly bool readOnly;
        private readonly SkinStoreV2Lease skin;
        private readonly HashSet<string> invalidPaths = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> invalidText =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Queue<SkinEditorAssetButton> thumbnailLoadQueue =
            new Queue<SkinEditorAssetButton>();
        private readonly ConcurrentQueue<SkinEditorAssetButton> thumbnailReadyQueue =
            new ConcurrentQueue<SkinEditorAssetButton>();
        private readonly Dictionary<int, SkinEditorAssetButton> assetButtons =
            new Dictionary<int, SkinEditorAssetButton>();
        private readonly SkinEditorColorPicker colorPicker = new SkinEditorColorPicker();
        private readonly Dictionary<string, object> copiedGradient = new();
        private readonly SkinEditorGradientPicker gradientPicker = new SkinEditorGradientPicker();
        private readonly List<Texture2D> inspectorTextures = new List<Texture2D>();
        private static readonly Regex PropertyWordBoundary =
            new Regex("(?<!^)([A-Z])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private Sprite editorPanel;
        private SpriteTextPlus instructions;
        private float CollapsedHeight => instructions.Y + instructions.Height + 10 + (readOnly ? 68 : 0);
        private Vector2? inspectorDragOffset;
        private Sprite assetPanel;
        private readonly SkinEditorHierarchy hierarchyWindow;
        private RoundedButton hierarchyInteractionBlocker;
        private RoundedButton assetCloseButton;
        private RoundedButton inspectorInteractionBlocker;
        private RoundedButton assetInteractionBlocker;
        private readonly Sprite[] selectionOutline = new Sprite[4];
        private Sprite selectionBadge;
        private SpriteTextPlus selectionSize;
        private Point lastSelectionSize;
        private readonly Sprite[] screenBorder = new Sprite[4];
        private Drawable selectedPreviewDrawable;
        private Container inspectorRoot;
        private Container inspectorViewport;
        private Container inspectorContent;
        private readonly DropdownGroup inspectorDropdowns = new();
        private readonly Container inspectorMenus = new();
        private bool IsOverInspectorMenu => inspectorDropdowns.ActiveDropdown?.EditorMenuSurface?.IsHovered() == true;
        private Sprite inspectorScrollbar;
        private readonly List<Drawable> inspectorDrawables = new List<Drawable>();
        private readonly List<SpriteTextPlus> inspectorErrorTexts = new List<SpriteTextPlus>();
        private IReadOnlyList<SkinEditorProperty> inspectorProperties = Array.Empty<SkinEditorProperty>();
        private ScrollContainer assetScroll;
        private Dropdown folderDropdown;
        private Textbox searchTextbox;
        private SkinEditorTextbox focusedAssetTextbox;
        private SpriteTextPlus assetBreadcrumb;
        private SpriteTextPlus assetStatus;
        private RoundedButton saveButton;
        private SkinEditorTarget selectedTarget;
        private string pendingRevealTargetId;
        private string unavailableRevealTargetId;
        private double revealWaitRemaining;
        private IReadOnlyList<SkinEditorAsset> assets;
        private SkinEditorAsset[] pendingAssetButtons = Array.Empty<SkinEditorAsset>();
        private int assetButtonColumns = 1;
        private int visibleAssetFirstIndex = -1;
        private int visibleAssetLastIndex = -1;
        private int thumbnailGeneration;
        private int thumbnailReadInFlight;
        private Task<IReadOnlyList<SkinEditorAsset>> assetScanTask;
        private CancellationTokenSource assetScanCancellation;
        private bool reloadTexturesAfterAssetScan;
        private List<string> folderValues = new List<string>();
        private string selectedFolder = string.Empty;
        private string search = string.Empty;
        private float lastWidth = -1;
        private float lastHeight = -1;
        private float inspectorOffset;
        private float inspectorAvailableHeight;
        private float inspectorViewportHeight;
        private float inspectorBaseContentHeight;
        private Container lastInspectorVisibilityContent;
        private float lastInspectorVisibilityOffset = float.NaN;
        private float lastInspectorVisibilityViewportHeight = float.NaN;
        private float lastInspectorVisibilityContentHeight = float.NaN;
        private bool? lastSaveEnabled;
        private bool previewPending;
        private double previewDelay;
        private bool? clickabilityBeforeColorPicker;
        private IReadOnlyList<SkinEditorSurface> editorSurfaces;

        internal bool PointerCaptured { get; private set; }

        public bool IsPointerOverControls =>
            (editorPanel.IsHovered() || IsOverInspectorMenu || hierarchyWindow?.IsPointerOverWindow == true ||
             assetPanel.Y < assetPanel.Height && assetPanel.IsHovered() ||
             session.FocusedAssetProperty != null && folderDropdown?.Opened == true &&
             folderDropdown.ItemContainer.IsHovered());

        public bool IsModalPickerOpen => colorPicker.IsOpen || gradientPicker.IsOpen;

        public bool IsTextInputFocused
        {
            get
            {
                if (session.FocusedAssetProperty != null && searchTextbox?.Focused == true)
                    return true;

                foreach (var drawable in inspectorDrawables)
                    if (drawable is SkinEditorTextbox textbox && textbox.Focused)
                        return true;

                return false;
            }
        }

        public SkinEditorOverlay(ISkinV2EditorHost host, SkinEditorSession session,
            Func<bool> save, Action close, Action editMetadata, Action copyWorkshop, bool readOnly)
        {
            this.host = host;
            this.session = session;
            this.save = save;
            this.close = close;
            this.editMetadata = editMetadata;
            this.copyWorkshop = copyWorkshop;
            this.readOnly = readOnly;
            editorSurfaces = GetEditorSurfaces();
            skin = SkinManager.AcquireV2();
            hierarchyWindow = new SkinEditorHierarchy(
                id => AddScheduledUpdate(() => SelectHierarchyTarget(id)),
                id => AddScheduledUpdate(() => SelectHierarchySurface(id)));
            Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            assets = Array.Empty<SkinEditorAsset>();
            BuildChrome();
            BeginAssetRefresh();
            SelectTarget(null);
            RefreshSaveState();
        }

        public override void Update(GameTime gameTime)
        {
            PointerCaptured = IsPointerOverControls || IsModalPickerOpen ||
                PointerCaptured && (MouseManager.PreviousState.LeftButton == ButtonState.Pressed ||
                                    MouseManager.PreviousState.RightButton == ButtonState.Pressed);
            UpdateColorPickerInputCapture();
            CompleteAssetRefresh();
            Resize();
            UpdateInspectorDrag();
            BuildNextAssetButtons();
            UpdateInspectorScrolling();
            if (hierarchyInteractionBlocker != null)
            {
                var bounds = hierarchyWindow.WindowBounds;
                hierarchyInteractionBlocker.Visible = hierarchyWindow.IsOpen && bounds.Width > 0 && bounds.Height > 0;
                if (hierarchyInteractionBlocker.Visible)
                {
                    hierarchyInteractionBlocker.Position = new ScalableVector2(bounds.X, bounds.Y);
                    hierarchyInteractionBlocker.Size = new ScalableVector2(bounds.Width, bounds.Height);
                }
            }
            var folderMenuOpen = folderDropdown?.Opened == true;
            if (folderDropdown?.ItemContainer != null)
            {
                folderDropdown.ItemContainer.InputEnabled = folderMenuOpen && folderDropdown.ItemContainer.IsHovered() && hierarchyWindow?.IsPointerOverWindow != true;
            }
            if (assetScroll != null)
                assetScroll.InputEnabled = !folderMenuOpen && session.FocusedAssetProperty != null && assetScroll.IsHovered() &&
                    hierarchyWindow?.IsPointerOverWindow != true;
            base.Update(gameTime);

            if (DialogManager.Dialogs.Count == 0 && !IsModalPickerOpen &&
                (MouseManager.IsUniqueClick(MouseButton.Left) || MouseManager.IsUniqueClick(MouseButton.Right)))
            {
                if (session.FocusedAssetProperty != null && !assetPanel.IsHovered() && !folderMenuOpen &&
                    (focusedAssetTextbox == null || focusedAssetTextbox.IsDisposed || !focusedAssetTextbox.Button.IsHovered()))
                    CloseAssetBrowser();
                
                SelectPreviewTarget();
            }

            if (previewPending)
            {
                previewDelay -= gameTime.ElapsedGameTime.TotalMilliseconds;
                if (previewDelay <= 0)
                {
                    previewPending = false;
                    ApplyPreview();
                }
            }

            LoadNextAssetThumbnail();
            if (pendingRevealTargetId != null)
            {
                selectedTarget = host.EditorTargets.FirstOrDefault(target => target.Id == pendingRevealTargetId) ?? selectedTarget;
                selectedTarget?.RevealStep?.Invoke();
                if (GetSelectedPreviewDrawable() != null)
                {
                    pendingRevealTargetId = null;
                    BuildInspector();
                }
                else if ((revealWaitRemaining -= gameTime.ElapsedGameTime.TotalMilliseconds) <= 0)
                {
                    unavailableRevealTargetId = pendingRevealTargetId;
                    pendingRevealTargetId = null;
                    BuildInspector();
                }
            }
            UpdateSelectionOutline();
            
            if (inspectorDragOffset.HasValue)
                PositionInspector();
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);
            hierarchyWindow?.Draw(gameTime);
            if (colorPicker.IsOpen)
                colorPicker.Draw(gameTime);
            if (gradientPicker.IsOpen)
                gradientPicker.Draw(gameTime);
        }

        public override void Destroy()
        {
            assetScanCancellation?.Cancel();
            assetScanCancellation?.Dispose();
            assetScanCancellation = null;
            assetScanTask = null;
            thumbnailGeneration++;
            Interlocked.Exchange(ref thumbnailReadInFlight, 0);
            thumbnailLoadQueue.Clear();
            while (thumbnailReadyQueue.TryDequeue(out _))
            {
            }
            RestoreButtonClickability();
            DisposeInspectorTextures();
            colorPicker.Destroy();
            gradientPicker.Destroy();
            hierarchyWindow?.Destroy();
            skin.Dispose();
            base.Destroy();
        }

        private void UpdateColorPickerInputCapture()
        {
            if (colorPicker.IsOpen || gradientPicker.IsOpen)
            {
                CaptureButtonClickability();
                return;
            }

            RestoreButtonClickability();
        }

        private void CaptureButtonClickability()
        {
            if (!clickabilityBeforeColorPicker.HasValue)
                clickabilityBeforeColorPicker =
                    Wobble.Graphics.UI.Buttons.Button.IsGloballyClickable;

            Wobble.Graphics.UI.Buttons.Button.IsGloballyClickable = false;
        }

        private void RestoreButtonClickability()
        {
            if (!clickabilityBeforeColorPicker.HasValue)
                return;

            Wobble.Graphics.UI.Buttons.Button.IsGloballyClickable =
                clickabilityBeforeColorPicker.Value;
            clickabilityBeforeColorPicker = null;
        }

        public void RefreshSaveState()
        {
            if (saveButton == null)
                return;

            var enabled = !readOnly && session.IsDirty && !session.HasInvalidInput;
            if (lastSaveEnabled == enabled)
                return;

            lastSaveEnabled = enabled;
            saveButton.IsClickable = enabled;
            saveButton.PerformHoverFade = saveButton.IsClickable;
            saveButton.Alpha = saveButton.IsClickable ? 1 : 0.45f;
        }

        private void BuildChrome()
        {
            editorPanel = CreatePanel(this);

            for (var i = 0; i < selectionOutline.Length; i++)
                selectionOutline[i] = new Sprite
                {
                    Parent = this,
                    Image = WobbleAssets.WhiteBox,
                    Tint = AccentColor,
                    Visible = false
                };

            selectionBadge = CreatePanel(this);
            selectionBadge.Visible = false;
            selectionSize = CreateHeader(selectionBadge, "", 6, 3, AccentColor, 14);

            for (var i = 0; i < screenBorder.Length; i++)
                screenBorder[i] = new Sprite
                {
                    Parent = this,
                    Image = WobbleAssets.WhiteBox,
                    Tint = new Color(255, 213, 74)
                };

            assetPanel = CreatePanel(this);
            inspectorMenus.Parent = this;
            inspectorRoot = new Container { Parent = editorPanel };
            BuildEditorChrome();
            BuildAssetBrowser();
            editorPanel.Position = new ScalableVector2((WindowManager.Width - editorPanel.Width) / 2,
                (WindowManager.Height - editorPanel.Height) / 2);
            
            Resize(true);
        }

        private void BuildEditorChrome()
        {
            editorPanel.Tint = new Color(39, 48, 56);
            new Sprite
            {
                Parent = editorPanel,
                Size = new ScalableVector2(SkinEditorController.RightPanelWidth, 54),
                Tint = HeaderColor
            };

            instructions = CreateHeader(editorPanel,
                "Interact with element on the screen to view their skinning options. " +
                "Use left click for interaction with a component, and right click to select a visible component.",
                10, 64, MutedColor, 13);
            instructions.MaxWidth = InspectorRowWidth;

            editorPanel.Size = new ScalableVector2(SkinEditorController.RightPanelWidth,
                Math.Min(CollapsedHeight, WindowManager.Height - 24));
            
            assetPanel.Alignment = Alignment.BotLeft;
            assetPanel.Size = new ScalableVector2(WindowManager.Width,
                Math.Max(1, Math.Min(AssetHeight, WindowManager.Height - 24)));
            assetPanel.Y = assetPanel.Height;

            inspectorInteractionBlocker = new RoundedButton((sender, args) => { })
            {
                Parent = editorPanel,
                Size = editorPanel.Size,
                Tint = Color.Transparent,
                Alpha = 0,
                PerformHoverFade = false,
                CornerRadius = 0
            };
            assetInteractionBlocker = new RoundedButton((sender, args) => { })
            {
                Parent = assetPanel,
                Size = assetPanel.Size,
                Tint = Color.Transparent,
                Alpha = 0,
                PerformHoverFade = false,
                CornerRadius = 0
            };

            CreateHeaderIcon(GlobalIcon.SelectAll, "Hierarchy", 10, ToggleHierarchy);
            saveButton = CreateButton(editorPanel, LocalizationManager.Get("SkinEditor_Save"),
                editorPanel.Width - 172, 10, 78, 34, () => save(), new Color(39, 176, 110));
            CreateHeader(editorPanel, LocalizationManager.Get("SkinEditor_Title"), 52, 16, size: 16)
                .TruncateWithEllipsis((int)saveButton.X - 60);
            CreateHeaderIcon(GlobalIcon.Edit, LocalizationManager.Get("SkinEditor_Metadata"), editorPanel.Width - 86, editMetadata, !readOnly);
            CreateHeaderIcon(GlobalIcon.Remove, LocalizationManager.Get("SkinEditor_Close"), editorPanel.Width - 44, close);

            assetBreadcrumb = CreateHeader(assetPanel, LocalizationManager.Get("SkinEditor_Assets"), 12, 12);
            assetCloseButton = CreateButton(assetPanel, LocalizationManager.Get("SkinEditor_Close"),
                Math.Max(0, assetPanel.Width - 94), 8, 82, 32, CloseAssetBrowser, FieldColor);
            hierarchyInteractionBlocker = new RoundedButton((sender, args) => { })
            {
                Parent = this,
                Tint = Color.Transparent,
                Alpha = 0,
                CornerRadius = 0,
                PerformHoverFade = false,
                Visible = false
            };
        }

        private void CreateHeaderIcon(GlobalIcon icon, string tooltip, float x, Action action, bool enabled = true)
        {
            var button = new RoundedButton((sender, args) => action())
            {
                Parent = editorPanel,
                Position = new ScalableVector2(x, 10),
                Size = new ScalableVector2(34, 34),
                Tint = icon == GlobalIcon.Remove ? new Color(249, 100, 93) : FieldColor,
                CornerRadius = 5,
                PerformHoverFade = false,
                SetChildrenAlpha = false,
                IsClickable = enabled
            };

            var region = GlobalIcons.Get(icon);
            if (icon == GlobalIcon.SelectAll)
            {
                // Repeat a checked line because the last line in SelectAll is a bullet.
                var source = region.SourceRectangle;
                var line = new TextureRegion(region.Texture, new Rectangle(source.X + 9, source.Y + 12, 28, 8));
                button.SetIcon(line, new Vector2(21, 6));
                button.Icon.SetChildrenAlpha = true;
                for (var y = -6; y <= 6; y += 12)
                {
                    new Sprite
                    {
                        Parent = button.Icon,
                        Region = line,
                        Size = button.Icon.Size,
                        Y = y
                    };
                }
            }
            else
                button.SetIcon(region, new Vector2(28, 28));

            button.Icon.Tint = Color.White;
            button.AddTooltip(new TooltipOptions(tooltip));
            if (!enabled)
            {
                button.Icon.Alpha = 0.45f;
                return;
            }

            button.Hovered += (sender, args) => button.Icon.Alpha = 0.75f;
            button.LeftHover += (sender, args) => button.Icon.Alpha = 1;
        }

        private void ToggleHierarchy()
        {
            if (hierarchyWindow.IsOpen)
                hierarchyWindow.Close();
            else
                hierarchyWindow.Open(host.EditorTargets, editorSurfaces, 
                    host is ISkinV2MultiSurfaceEditorHost multiSurfaceHost ? multiSurfaceHost.ActiveEditorSurfaceId : editorSurfaces[0].Id);
        }

        private void SelectHierarchyTarget(string targetId)
        {
            var target = GetEditableTargets().FirstOrDefault(candidate => candidate.Id == targetId);
            if (target == null)
                return;

            var ancestors = new List<SkinEditorTarget>();
            var parentId = hierarchyWindow.GetParentId(target.Id);
            while (parentId != null)
            {
                var parent = host.EditorTargets.FirstOrDefault(candidate => candidate.Id == parentId);
                if (parent == null || ancestors.Contains(parent))
                    break;
                
                ancestors.Add(parent);
                parentId = hierarchyWindow.GetParentId(parent.Id);
            }
            for (var i = ancestors.Count - 1; i >= 0; i--)
                ancestors[i].Activate();

            target.Activate();

            pendingRevealTargetId = targetId;
            unavailableRevealTargetId = null;
            revealWaitRemaining = 3000;
            SelectTarget(GetEditableTargets().FirstOrDefault(candidate => candidate.Id == targetId) ?? target, false);
        }

        private void SelectHierarchySurface(string surfaceId)
        {
            SelectSurface(editorSurfaces.FirstOrDefault(surface => surface.Id == surfaceId));
        }

        private IReadOnlyList<SkinEditorSurface> GetEditorSurfaces()
        {
            if (host is ISkinV2MultiSurfaceEditorHost multiSurfaceHost && multiSurfaceHost.EditorSurfaces.Count > 0)
                return multiSurfaceHost.EditorSurfaces;

            return new[] { new SkinEditorSurface("current", host.EditorGroupLabel) };
        }

        private void SelectSurface(SkinEditorSurface surface)
        {
            if (host is not ISkinV2MultiSurfaceEditorHost multiSurfaceHost || surface.Id == multiSurfaceHost.ActiveEditorSurfaceId)
                return;

            multiSurfaceHost.SelectEditorSurface(surface.Id, session.Working);
            SelectTarget(null, false);
            hierarchyWindow?.Refresh(host.EditorTargets);
            hierarchyWindow?.SetSurfaces(editorSurfaces, multiSurfaceHost.ActiveEditorSurfaceId);
        }

        private IReadOnlyList<SkinEditorTarget> GetEditableTargets() => host.EditorTargets
            .Where(x => GetTargetProperties(x).Count > 0)
            .ToArray();

        private IReadOnlyList<SkinEditorProperty> GetTargetProperties(SkinEditorTarget target) =>
            target.ConfigPaths.SelectMany(session.GetProperties)
                .Where(property => target.IncludesConfigPath(property.Path))
                .ToArray();

        private void SelectTarget(SkinEditorTarget target, bool activate = true)
        {
            inspectorDragOffset = null;
            if (target?.Id != pendingRevealTargetId)
            {
                pendingRevealTargetId = null;
                unavailableRevealTargetId = null;
            }
            if (selectedTarget?.Id != target?.Id)
                inspectorOffset = 0;

            selectedTarget = target;
            selectedPreviewDrawable = null;
            NotifyTargetSelected(activate);
            if (activate && target != null)
                selectedTarget = GetEditableTargets().FirstOrDefault(candidate => candidate.Id == target.Id) ?? target;
            CloseAssetBrowser();
            editorPanel.Height = Math.Min(target == null ? CollapsedHeight : InspectorHeight,
                WindowManager.Height - 24);
            inspectorInteractionBlocker.Size = editorPanel.Size;
            PositionInspector();
            BuildInspector();
            if (hierarchyWindow != null)
                hierarchyWindow.SelectedTargetId = selectedTarget?.Id;
        }

        private void CloseAssetBrowser()
        {
            if (session.FocusedAssetProperty != null)
            {
                assetPanel.ClearAnimations(AnimationProperty.Y);
                assetPanel.MoveToY((int) assetPanel.Height, Easing.OutCubic, skin.Config.Screens.Chat.Layout.AnimationDurationMilliseconds);
            }
            session.FocusedAssetProperty = null;
            if (focusedAssetTextbox != null && !focusedAssetTextbox.IsDisposed)
            {
                focusedAssetTextbox.Tint = OptionRowColor;
                focusedAssetTextbox.Focused = false;
            }
            focusedAssetTextbox = null;
            if (searchTextbox != null)
                searchTextbox.Focused = false;
            
            folderDropdown?.Close();
        }

        private void SelectPreviewTarget()
        {
            if (PointerCaptured || IsPointerOverControls)
                return;

            var dropdown = V2DropdownRegistry.ActiveDropdown;
            var overMenu = IsPreviewDrawableVisible(dropdown?.EditorMenuSurface) && dropdown.EditorMenuSurface.IsHovered();
            var targets = new Dictionary<Drawable, SkinEditorTarget>();
            Drawable customHit = null;
            foreach (var target in GetEditableTargets())
            {
                var drawables = target.PreviewHitTest == null
                    ? target.Drawables : new[] { target.PreviewHitTest() };

                foreach (var drawable in drawables)
                {
                    if (overMenu && drawable != dropdown.EditorMenuSurface && drawable != dropdown.EditorScrollbarSurface)
                        continue;

                    if (!IsPreviewDrawableVisible(drawable))
                        continue;

                    targets[drawable] = target;

                    // Pooled rows can draw their visuals in separate layers outside the row hierarchy.
                    if (target.PreviewHitTest != null && drawable.IsHovered() &&
                        (customHit == null || drawable.ScreenRectangle.Width * drawable.ScreenRectangle.Height <= customHit.ScreenRectangle.Width * customHit.ScreenRectangle.Height))
                        customHit = drawable;
                }
            }

            var hit = FindPreviewHit(overMenu ? dropdown.EditorMenuSurface : host.PreviewRoot, targets);
            while (hit != null && !targets.ContainsKey(hit))
                hit = hit.Parent;

            // A layered row's registered surface takes precedence over its enclosing list.
            if (customHit != null && (hit == null || IsAncestorOf(hit, customHit)))
                hit = customHit;

            if (hit == null)
                return;

            var targetHit = targets[hit];
            if (selectedTarget?.Id != targetHit.Id)
                SelectTarget(targetHit, false);
            else
                selectedTarget = targetHit;

            selectedPreviewDrawable = hit;
        }

        private static bool IsAncestorOf(Drawable ancestor, Drawable child)
        {
            for (var parent = child.Parent; parent != null; parent = parent.Parent)
                if (parent == ancestor)
                    return true;

            return false;
        }

        private static Drawable FindPreviewHit(Drawable root, Dictionary<Drawable, SkinEditorTarget> targets)
        {
            if (!root.Visible || root.IsDisposed)
                return null;

            var hovered = root.IsHovered();
            if (!hovered && root is ScrollContainer or HorizontalClippingContainer)
                return null;

            // Children draw in insertion order. Search front to back, ignoring empty layout layers
            for (var i = root.Children.Count - 1; i >= 0; i--)
            {
                var hit = FindPreviewHit(root.Children[i], targets);
                if (hit != null)
                    return hit;
            }

            return hovered && (targets.ContainsKey(root) || root is Sprite { Alpha: > 0, Tint.A: > 0 }) ? root : null;
        }

        private static bool IsPreviewDrawableVisible(Drawable drawable)
        {
            if (drawable == null || drawable.IsDisposed ||
                drawable.ScreenRectangle.Width <= 0 || drawable.ScreenRectangle.Height <= 0)
                return false;

            var rectangle = drawable.ScreenRectangle;
            if (rectangle.Right <= 0 || rectangle.Bottom <= 0 ||
                rectangle.Left >= WindowManager.Width || rectangle.Top >= WindowManager.Height)
                return false;

            for (var parent = drawable; parent != null; parent = parent.Parent)
            {
                if (!parent.Visible)
                    return false;
                
                if (parent is ScrollContainer scroll)
                {
                    var viewport = scroll.ScreenRectangle;
                    if (rectangle.Right <= viewport.Left || rectangle.Left >= viewport.Right ||
                        rectangle.Bottom <= viewport.Top || rectangle.Top >= viewport.Bottom)
                        return false;
                }
            }

            return true;
        }

        private void UpdateSelectionOutline()
        {
            var drawable = GetSelectedPreviewDrawable();

            selectionBadge.Visible = drawable != null;
            foreach (var edge in selectionOutline)
                edge.Visible = selectionBadge.Visible;

            if (drawable == null)
                return;

            var rectangle = drawable.ScreenRectangle;
            var left = Math.Max(0, rectangle.X);
            var top = Math.Max(0, rectangle.Y);
            var right = Math.Min(WindowManager.Width, rectangle.Right);
            var bottom = Math.Min(WindowManager.Height, rectangle.Bottom);
            var size = new Point((int)Math.Round(rectangle.Width), (int)Math.Round(rectangle.Height));
            if (size != lastSelectionSize)
            {
                lastSelectionSize = size;
                selectionSize.Text = $"{size.X} × {size.Y}";
                selectionBadge.Size = new ScalableVector2(selectionSize.Width + 12, selectionSize.Height + 6);
            }

            var x = MathHelper.Clamp((left + right - selectionBadge.Width) / 2, 0, Math.Max(0, WindowManager.Width - selectionBadge.Width));
            var y = top - selectionBadge.Height;
            if (y < 0)
                y = bottom + selectionBadge.Height <= WindowManager.Height ? bottom : top + 2;

            selectionBadge.Position = new ScalableVector2(x, y);

            selectionOutline[0].Position = new ScalableVector2(left, top);
            selectionOutline[0].Size = new ScalableVector2(right - left, 2);
            selectionOutline[1].Position = new ScalableVector2(left, bottom - 2);
            selectionOutline[1].Size = new ScalableVector2(right - left, 2);
            selectionOutline[2].Position = new ScalableVector2(left, top);
            selectionOutline[2].Size = new ScalableVector2(2, bottom - top);
            selectionOutline[3].Position = new ScalableVector2(right - 2, top);
            selectionOutline[3].Size = new ScalableVector2(2, bottom - top);
        }

        private Drawable GetSelectedPreviewDrawable()
        {
            if (selectedPreviewDrawable != null && IsPreviewDrawableVisible(selectedPreviewDrawable))
                return selectedPreviewDrawable;

            var surface = selectedTarget?.SelectedSurface?.Invoke();
            if (IsPreviewDrawableVisible(surface))
                return surface;

            return selectedTarget?.PreviewHitTest == null
                ? selectedTarget?.Drawables.FirstOrDefault(IsPreviewDrawableVisible) : null;
        }

        private void UpdateInspectorDrag()
        {
            var mouse = MouseManager.CurrentState;
            if (mouse.LeftButton == ButtonState.Released || IsModalPickerOpen || DialogManager.Dialogs.Count > 0)
            {
                inspectorDragOffset = null;
                return;
            }

            if (MouseManager.IsUniquePress(MouseButton.Left) && editorPanel.IsHovered() && !IsOverInspectorMenu &&
                !hierarchyWindow.IsPointerOverWindow && !assetPanel.IsHovered())
            {
                var offset = mouse.Position - new Vector2(editorPanel.X, editorPanel.Y);
                if (offset.Y < 54 && offset.X >= 44 && offset.X < saveButton.X)
                    inspectorDragOffset = offset;
            }
        }

        private void PositionInspector()
        {
            var position = inspectorDragOffset.HasValue
                ? MouseManager.CurrentState.Position - inspectorDragOffset.Value
                : new Vector2(editorPanel.X, editorPanel.Y);
            position.X = MathHelper.Clamp(position.X, 0, Math.Max(0, WindowManager.Width - editorPanel.Width));
            position.Y = MathHelper.Clamp(position.Y, 0, Math.Max(0, WindowManager.Height - editorPanel.Height));
            if (position.X != editorPanel.X || position.Y != editorPanel.Y)
                editorPanel.Position = new ScalableVector2(position.X, position.Y);
        }

        private void NotifyTargetSelected(bool activate = true)
        {
            if (activate)
                selectedTarget?.Activate();
            if (host is ISkinV2EditorTargetSelectionHost selectionHost)
                selectionHost.OnSkinEditorTargetSelected(selectedTarget?.Id);
        }

        private void BuildInspector()
        {
            focusedAssetTextbox = null;
            colorPicker.Close();
            gradientPicker.Close();
            DisposeInspectorTextures();
            inspectorRoot.Destroy();
            inspectorRoot = new Container { Parent = editorPanel };
            instructions.Visible = selectedTarget == null;
            var top = instructions.Y + (instructions.Visible ? instructions.Height + 10 : 0);
            if (readOnly)
            {
                CreateHeader(inspectorRoot, LocalizationManager.Get("SkinEditor_WorkshopReadOnly"),
                    10, top + 2, new Color(255, 190, 80), 12);
                CreateButton(inspectorRoot, LocalizationManager.Get("SkinEditor_CopyToLocal"),
                    10, top + 26, InspectorRowWidth, 34, copyWorkshop, AccentColor);
                top += 68;
            }

            var viewportHeight = Math.Max(1, editorPanel.Height - top - 10);
            inspectorDrawables.Clear();
            inspectorViewport = new InspectorViewport(this)
            {
                Parent = inspectorRoot,
                Size = new ScalableVector2(InspectorRowWidth + 8, viewportHeight),
                X = 6,
                Y = top
            };
            inspectorContent = new Container
            {
                Parent = inspectorViewport,
                X = 4,
                Size = new ScalableVector2(InspectorRowWidth, viewportHeight)
            };
            inspectorScrollbar = new Sprite
            {
                Parent = inspectorRoot,
                X = SkinEditorController.RightPanelWidth - 6,
                Y = top,
                Width = 3,
                Tint = AccentColor,
                Visible = false
            };

            var y = 4f;
            inspectorErrorTexts.Clear();
            inspectorProperties = Array.Empty<SkinEditorProperty>();
            if (selectedTarget == null)
            {
                FinalizeInspector(viewportHeight, 0);
                return;
            }

            AddInspectorText(selectedTarget.Label, y, Color.White, 16);
            y += 28;
            if (pendingRevealTargetId == selectedTarget.Id)
            {
                AddInspectorText("Showing component...", y, MutedColor, 13);
                y += 24;
            }
            else if (unavailableRevealTargetId == selectedTarget.Id)
            {
                AddInspectorText("No visible instance is available.", y, MutedColor, 13);
                y += 24;
            }
            var properties = GetTargetProperties(selectedTarget).Where(property => property.IsVisible(session.Working)).ToArray();
            inspectorProperties = properties;
            if (properties.Length == 0)
            {
                AddInspectorText(LocalizationManager.Get("SkinEditor_NoEditableProperties"), y, MutedColor);
                FinalizeInspector(viewportHeight, y + 24);
                return;
            }

            for (var i = 0; i < properties.Length;)
            {
                var group = properties[i].StyleGroup;
                if (group == null)
                {
                    y = AddInspectorProperty(properties[i++], y);
                    continue;
                }

                var background = new Sprite
                {
                    Parent = inspectorContent,
                    Image = WobbleAssets.WhiteBox,
                    Tint = new Color(32, 40, 48),
                    X = -4,
                    Y = y,
                    Width = InspectorRowWidth + 8
                };
                y += 6;
                while (i < properties.Length && properties[i].StyleGroup == group)
                    y = AddInspectorProperty(properties[i++], y);

                background.Height = inspectorDrawables[^1].Y + inspectorDrawables[^1].Height + 6 - background.Y;
                y = background.Y + background.Height;
                y += 10;
            }

            FinalizeInspector(viewportHeight, inspectorContent.Children.Max(child => child.Y + child.Height));
        }

        private void FinalizeInspector(float viewportHeight, float contentHeight)
        {
            inspectorAvailableHeight = viewportHeight;
            inspectorBaseContentHeight = contentHeight;
            RefreshInspectorErrors();
        }

        private void RefreshInspectorErrors()
        {
            if (inspectorContent == null)
                return;

            foreach (var errorText in inspectorErrorTexts.ToArray())
            {
                errorText.Destroy();
            }
            inspectorErrorTexts.Clear();

            foreach (var error in GetInspectorErrors())
            {
                var errorText = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterMedium), error, 11)
                {
                    Parent = inspectorRoot,
                    X = inspectorViewport.X + inspectorContent.X,
                    Tint = new Color(249, 100, 93)
                };
                errorText.MaxWidth = InspectorRowWidth;
                inspectorErrorTexts.Add(errorText);
            }

            var errorHeight = inspectorErrorTexts.Sum(x => x.Height) + Math.Max(0, inspectorErrorTexts.Count - 1) * 4;
            
            var errorGap = 8;
            inspectorViewportHeight = Math.Max(1, inspectorAvailableHeight - (inspectorErrorTexts.Count == 0 ? 0 : errorGap + errorHeight));
            inspectorViewport.Height = inspectorViewportHeight;
            inspectorContent.Height = Math.Max(inspectorViewportHeight, inspectorBaseContentHeight);

            var errorY = inspectorViewport.Y + inspectorViewportHeight + errorGap;
            foreach (var errorText in inspectorErrorTexts)
            {
                errorText.Y = errorY;
                errorY += errorText.Height + 4;
            }

            var maximum = Math.Max(0, inspectorContent.Height - inspectorViewportHeight);
            inspectorOffset = MathHelper.Clamp(inspectorOffset, 0, maximum);
            inspectorContent.Y = -inspectorOffset;
            lastInspectorVisibilityContent = null;
            UpdateInspectorVisibility();
        }

        private IEnumerable<string> GetInspectorErrors()
        {
            foreach (var property in selectedTarget == null ? inspectorProperties : GetTargetProperties(selectedTarget))
            {
                var hasError = property.IsGradientStops
                    ? invalidPaths.Any(x => x.StartsWith(property.Path + "[", StringComparison.Ordinal))
                    : invalidPaths.Contains(property.Path);
                if (hasError)
                    yield return $"{LocalizeProperty(property)}: {LocalizeValidationError(property)}";
            }
        }

        private void UpdateInspectorScrolling()
        {
            if (inspectorViewport == null || inspectorContent == null)
                return;

            if (inspectorViewport.IsHovered() && !IsOverInspectorMenu && hierarchyWindow?.IsPointerOverWindow != true)
            {
                if (MouseManager.IsScrollingUp(false))
                    inspectorOffset -= 48;
                else if (MouseManager.IsScrollingDown(false))
                    inspectorOffset += 48;
            }

            var maximum = Math.Max(0, inspectorContent.Height - inspectorViewport.Height);
            inspectorOffset = MathHelper.Clamp(inspectorOffset, 0, maximum);
            inspectorContent.Y = -inspectorOffset;

            inspectorScrollbar.Visible = maximum > 0;
            if (inspectorScrollbar.Visible)
            {
                inspectorScrollbar.Height = Math.Max(30,
                    inspectorViewport.Height * inspectorViewport.Height / inspectorContent.Height);
                inspectorScrollbar.Y = inspectorViewport.Y +
                                       inspectorOffset / maximum *
                                       (inspectorViewport.Height - inspectorScrollbar.Height);
            }

            UpdateInspectorVisibility();
        }

        private void UpdateInspectorVisibility()
        {
            if (inspectorViewport == null || inspectorContent == null)
                return;

            if (ReferenceEquals(lastInspectorVisibilityContent, inspectorContent) &&
                lastInspectorVisibilityOffset == inspectorContent.Y &&
                lastInspectorVisibilityViewportHeight == inspectorViewport.Height &&
                lastInspectorVisibilityContentHeight == inspectorContent.Height)
                return;

            lastInspectorVisibilityContent = inspectorContent;
            lastInspectorVisibilityOffset = inspectorContent.Y;
            lastInspectorVisibilityViewportHeight = inspectorViewport.Height;
            lastInspectorVisibilityContentHeight = inspectorContent.Height;

            foreach (var drawable in inspectorDrawables)
            {
                var top = drawable.Y + inspectorContent.Y;
                var visible = top < inspectorViewport.Height && top + drawable.Height > 0;
                drawable.Visible = visible;

                if (drawable is SkinEditorTextbox textbox)
                    textbox.Button.IsInteractionEnabled = visible && !readOnly;
                else if (drawable is V2Dropdown<object> dropdown)
                    dropdown.SetInteractionEnabled(visible && !readOnly);
                else if (drawable is CheckboxV2 checkbox)
                    checkbox.SetInteractionEnabled(visible && !readOnly);
                else if (drawable is ToggleV2 toggle)
                    toggle.IsClickable = visible && !readOnly;
                else if (drawable is Wobble.Graphics.UI.Buttons.Button button)
                    button.IsInteractionEnabled = visible;
            }
        }

        private void AddInspectorDrawable(Drawable drawable)
        {
            drawable.UpdateWhenInvisible = false;
            inspectorDrawables.Add(drawable);
        }

        private float AddInspectorProperty(SkinEditorProperty property, float y) =>
            property.IsGradientStops ? AddGradientStops(property, y) : AddProperty(property, y, !property.IsFill || !property.IsAssetPath);

        private float AddProperty(SkinEditorProperty property, float y, bool showLabel = true)
        {
            if (showLabel && property.IsFill)
            {
                var prefix = property.Path.Substring(0, property.Path.LastIndexOf('.') + 1);
                var mode = session.Properties.First(x => x.Path == prefix + "Mode");
                var selected = (NavigationBarBackgroundType)mode.GetValue(session.Working);
                var label = AddInspectorText(property.FillName, y + 4, MutedColor, 13);
                if (!property.AllowsImage(session.Defaults))
                    return AddProperty(property, y + 22, false);

                const float buttonWidth = 80;
                const float gap = 6;
                var x = InspectorRowWidth - 3 * buttonWidth - 2 * gap;
                label.TruncateWithEllipsis((int)x - 8);

                void AddMode(string name, NavigationBarBackgroundType type)
                {
                    var button = CreateInspectorButton(name, y, () =>
                    {
                        if (selected == type || !CommitValue(mode, type))
                            return;

                        CloseAssetBrowser();
                        BuildInspector();
                    }, buttonWidth, x);
                    button.Height = 24;
                    button.Tint = selected == type ? AccentColor : OptionRowColor;
                    button.IsClickable = !readOnly;
                    x += buttonWidth + gap;
                }

                AddMode("Color", NavigationBarBackgroundType.SolidColor);
                AddMode("Image", NavigationBarBackgroundType.Image);
                AddMode("Gradient", NavigationBarBackgroundType.Gradient);

                return selected == NavigationBarBackgroundType.SolidColor
                    ? AddProperty(property, y + 30, false)
                    : y + 30;
            }

            if (showLabel)
                AddInspectorText(LocalizeProperty(property), y, MutedColor, 13);
            var controlY = y + (showLabel ? 18 : 0);
            var value = property.GetValue(session.Working);

            if (property.ValueType == typeof(bool))
            {
                if (selectedTarget.UseCheckboxes)
                {
                    var checkbox = new CheckboxV2
                    {
                        Parent = inspectorContent,
                        Y = controlY + 8,
                        IsChecked = (bool)value
                    };
                    checkbox.SetInteractionEnabled(!readOnly);
                    checkbox.ValueEdited += (sender, args) => CommitValue(property, checkbox.IsChecked);
                    AddInspectorDrawable(checkbox);
                    CreateInspectorResetButton(controlY, () => ResetProperty(property));
                    return controlY + 42;
                }

                var bindable = new Bindable<bool>((bool) value);
                var toggle = new ToggleV2(bindable)
                {
                    TrackColor = OptionRowColor,
                    Parent = inspectorContent,
                    Y = controlY + 8,
                    IsClickable = !readOnly
                };
                bindable.ValueChanged += (sender, args) =>
                {
                    if (!readOnly)
                        CommitValue(property, args.Value);
                };
                AddInspectorDrawable(toggle);
                CreateInspectorResetButton(controlY, () => ResetProperty(property));
                return controlY + 42;
            }

            if (property.ValueType.IsEnum || property.IsFont)
            {
                var options = property.ValueType.IsEnum
                    ? Enum.GetValues(property.ValueType).Cast<object>()
                    : new[]
                    {
                        Fonts.InterRegular, Fonts.InterMedium, Fonts.InterSemiBold, Fonts.InterBold,
                        Fonts.InterLight, Fonts.InterHeavy, Fonts.InterBlack
                    };
                var entries = options.Select(option => new DropdownOption<object>(option, option switch
                {
                    SkinV2ImageRepetition.RepeatX => "Repeat-x",
                    SkinV2ImageRepetition.NoRepeat => "No-repeat",
                    _ => option.ToString()
                })).ToList();
                var selector = new V2Dropdown<object>(InspectorRowWidth - 44, new Bindable<object>(value), entries,
                    FontManager.GetWobbleFont(Fonts.InterSemiBold), new SkinV2DropdownConfig
                    {
                        Height = 36,
                        ItemHeight = 36,
                        FontSize = 14,
                        TriggerColor = "#181D25FF",
                        HoverColor = "#354451FF",
                        SelectedItemColor = "#6B83B2FF",
                        CornerRadius = 5
                    }, inspectorMenus)
                {
                    Parent = inspectorContent,
                    Group = inspectorDropdowns,
                    Y = controlY
                };
                selector.OptionSelected += (_, args) =>
                {
                    if (CommitValue(property, args.Option.Value))
                        BuildInspector();
                };
                AddInspectorDrawable(selector);
                CreateInspectorResetButton(controlY, () => ResetProperty(property));
                return controlY + 42;
            }

            var displayedValue = invalidText.TryGetValue(property.Path, out var invalidValue)
                ? invalidValue
                : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            RoundedButton swatch = null;
            var fieldWidth = property.IsAssetPath
                ? InspectorRowWidth - 142
                : InspectorRowWidth - 44;
            var textbox = new SkinEditorTextbox(
                new ScalableVector2(fieldWidth, 36),
                FontManager.GetWobbleFont(Fonts.InterMedium), 14,
                displayedValue,
                onApply: text =>
                {
                    CommitText(property, text);
                    if (swatch != null && !invalidPaths.Contains(property.Path))
                        SetColorSwatchValue(swatch, SkinV2Color.Parse(text));
                })
            {
                Parent = inspectorContent,
                Y = controlY,
                Tint = property.IsAssetPath && session.FocusedAssetProperty == property
                    ? AccentColor
                    : OptionRowColor
            };
            textbox.Button.IsInteractionEnabled = !readOnly;
            if (property.IsAssetPath)
            {
                if (session.FocusedAssetProperty == property)
                    focusedAssetTextbox = textbox;
                textbox.Button.Clicked += (sender, args) =>
                {
                    if (session.FocusedAssetProperty == null)
                    {
                        assetPanel.ClearAnimations(AnimationProperty.Y);
                        assetPanel.MoveToY(0, Easing.InCubic,
                            skin.Config.Screens.Chat.Layout.AnimationDurationMilliseconds);
                    }
                    session.FocusedAssetProperty = property;
                    focusedAssetTextbox = textbox;
                    textbox.Tint = AccentColor;
                    BuildAssetButtons();
                };
            }
            AddInspectorDrawable(textbox);

            if (property.IsColor)
            {
                swatch = CreateColorSwatch(textbox,
                    SkinV2Color.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)),
                    picked =>
                    {
                        textbox.SetAppliedText(picked);
                        CommitText(property, picked);
                        if (!invalidPaths.Contains(property.Path))
                            SetColorSwatchValue(swatch, SkinV2Color.Parse(picked));
                    }, property.Path != "Shared.Brand.AccentColor");
            }

            if (property.IsAssetPath)
            {
                var clear = CreateInspectorButton(LocalizationManager.Get("SkinEditor_Clear"), controlY, () =>
                {
                    session.FocusedAssetProperty = property;
                    CommitValue(property, string.Empty);
                    CloseAssetBrowser();
                    BuildInspector();
                    BuildAssetButtons();
                }, 90, fieldWidth + 8);
                clear.IsClickable = !readOnly;
            }

            CreateInspectorResetButton(controlY, () => ResetProperty(property));
            return controlY + 56;
        }

        private float AddGradientStops(SkinEditorProperty property, float y)
        {
            var label = GetGradientDisplayLabel(property);
            AddInspectorText(label, y, MutedColor, 13);
            var controlY = y + 18;
            var barWidth = InspectorRowWidth - 44;
            const int barHeight = 36;
            var innerWidth = Math.Max(2, (int) barWidth - 4);
            var innerHeight = barHeight - 4;

            var checker = CreateCheckerboardTexture(innerWidth, innerHeight, 8);
            inspectorTextures.Add(checker);

            Texture2D previewTexture = null;
            var stops = CurrentStops(property);
            previewTexture = CreateGradientPreviewTexture(stops, innerWidth, innerHeight);
            inspectorTextures.Add(previewTexture);

            Sprite previewSprite = null;
            var button = new RoundedButton((sender, args) =>
            {
                colorPicker.Close();
                CaptureButtonClickability();
                gradientPicker.Open(label, CurrentStops(property), edited =>
                {
                    if (!CommitValue(property, edited))
                        return;

                    ClearInvalidPrefix(property.Path + "[");
                    var updated = CreateGradientPreviewTexture(edited, innerWidth, innerHeight);
                    inspectorTextures.Add(updated);
                    if (previewTexture != null && !previewTexture.IsDisposed)
                    {
                        inspectorTextures.Remove(previewTexture);
                        previewTexture.Dispose();
                    }

                    previewTexture = updated;
                    previewSprite.Image = updated;
                }, () => CopyGradient(property), () => AddScheduledUpdate(() => PasteGradient(property)), copiedGradient.Count > 0);
            })
            {
                Parent = inspectorContent,
                Y = controlY,
                Size = new ScalableVector2(barWidth, barHeight),
                Tint = OptionRowColor,
                CornerRadius = 5,
                IsClickable = !readOnly
            };
            button.SetLabel(FontManager.GetWobbleFont(Fonts.InterMedium), "", 12, Color.Transparent);
            AddInspectorDrawable(button);

            new Sprite
            {
                Parent = button,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(innerWidth, innerHeight),
                Image = checker
            };

            previewSprite = new Sprite
            {
                Parent = button,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(innerWidth, innerHeight),
                Image = previewTexture
            };

            CreateInspectorResetButton(controlY, () => ResetProperty(property));
            return controlY + 52;
        }

        private void DisposeInspectorTextures()
        {
            foreach (var texture in inspectorTextures)
            {
                if (texture != null && !texture.IsDisposed)
                    texture.Dispose();
            }

            inspectorTextures.Clear();
        }

        private static string GetGradientDisplayLabel(SkinEditorProperty property)
        {
            if (property.Name == "Stops")
            {
                var parts = property.Path.Split('.');
                if (parts.Length >= 2)
                    return PropertyWordBoundary.Replace(parts[parts.Length - 2], " $1");
            }

            return LocalizeProperty(property);
        }

        private static Texture2D CreateGradientPreviewTexture(IReadOnlyList<SkinV2GradientStopConfig> stops,
            int width, int height)
        {
            var options = new NavigationBarGradientOptions
            {
                Type = NavigationBarGradientType.Linear,
                AngleDegrees = 0,
                Stops = stops.Select(stop => new NavigationBarGradientStop
                {
                    Position = stop.Position,
                    Color = SkinV2Color.Parse(stop.Color)
                }).ToArray()
            };

            var texture = GradientTexture.Create(options, Math.Max(2, width), Math.Max(1, height));
            if (texture != null)
                return texture;

            var fallback = new Texture2D(GameBase.Game.GraphicsDevice, 1, 1, false, SurfaceFormat.Color);
            fallback.SetData(new[] { Color.Transparent });
            return fallback;
        }

        private static Texture2D CreateCheckerboardTexture(int width, int height, int cellSize)
        {
            var texture = new Texture2D(GameBase.Game.GraphicsDevice, width, height, false, SurfaceFormat.Color);
            var data = new Color[width * height];
            var light = new Color(82, 82, 82);
            var dark = new Color(52, 52, 52);

            for (var py = 0; py < height; py++)
            {
                var row = py / cellSize;
                for (var px = 0; px < width; px++)
                    data[py * width + px] = (row + px / cellSize) % 2 == 0 ? light : dark;
            }

            texture.SetData(data);
            return texture;
        }

        private static List<SkinV2GradientStopConfig> CloneStops(
            IEnumerable<SkinV2GradientStopConfig> stops) =>
            stops.Select(x => new SkinV2GradientStopConfig(x.Position, x.Color)).ToList();

        private RoundedButton CreateColorSwatch(Drawable parent, Color value, Action<string> changed,
            bool allowAlpha = true)
        {
            RoundedButton swatch = null;
            swatch = new RoundedButton((sender, args) =>
            {
                gradientPicker.Close();
                CaptureButtonClickability();
                colorPicker.Open(swatch.Tint, picked =>
                {
                    SetColorSwatchValue(swatch, SkinV2Color.Parse(picked));
                    changed(picked);
                }, allowAlpha);
            })
            {
                Parent = parent,
                Alignment = Alignment.MidRight,
                X = -8,
                Size = new ScalableVector2(22, 22),
                Tint = value,
                CornerRadius = 4,
                IsClickable = !readOnly
            };
            swatch.SetIcon(GlobalIcons.Get(GlobalIcon.Edit), new Vector2(14, 14));
            SetColorSwatchValue(swatch, value);
            return swatch;
        }

        private static void SetColorSwatchValue(RoundedButton swatch, Color value)
        {
            swatch.Tint = value;

            var alpha = value.A / 255f;
            var red = value.R * alpha + OptionRowColor.R * (1 - alpha);
            var green = value.G * alpha + OptionRowColor.G * (1 - alpha);
            var blue = value.B * alpha + OptionRowColor.B * (1 - alpha);
            var luminance = red * 0.2126f + green * 0.7152f + blue * 0.0722f;
            swatch.Icon.Tint = luminance >= 150 ? Color.Black : Color.White;
        }

        private void CopyGradient(SkinEditorProperty stops)
        {
            copiedGradient.Clear();
            var path = stops.Path[..stops.Path.LastIndexOf('.')];
            foreach (var property in session.GetProperties(path))
                copiedGradient[property.Path[(path.Length + 1)..]] = property.IsGradientStops
                    ? CurrentStops(property) : property.GetValue(session.Working);
        }

        private void PasteGradient(SkinEditorProperty stops)
        {
            if (readOnly || copiedGradient.Count == 0)
                return;

            var path = stops.Path[..stops.Path.LastIndexOf('.')];
            foreach (var property in session.GetProperties(path))
            {
                if (!property.IsGradientStops && copiedGradient.TryGetValue(property.Path[(path.Length + 1)..], out var value))
                    property.TrySetValue(session.Working, value, out _);
            }

            var colors = (List<SkinV2GradientStopConfig>)copiedGradient["Stops"];
            if (CommitValue(stops, CloneStops(colors)))
            {
                ClearInvalidPrefix(path + ".");
                BuildInspector();
            }
        }

        private List<SkinV2GradientStopConfig> CurrentStops(SkinEditorProperty property) =>
            CloneStops((IEnumerable<SkinV2GradientStopConfig>) property.GetValue(session.Working));

        private void ResetProperty(SkinEditorProperty property)
        {
            if (readOnly)
                return;

            var defaultValue = property.GetValue(session.Defaults);
            if (property.IsGradientStops)
            {
                defaultValue = CloneStops(
                    (IEnumerable<SkinV2GradientStopConfig>) defaultValue);
            }

            ClearInvalidPrefix(property.Path);
            if (!CommitValue(property, defaultValue))
                return;

            BuildInspector();
            if (property.IsAssetPath)
                BuildAssetButtons();
        }

        private void CommitText(SkinEditorProperty property, string text)
        {
            if (readOnly)
                return;

            if (property.TrySetText(session.Working, text, out _))
            {
                invalidPaths.Remove(property.Path);
                invalidText.Remove(property.Path);
                session.RefreshDirtyState();
                QueuePreview();
            }
            else
            {
                invalidPaths.Add(property.Path);
                invalidText[property.Path] = text ?? string.Empty;
            }

            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            RefreshInspectorErrors();
        }

        private bool CommitValue(SkinEditorProperty property, object value)
        {
            if (readOnly || !property.TrySetValue(session.Working, value, out _))
                return false;

            invalidPaths.Remove(property.Path);
            invalidText.Remove(property.Path);
            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            QueuePreview();
            RefreshSaveState();
            RefreshInspectorErrors();
            return true;
        }

        private void CommitGradientValue(SkinEditorProperty property, object value, string inputPath,
            string rawText)
        {
            if (readOnly)
                return;

            if (!property.TrySetValue(session.Working, value, out _))
            {
                MarkInvalid(inputPath, rawText);
                return;
            }

            invalidPaths.Remove(inputPath);
            invalidText.Remove(inputPath);
            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            QueuePreview();
            RefreshSaveState();
            RefreshInspectorErrors();
        }

        private void MarkInvalid(string inputPath, string rawText)
        {
            invalidPaths.Add(inputPath);
            invalidText[inputPath] = rawText ?? string.Empty;
            session.HasInvalidInput = true;
            RefreshSaveState();
            RefreshInspectorErrors();
        }

        private void ClearInvalidPrefix(string prefix)
        {
            foreach (var path in invalidPaths.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
            {
                invalidPaths.Remove(path);
                invalidText.Remove(path);
            }

            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            RefreshInspectorErrors();
        }

        private void QueuePreview()
        {
            previewPending = true;
            previewDelay = PreviewDebounceMilliseconds;
        }

        private void ApplyPreview()
        {
            var selectedId = selectedTarget?.Id;
            host.ApplySkinEditorPreview(session.Working);
            var editableTargets = GetEditableTargets();
            selectedTarget = selectedId == null ? null : editableTargets.FirstOrDefault(x => x.Id == selectedId);
            selectedPreviewDrawable = null;
            NotifyTargetSelected(false);
            hierarchyWindow?.Refresh(host.EditorTargets);
            RefreshSaveState();
        }

        private void BuildAssetBrowser()
        {
            searchTextbox = new SkinEditorTextbox(new ScalableVector2(250, 34),
                FontManager.GetWobbleFont(Fonts.InterMedium), 14, string.Empty,
                LocalizationManager.Get("SkinEditor_SearchAssets"),
                onApply: text =>
                {
                    search = text ?? string.Empty;
                    BuildAssetButtons();
                })
            {
                Parent = assetPanel,
                X = 12,
                Y = 48,
                Tint = FieldColor
            };

            folderValues = new[] { string.Empty }.Concat(assets.Select(x => x.Folder)
                    .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                .ToList();
            var folderLabels = folderValues.Select(x => string.IsNullOrEmpty(x)
                ? LocalizationManager.Get("SkinEditor_AllFolders")
                : x).ToList();
            folderDropdown = new Dropdown(folderLabels, new ScalableVector2(260, 34), 13,
                AccentColor, 0, 230, 180)
            {
                Parent = assetPanel,
                X = 272,
                Y = 48
            };
            V2Scrollbar.Apply(folderDropdown.ItemContainer);
            folderDropdown.ItemSelected += (sender, args) =>
            {
                selectedFolder = folderValues[args.Index];
                RefreshAssetBreadcrumb();
                BuildAssetButtons();
            };

            CreateButton(assetPanel, LocalizationManager.Get("SkinEditor_Refresh"), 12, 92, 88, 34, () =>
            {
                BeginAssetRefresh(true);
            }, FieldColor);
            CreateButton(assetPanel, LocalizationManager.Get("SkinEditor_OpenFolder"), 108, 92, 120, 34,
                () => Utils.NativeUtils.OpenNatively(SkinManager.SkinV2.RootDirectory), FieldColor);
            assetStatus = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterMedium), string.Empty, 13)
            {
                Parent = assetPanel,
                X = 240,
                Y = 100,
                Tint = MutedColor,
                Visible = false
            };
            RefreshAssetBreadcrumb();
            BuildAssetButtons();
        }

        private void BeginAssetRefresh(bool reloadTextures = false)
        {
            assetScanCancellation?.Cancel();
            assetScanCancellation?.Dispose();
            assetScanCancellation = new CancellationTokenSource();
            reloadTexturesAfterAssetScan = reloadTextures;
            var token = assetScanCancellation.Token;
            var rootDirectory = SkinManager.SkinV2.RootDirectory;

            assetStatus.Text = LocalizationManager.Get("SkinEditor_LoadingAssets");
            assetStatus.Tint = MutedColor;
            assetStatus.Visible = true;
            assetScanTask = Task.Run(
                () => SkinEditorAssetCatalog.Scan(rootDirectory, token), token);
        }

        private void CompleteAssetRefresh()
        {
            if (assetScanTask == null || !assetScanTask.IsCompleted)
                return;

            var completedTask = assetScanTask;
            assetScanTask = null;
            var reloadTextures = reloadTexturesAfterAssetScan;
            reloadTexturesAfterAssetScan = false;
            try
            {
                assets = completedTask.GetAwaiter().GetResult();
                assetStatus.Visible = false;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                assets = Array.Empty<SkinEditorAsset>();
                assetStatus.Text = LocalizationManager.Get("SkinEditor_AssetScanFailed");
                assetStatus.Tint = new Color(249, 100, 93);
                assetStatus.Visible = true;
            }

            folderValues = new[] { string.Empty }.Concat(assets.Select(x => x.Folder)
                    .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                .ToList();
            folderDropdown.SetOptions(folderValues.Select(x => string.IsNullOrEmpty(x)
                ? LocalizationManager.Get("SkinEditor_AllFolders")
                : x).ToList());
            selectedFolder = string.Empty;
            RefreshAssetBreadcrumb();
            BuildAssetButtons();
            if (reloadTextures)
            {
                skin.InvalidateTextureCache();
                QueuePreview();
            }
        }

        private void RefreshAssetBreadcrumb()
        {
            if (assetBreadcrumb == null)
                return;

            assetBreadcrumb.Text = LocalizationManager.Get("SkinEditor_Assets");
        }

        private void BuildAssetButtons()
        {
            assetScroll?.Destroy();
            thumbnailGeneration++;
            Interlocked.Exchange(ref thumbnailReadInFlight, 0);
            thumbnailLoadQueue.Clear();
            while (thumbnailReadyQueue.TryDequeue(out _))
            {
            }
            assetButtons.Clear();
            visibleAssetFirstIndex = -1;
            visibleAssetLastIndex = -1;
            var width = Math.Max(1, assetPanel.Width - 24);
            var height = Math.Max(1, assetPanel.Height - 144);
            assetScroll = new ScrollContainer(new ScalableVector2(width, height), new ScalableVector2(width, height))
            {
                Parent = assetPanel,
                X = 12,
                Y = 132,
                InputEnabled = true,
                Tint = Color.Transparent
            };
            V2Scrollbar.Apply(assetScroll, thumbColor: AccentColor);

            pendingAssetButtons = assets.Where(x =>
                    (string.IsNullOrEmpty(selectedFolder) ||
                     string.Equals(x.Folder, selectedFolder, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrWhiteSpace(search) ||
                     x.RelativePath.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToArray();
            const float cellWidth = 122;
            const float cellHeight = 80;
            assetButtonColumns = Math.Max(1, (int) ((width - 8) / cellWidth));
            var rows = (int) Math.Ceiling(pendingAssetButtons.Length / (double) assetButtonColumns);
            assetScroll.ContentContainer.Height = Math.Max(height, rows * cellHeight);

            // Re-adding the same parent moves the dropdown to the end of Wobble's child list.
            // Its expanded item container must render and receive input above the asset viewport.
            if (folderDropdown != null)
                folderDropdown.Parent = assetPanel;
        }

        private void BuildNextAssetButtons()
        {
            if (session.FocusedAssetProperty == null)
                return;

            const float cellWidth = 122;
            const float cellHeight = 80;

            if (assetScroll == null)
                return;

            var scrollY = Math.Max(0, -assetScroll.ContentContainer.Y);
            var firstRow = Math.Max(0, (int) Math.Floor(scrollY / cellHeight) - 1);
            var rows = (int) Math.Ceiling(assetScroll.Height / cellHeight) + 2;
            var firstIndex = Math.Min(pendingAssetButtons.Length, firstRow * assetButtonColumns);
            var lastIndex = Math.Min(pendingAssetButtons.Length,
                (firstRow + rows) * assetButtonColumns);

            if (firstIndex == visibleAssetFirstIndex && lastIndex == visibleAssetLastIndex)
                return;

            foreach (var index in assetButtons.Keys
                         .Where(x => x < firstIndex || x >= lastIndex).ToArray())
            {
                assetButtons[index].Destroy();
                assetButtons.Remove(index);
            }

            for (var index = firstIndex; index < lastIndex; index++)
            {
                if (assetButtons.ContainsKey(index))
                    continue;

                var asset = pendingAssetButtons[index];
                var selected = session.FocusedAssetProperty != null &&
                               string.Equals(Convert.ToString(
                                       session.FocusedAssetProperty.GetValue(session.Working),
                                       CultureInfo.InvariantCulture),
                                   asset.RelativePath, StringComparison.OrdinalIgnoreCase);
                var button = new SkinEditorAssetButton(skin, assetScroll, asset, selected,
                    QueueAssetThumbnailLoad, () =>
                    {
                        if (readOnly || session.FocusedAssetProperty == null)
                            return;
                        if (CommitValue(session.FocusedAssetProperty, asset.RelativePath))
                        {
                            CloseAssetBrowser();
                            BuildInspector();
                            BuildAssetButtons();
                        }
                    })
                {
                    X = index % assetButtonColumns * cellWidth,
                    Y = index / assetButtonColumns * cellHeight
                };
                assetScroll.AddContainedDrawable(button);
                assetButtons[index] = button;
            }

            visibleAssetFirstIndex = firstIndex;
            visibleAssetLastIndex = lastIndex;
        }

        private void QueueAssetThumbnailLoad(SkinEditorAssetButton button) =>
            thumbnailLoadQueue.Enqueue(button);

        private void LoadNextAssetThumbnail()
        {
            if (session.FocusedAssetProperty == null)
                return;

            if (thumbnailReadyQueue.TryDequeue(out var readyButton))
            {
                if (!readyButton.IsDisposed)
                    readyButton.CompleteThumbnailLoad();
                return;
            }

            if (Volatile.Read(ref thumbnailReadInFlight) != 0)
                return;

            while (thumbnailLoadQueue.Count > 0)
            {
                var button = thumbnailLoadQueue.Dequeue();
                if (button.IsDisposed)
                    continue;

                if (Interlocked.CompareExchange(ref thumbnailReadInFlight, 1, 0) != 0)
                    return;

                var generation = thumbnailGeneration;
                if (button.BeginThumbnailRead(completedButton =>
                        QueueThumbnailReadCompleted(completedButton, generation)))
                    return;

                Interlocked.Exchange(ref thumbnailReadInFlight, 0);
            }
        }

        private void QueueThumbnailReadCompleted(SkinEditorAssetButton button, int generation)
        {
            if (generation != thumbnailGeneration)
                return;

            Interlocked.Exchange(ref thumbnailReadInFlight, 0);
            thumbnailReadyQueue.Enqueue(button);
        }

        private RoundedButton CreateInspectorButton(string label, float y, Action action,
            float width = -1, float x = 0)
        {
            var button = new RoundedButton((sender, args) => action())
            {
                X = x,
                Y = y,
                Size = new ScalableVector2(width < 0 ? InspectorRowWidth : width, 36),
                Tint = OptionRowColor,
                CornerRadius = 5
            };
            button.SetLabel(FontManager.GetWobbleFont(Fonts.InterSemiBold), label, 14, Color.White);
            button.Parent = inspectorContent;
            AddInspectorDrawable(button);
            return button;
        }

        private RoundedButton CreateInspectorResetButton(float y, Action action, float height = 36)
        {
            var button = new RoundedButton((sender, args) => action())
            {
                Parent = inspectorContent,
                X = InspectorRowWidth - 36,
                Y = y,
                Size = new ScalableVector2(36, height),
                Tint = OptionRowColor,
                CornerRadius = 5,
                IsClickable = !readOnly
            };
            button.SetIcon(GlobalIcons.Get(GlobalIcon.Reset), new Vector2(17, 17));
            button.AddTooltip(new TooltipOptions(LocalizationManager.Get("SkinEditor_ResetDefault"))
            {
                Anchor = TooltipAnchor.TopCenter,
                MaximumWidth = 220
            });
            AddInspectorDrawable(button);
            return button;
        }

        private SpriteTextPlus AddInspectorText(string text, float y, Color color, int size = 14)
        {
            var label = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterMedium), text, size)
            {
                Parent = inspectorContent,
                X = 0,
                Y = y,
                Tint = color
            };
            AddInspectorDrawable(label);
            return label;
        }

        private static Sprite CreatePanel(Drawable parent) => new Sprite
        {
            Parent = parent,
            Tint = PanelColor
        };

        private static SpriteTextPlus CreateHeader(Drawable parent, string text, float x, float y,
            Color? color = null, int size = 18) => new SpriteTextPlus(
            FontManager.GetWobbleFont(Fonts.InterBold), text, size)
        {
            Parent = parent,
            X = x,
            Y = y,
            Tint = color ?? Color.White
        };

        private static RoundedButton CreateButton(Drawable parent, string label, float x, float y,
            float width, float height, Action action, Color color)
        {
            var button = new RoundedButton((sender, args) => action())
            {
                Parent = parent,
                Position = new ScalableVector2(x, y),
                Size = new ScalableVector2(width, height),
                Tint = color,
                CornerRadius = 5
            };
            button.SetLabel(FontManager.GetWobbleFont(Fonts.InterSemiBold), label, 13, Color.White);
            return button;
        }

        private void Resize(bool force = false)
        {
            if (!force && Math.Abs(lastWidth - WindowManager.Width) < 0.01f &&
                Math.Abs(lastHeight - WindowManager.Height) < 0.01f)
                return;

            lastWidth = WindowManager.Width;
            lastHeight = WindowManager.Height;
            Size = new ScalableVector2(lastWidth, lastHeight);
            screenBorder[0].Size = new ScalableVector2(lastWidth, 4);
            screenBorder[1].Position = new ScalableVector2(0, lastHeight - 4);
            screenBorder[1].Size = new ScalableVector2(lastWidth, 4);
            screenBorder[2].Size = new ScalableVector2(4, lastHeight);
            screenBorder[3].Position = new ScalableVector2(lastWidth - 4, 0);
            screenBorder[3].Size = new ScalableVector2(4, lastHeight);
            editorPanel.Size = new ScalableVector2(SkinEditorController.RightPanelWidth,
                Math.Min(selectedTarget == null ? CollapsedHeight : InspectorHeight, lastHeight - 24));
            
            assetPanel.Size = new ScalableVector2(lastWidth,
                Math.Max(1, Math.Min(AssetHeight, lastHeight - 24)));
            
            assetPanel.ClearAnimations(AnimationProperty.Y);
            assetPanel.Y = session.FocusedAssetProperty == null ? assetPanel.Height : 0;
            assetCloseButton.X = Math.Max(0, assetPanel.Width - 94);
            inspectorInteractionBlocker.Size = editorPanel.Size;
            assetInteractionBlocker.Size = assetPanel.Size;
            
            BuildInspector();
            BuildAssetButtons();
            PositionInspector();
        }

        private static string LocalizeProperty(SkinEditorProperty property)
        {
            var name = property.Name.Replace(" ", string.Empty);
            return LocalizedPropertyNames.Contains(name)
                ? LocalizationManager.Get("SkinEditor_Property_" + name)
                : property.Name;
        }

        private static string LocalizeValidationError(SkinEditorProperty property)
        {
            if (property.IsGradientStops)
                return LocalizationManager.Get("SkinEditor_InvalidGradientStop");
            if (property.Range != null)
                return LocalizationManager.Get("SkinEditor_InvalidRange",
                    property.Range.Minimum, property.Range.Maximum);
            if (property.IsColor)
                return LocalizationManager.Get("SkinEditor_InvalidColor");
            if (property.IsAssetPath)
                return LocalizationManager.Get("SkinEditor_InvalidAssetPath");
            return LocalizationManager.Get("SkinEditor_InvalidValue");
        }

        private sealed class InspectorViewport(SkinEditorOverlay editor) : HorizontalClippingContainer
        {
            public override void Update(GameTime gameTime)
            {
                if (IsHovered())
                {
                    base.Update(gameTime);
                    return;
                }

                if (MouseManager.IsUniqueClick(MouseButton.Left))
                {
                    if (!editor.IsOverInspectorMenu)
                        editor.inspectorDropdowns.ActiveDropdown?.CloseImmediatelyFromRegistry();

                    foreach (var textbox in editor.inspectorDrawables.OfType<SkinEditorTextbox>())
                        textbox.Focused = false;
                }

                using (MouseManager.SuppressPointer())
                    base.Update(gameTime);
            }
        }

        private sealed class SkinEditorTextbox : Textbox
        {
            private readonly Action<string> apply;
            private string lastObservedText;
            private string lastAppliedText;
            private double timeSinceChange;

            public SkinEditorTextbox(ScalableVector2 size, WobbleFontStore font, int fontSize,
                string initialText = "", string placeholderText = "", Action<string> onApply = null)
                : base(size, font, fontSize, initialText, placeholderText)
            {
                apply = onApply;
                lastObservedText = RawText;
                lastAppliedText = RawText;
                AllowSubmission = false;
            }

            public void SetAppliedText(string text)
            {
                RawText = text;
                lastObservedText = text;
                lastAppliedText = text;
                timeSinceChange = 0;
            }

            public override void Update(GameTime gameTime)
            {
                if (!Visible && !UpdateWhenInvisible)
                    return;

                var submit = Focused && KeyboardManager.IsUniqueKeyPress(Keys.Enter);
                base.Update(gameTime);

                if (!Focused && Selected)
                    MoveCaretTo(CursorPosition);

                if (!string.Equals(lastObservedText, RawText, StringComparison.Ordinal))
                {
                    lastObservedText = RawText;
                    timeSinceChange = 0;
                }
                else
                    timeSinceChange += gameTime.ElapsedGameTime.TotalMilliseconds;

                if (submit)
                {
                    apply?.Invoke(RawText);
                    lastAppliedText = RawText;
                    Focused = false;
                    Selected = false;
                    return;
                }

                if (timeSinceChange < StoppedTypingActionCalltime ||
                    string.Equals(lastAppliedText, RawText, StringComparison.Ordinal))
                    return;

                apply?.Invoke(RawText);
                lastAppliedText = RawText;
            }
        }

        private sealed class SkinEditorAssetButton : RoundedButton
        {
            private readonly SkinStoreV2Lease skin;
            private readonly ScrollContainer viewport;
            private readonly SkinEditorAsset asset;
            private readonly Action<SkinEditorAssetButton> requestThumbnailLoad;
            private readonly Sprite thumbnail;
            private Task<byte[]> thumbnailReadTask;
            private bool loadRequested;
            private bool loaded;

            public SkinEditorAssetButton(SkinStoreV2Lease skin, ScrollContainer viewport,
                SkinEditorAsset asset, bool selected,
                Action<SkinEditorAssetButton> requestThumbnailLoad, Action action)
                : base((sender, args) => action())
            {
                this.skin = skin;
                this.viewport = viewport;
                this.asset = asset;
                this.requestThumbnailLoad = requestThumbnailLoad;
                Size = new ScalableVector2(116, 76);
                Tint = selected ? AccentColor : FieldColor;
                CornerRadius = 5;
                SetChildrenVisibility = true;
                UpdateWhenInvisible = false;

                thumbnail = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.TopCenter,
                    Y = 4,
                    Size = new ScalableVector2(50, 42),
                    Image = UserInterface.NoPreviewImage
                };

                var label = new SpriteTextPlus(
                    FontManager.GetWobbleFont(Fonts.InterMedium), asset.Name, 11)
                {
                    Parent = this,
                    Alignment = Alignment.BotCenter,
                    Y = -4,
                    Tint = Color.White
                };
                label.TruncateWithEllipsis(108);
            }

            public override void Update(GameTime gameTime)
            {
                var insideViewport = IsInsideViewport();
                if (Visible != insideViewport)
                    Visible = insideViewport;

                IsInteractionEnabled = insideViewport;

                if (insideViewport && !loadRequested && !loaded)
                {
                    loadRequested = true;
                    requestThumbnailLoad(this);
                }

                base.Update(gameTime);
            }

            public override void Draw(GameTime gameTime)
            {
                if (Visible && IsInsideViewport())
                    base.Draw(gameTime);
            }

            private bool IsInsideViewport() =>
                !viewport.IsDisposed && viewport.Visible &&
                viewport.ScreenRectangle.Intersects(ScreenRectangle);

            public bool BeginThumbnailRead(Action<SkinEditorAssetButton> completed)
            {
                if (loaded || IsDisposed || thumbnailReadTask != null)
                    return false;

                thumbnailReadTask = Task.Run(() =>
                {
                    try
                    {
                        return File.ReadAllBytes(asset.FullPath);
                    }
                    catch
                    {
                        return null;
                    }
                });
                thumbnailReadTask.ContinueWith(_ => completed(this),
                    CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                return true;
            }

            public void CompleteThumbnailLoad()
            {
                if (loaded || IsDisposed || thumbnailReadTask == null)
                    return;

                var task = thumbnailReadTask;
                thumbnailReadTask = null;
                loaded = true;

                var bytes = task.GetAwaiter().GetResult();
                if (bytes == null || bytes.Length == 0)
                    return;

                try
                {
                    var texture = skin.LoadTextureFromBytes(asset.RelativePath, bytes,
                        UserInterface.NoPreviewImage);
                    var scale = Math.Min(50f / Math.Max(1, texture.Width),
                        42f / Math.Max(1, texture.Height));
                    thumbnail.Size = new ScalableVector2(
                        Math.Max(1, texture.Width * scale),
                        Math.Max(1, texture.Height * scale));
                    thumbnail.Image = texture;
                }
                catch
                {
                    thumbnail.Image = UserInterface.NoPreviewImage;
                }
            }
        }
    }
}
