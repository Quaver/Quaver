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
using MonoGame.Extended;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Form;
using Quaver.Shared.Graphics.Notifications;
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
        private static readonly Color AnchorColor = new Color(255, 213, 74);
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

        private Sprite editorPanel = null!;
        private SpriteTextPlus instructions = null!;
        private float CollapsedHeight => instructions.Y + instructions.Height + 10 + (readOnly ? 68 : 0);
        private Vector2? inspectorDragOffset;
        private PlacementDragState placementDrag = null!;
        private double arrowNudgeRepeatTimer;
        private bool arrowNudgeWasHeld;
        private bool arrowNudgeInspectorDirty;
        private ResizeDragState resizeDrag = null!;
        private AssetDragState assetDrag = null!;
        private Sprite assetDragGhost = null!;
        private RoundedButton lockButton = null!;
        private SpriteTextPlus editorTitle = null!;
        private TooltipOptions lockTooltip = null!;
        private bool layoutLocked = true;
        private bool assetBrowserOpen;
        private bool IsAssetBrowserOpen => assetBrowserOpen || session.FocusedAssetProperty != null;
        private const float DragThreshold = 4f;
        private const float AnchorSnapRadius = 12f;
        private const float AnchorPinHitRadius = 14f;
        private const float ResizeHandleSize = 10f;
        private const float ResizeHandleHitRadius = 10f;
        private static readonly Alignment[] AllAnchors = (Alignment[]) Enum.GetValues(typeof(Alignment));
        private Sprite assetPanel = null!;
        private readonly SkinEditorHierarchy hierarchyWindow;
        private RoundedButton hierarchyInteractionBlocker = null!;
        private RoundedButton assetCloseButton = null!;
        private RoundedButton inspectorInteractionBlocker = null!;
        private RoundedButton assetInteractionBlocker = null!;
        private readonly Sprite[] selectionOutline = new Sprite[4];
        private readonly Sprite[] resizeHandles = new Sprite[4];
        private Sprite selectionBadge = null!;
        private SpriteTextPlus selectionSize = null!;
        private Point lastSelectionSize;
        private AnchorGuideOverlay anchorGuide = null!;
        private Sprite anchorBadge = null!;
        private SpriteTextPlus anchorLabel = null!;
        private string lastAnchorLabel = null!;
        private readonly Sprite[] screenBorder = new Sprite[4];
        private Drawable selectedPreviewDrawable = null!;
        private Container inspectorRoot = null!;
        private Container inspectorViewport = null!;
        private Container inspectorContent = null!;
        private readonly DropdownGroup inspectorDropdowns = new();
        private readonly DropdownGroup assetDropdowns = new();
        private readonly Container inspectorMenus = new();
        private bool IsOverInspectorMenu => inspectorDropdowns.ActiveDropdown?.EditorMenuSurface?.IsHovered() == true;
        private bool IsOverFolderMenu => assetDropdowns.ActiveDropdown?.EditorMenuSurface?.IsHovered() == true;
        private Sprite inspectorScrollbar = null!;
        private readonly List<Drawable> inspectorDrawables = new List<Drawable>();
        private readonly List<SpriteTextPlus> inspectorErrorTexts = new List<SpriteTextPlus>();
        private IReadOnlyList<SkinEditorProperty> inspectorProperties = Array.Empty<SkinEditorProperty>();
        private ScrollContainer assetScroll = null!;
        private V2Dropdown<string> folderDropdown = null!;
        private Textbox searchTextbox = null!;
        private SkinEditorTextbox focusedAssetTextbox = null!;
        private SpriteTextPlus assetBreadcrumb = null!;
        private SpriteTextPlus assetStatus = null!;
        private RoundedButton saveButton = null!;
        private SkinEditorTarget selectedTarget = null!;
        private string pendingRevealTargetId = null!;
        private string unavailableRevealTargetId = null!;
        private double revealWaitRemaining;
        private IReadOnlyList<SkinEditorAsset> assets;
        private SkinEditorAsset[] pendingAssetButtons = Array.Empty<SkinEditorAsset>();
        private int assetButtonColumns = 1;
        private int visibleAssetFirstIndex = -1;
        private int visibleAssetLastIndex = -1;
        private int thumbnailGeneration;
        private int thumbnailReadInFlight;
        private Task<IReadOnlyList<SkinEditorAsset>> assetScanTask = null!;
        private CancellationTokenSource assetScanCancellation = null!;
        private bool reloadTexturesAfterAssetScan;
        private string selectedFolder = string.Empty;
        private string search = string.Empty;
        private float lastWidth = -1;
        private float lastHeight = -1;
        private float inspectorOffset;
        private float inspectorAvailableHeight;
        private float inspectorViewportHeight;
        private float inspectorBaseContentHeight;
        private Container lastInspectorVisibilityContent = null!;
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
             IsAssetBrowserOpen && IsOverFolderMenu);

        public bool IsModalPickerOpen => colorPicker.IsOpen || gradientPicker.IsOpen;

        public bool IsTextInputFocused
        {
            get
            {
                if (IsAssetBrowserOpen && searchTextbox?.Focused == true)
                    return true;

                foreach (var drawable in inspectorDrawables)
                    if (drawable is SkinEditorTextbox textbox && textbox.Focused)
                        return true;

                return false;
            }
        }

        public bool CapturesDirectionalInput => TryGetArrowNudgeTarget(out _, out _);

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
            if (host is ISkinV2CustomElementsHost customHost &&
                customHost.GetCustomElements(session.Working).Count > 0)
                host.ApplySkinEditorPreview(session.Working);
            SelectTarget(null!);
            RefreshSaveState();
            if (GameBase.Game?.Window != null)
                GameBase.Game.Window.FileDropped += OnFileDropped;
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
            var handledAssetDrag = UpdateAssetDrag();
            var handledResizeDrag = !handledAssetDrag && UpdateResizeDrag();
            var handledPlacementDrag = !handledAssetDrag && !handledResizeDrag && UpdatePlacementDrag();
            if (!handledAssetDrag && !handledResizeDrag && !handledPlacementDrag)
                UpdateArrowNudge(gameTime);
            else
                ResetArrowNudge();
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
            if (assetScroll != null)
                assetScroll.InputEnabled = !folderMenuOpen && IsAssetBrowserOpen && assetScroll.IsHovered() &&
                    hierarchyWindow?.IsPointerOverWindow != true;
            base.Update(gameTime);

            if (!handledAssetDrag && !handledResizeDrag && !handledPlacementDrag && DialogManager.Dialogs.Count == 0 && !IsModalPickerOpen &&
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
                    pendingRevealTargetId = null!;
                    BuildInspector();
                }
                else if ((revealWaitRemaining -= gameTime.ElapsedGameTime.TotalMilliseconds) <= 0)
                {
                    unavailableRevealTargetId = pendingRevealTargetId;
                    pendingRevealTargetId = null!;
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
            if (GameBase.Game?.Window != null)
                GameBase.Game.Window.FileDropped -= OnFileDropped;
            assetScanCancellation?.Cancel();
            assetScanCancellation?.Dispose();
            assetScanCancellation = null!;
            assetScanTask = null!;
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
            anchorGuide = new AnchorGuideOverlay
            {
                Parent = this,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Image = WobbleAssets.WhiteBox,
                Alpha = 1,
                Visible = true
            };

            editorPanel = CreatePanel(this);

            for (var i = 0; i < selectionOutline.Length; i++)
                selectionOutline[i] = new Sprite
                {
                    Parent = this,
                    Image = WobbleAssets.WhiteBox,
                    Tint = AccentColor,
                    Visible = false
                };

            for (var i = 0; i < resizeHandles.Length; i++)
                resizeHandles[i] = new Sprite
                {
                    Parent = this,
                    Image = WobbleAssets.WhiteBox,
                    Tint = Color.White,
                    Size = new ScalableVector2(ResizeHandleSize, ResizeHandleSize),
                    Visible = false
                };

            selectionBadge = CreatePanel(this);
            selectionBadge.Visible = false;
            selectionSize = CreateHeader(selectionBadge, "", 6, 3, AccentColor, 14);

            anchorBadge = CreatePanel(this);
            anchorBadge.Visible = false;
            anchorLabel = CreateHeader(anchorBadge, "", 6, 3, AnchorColor, 13);

            for (var i = 0; i < screenBorder.Length; i++)
                screenBorder[i] = new Sprite
                {
                    Parent = this,
                    Image = WobbleAssets.WhiteBox,
                    Tint = new Color(255, 213, 74)
                };

            assetPanel = CreatePanel(this);
            assetDragGhost = new Sprite
            {
                Parent = this,
                Alpha = 0.7f,
                Visible = false
            };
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
            CreateHeaderIcon(GlobalIcon.Add, LocalizationManager.Get("SkinEditor_Assets"), 50, ToggleAssetBrowser);
            lockButton = CreateHeaderIcon(GlobalIcon.Lock, null!, 90, ToggleLayoutLock);
            lockTooltip = new TooltipOptions("Layout Locked — Click to move & resize");
            lockButton.AddTooltip(lockTooltip);
            UpdateLockButtonAppearance();
            saveButton = CreateButton(editorPanel, LocalizationManager.Get("SkinEditor_Save"),
                editorPanel.Width - 172, 10, 78, 34, () => save(), new Color(39, 176, 110));
            editorTitle = CreateHeader(editorPanel, LocalizationManager.Get("SkinEditor_Title"), 92, 16, size: 16);
            UpdateLockButtonAppearance();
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

        private RoundedButton CreateHeaderIcon(GlobalIcon icon, string tooltip, float x, Action action, bool enabled = true)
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
            if (!string.IsNullOrEmpty(tooltip))
                button.AddTooltip(new TooltipOptions(tooltip));
            if (!enabled)
            {
                button.Icon.Alpha = 0.45f;
                return button;
            }

            button.Hovered += (sender, args) => button.Icon.Alpha = 0.75f;
            button.LeftHover += (sender, args) => button.Icon.Alpha = 1;
            return button;
        }

        private void ToggleLayoutLock()
        {
            layoutLocked = !layoutLocked;
            if (layoutLocked)
            {
                CancelPlacementDrag();
                CancelResizeDrag();
            }
            UpdateLockButtonAppearance();
        }

        private void UpdateLockButtonAppearance()
        {
            if (lockButton == null)
                return;

            var canTransform = selectedTarget != null &&
                               (!string.IsNullOrWhiteSpace(selectedTarget.PlacementPath) || selectedTarget.Resize != null);
            lockButton.Visible = canTransform;
            lockButton.IsClickable = canTransform;
            lockButton.Tint = layoutLocked ? new Color(180, 128, 42) : AccentColor;
            if (lockTooltip != null)
                lockTooltip.Text = layoutLocked
                    ? "Layout Locked — Click to move & resize"
                    : "Layout Unlocked — Click to lock";

            if (editorTitle != null)
            {
                var titleX = canTransform ? 132 : 92;
                editorTitle.X = titleX;
                editorTitle.Text = LocalizationManager.Get("SkinEditor_Title");
                editorTitle.TruncateWithEllipsis((int)saveButton.X - titleX - 8);
            }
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
            unavailableRevealTargetId = null!;
            revealWaitRemaining = 3000;
            SelectTarget(GetEditableTargets().FirstOrDefault(candidate => candidate.Id == targetId) ?? target, false);
        }

        private void SelectHierarchySurface(string surfaceId)
        {
            SelectSurface(editorSurfaces.FirstOrDefault(surface => surface.Id == surfaceId)!);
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
            SelectTarget(null!, false);
            hierarchyWindow?.Refresh(host.EditorTargets);
            hierarchyWindow?.SetSurfaces(editorSurfaces, multiSurfaceHost.ActiveEditorSurfaceId);
        }

        private IReadOnlyList<SkinEditorTarget> GetEditableTargets() => host.EditorTargets
            .Where(x => GetTargetProperties(x).Count > 0)
            .ToArray();

        private IReadOnlyList<SkinEditorProperty> GetTargetProperties(SkinEditorTarget target) =>
            target.CustomProperties ?? target.ConfigPaths.SelectMany(session.GetProperties)
                .Where(property => target.IncludesConfigPath(property.Path))
                .ToArray();

        private static bool IsAnimatedCustomTarget(SkinEditorTarget target) =>
            target?.Drawables?.FirstOrDefault() is SkinV2AnimatedSprite ||
            target?.Drawables?.FirstOrDefault()?.Children?.Any(child => child is SkinV2AnimatedBackgroundDriver) == true;

        private static bool IsHiddenAnimationProperty(SkinEditorTarget target, SkinEditorProperty property) =>
            property.Path.Contains(".Animation.", StringComparison.Ordinal) &&
            !IsAnimatedCustomTarget(target);

        private static bool IsLockedLayerProperty(SkinEditorTarget target, SkinEditorProperty property) =>
            target?.LockLayerToFront == true &&
            !string.IsNullOrWhiteSpace(target.PlacementPath) &&
            property.Path == target.PlacementPath + ".Layer";

        private SkinV2PlacementConfig GetTargetPlacement(SkinEditorTarget target) =>
            (target == null ? null : target.PlacementOverride ?? session.GetPlacement(target.PlacementPath))!;

        private void SelectTarget(SkinEditorTarget target, bool activate = true)
        {
            inspectorDragOffset = null;
            CancelPlacementDrag();
            CancelResizeDrag();
            if (target?.Id != pendingRevealTargetId)
            {
                pendingRevealTargetId = null!;
                unavailableRevealTargetId = null!;
            }
            if (selectedTarget?.Id != target?.Id)
                inspectorOffset = 0;

            selectedTarget = target!;
            selectedPreviewDrawable = null!;
            NotifyTargetSelected(activate);
            if (activate && target != null)
                selectedTarget = GetEditableTargets().FirstOrDefault(candidate => candidate.Id == target.Id) ?? target;
            CloseAssetBrowser();
            editorPanel.Height = Math.Min(target == null ? CollapsedHeight : InspectorHeight,
                WindowManager.Height - 24);
            inspectorInteractionBlocker.Size = editorPanel.Size;
            PositionInspector();
            BuildInspector();
            UpdateLockButtonAppearance();
            if (hierarchyWindow != null)
                hierarchyWindow.SelectedTargetId = selectedTarget?.Id!;
        }

        private void OpenAssetBrowser()
        {
            if (IsAssetBrowserOpen)
                return;

            assetPanel.ClearAnimations(AnimationProperty.Y);
            assetPanel.MoveToY(0, Easing.InCubic,
                skin.Config.Screens.Chat.Layout.AnimationDurationMilliseconds);
        }

        private void ToggleAssetBrowser()
        {
            if (IsAssetBrowserOpen)
            {
                CloseAssetBrowser();
                return;
            }

            OpenAssetBrowser();
            assetBrowserOpen = true;
            BuildAssetButtons();
        }

        private void CloseAssetBrowser()
        {
            assetDrag = null!;
            if (assetDragGhost != null)
                assetDragGhost.Visible = false;
            if (IsAssetBrowserOpen)
            {
                assetPanel.ClearAnimations(AnimationProperty.Y);
                assetPanel.MoveToY((int) assetPanel.Height, Easing.OutCubic, skin.Config.Screens.Chat.Layout.AnimationDurationMilliseconds);
            }
            assetBrowserOpen = false;
            session.FocusedAssetProperty = null!;
            if (focusedAssetTextbox != null && !focusedAssetTextbox.IsDisposed)
            {
                focusedAssetTextbox.Tint = OptionRowColor;
                focusedAssetTextbox.Focused = false;
            }
            focusedAssetTextbox = null!;
            if (searchTextbox != null)
                searchTextbox.Focused = false;
            
            folderDropdown?.Close();
        }

        private void SelectPreviewTarget()
        {
            if (PointerCaptured || IsPointerOverControls)
                return;

            var dropdown = V2DropdownRegistry.ActiveDropdown;
            var overMenu = IsPreviewDrawableVisible(dropdown?.EditorMenuSurface!) && dropdown!.EditorMenuSurface.IsHovered();
            var targets = new Dictionary<Drawable, SkinEditorTarget>();
            Drawable customHit = null!;
            foreach (var target in GetEditableTargets())
            {
                var drawables = target.PreviewHitTest == null
                    ? target.Drawables : new[] { target.PreviewHitTest() };

                foreach (var drawable in drawables)
                {
                    if (overMenu && drawable != dropdown!.EditorMenuSurface && drawable != dropdown.EditorScrollbarSurface)
                        continue;

                    if (!IsPreviewDrawableVisible(drawable))
                        continue;

                    targets[drawable] = target;

                    // Pooled rows can draw their visuals in separate layers outside the row hierarchy.
                    if (target.PreviewHitTest != null && ContainsScreenPoint(drawable, MouseManager.CurrentState.Position) &&
                        (customHit == null || drawable.ScreenRectangle.Width * drawable.ScreenRectangle.Height <= customHit.ScreenRectangle.Width * customHit.ScreenRectangle.Height))
                        customHit = drawable;
                }
            }

            var hit = FindPreviewHit(overMenu ? dropdown!.EditorMenuSurface : host.PreviewRoot, targets);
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

        internal static bool ContainsScreenPoint(Drawable drawable, Vector2 point)
        {
            if (drawable == null)
                return false;

            var rect = drawable.ScreenRectangle;
            var angle = drawable.AbsoluteRotation;
            if (Math.Abs(angle) <= 0.0001f)
                return GraphicsHelper.RectangleContains(rect, point);

            var size = new Vector2(rect.Width, rect.Height);
            var pivotOffset = size * drawable.Pivot;
            var parentAngle = drawable.Parent?.AbsoluteRotation ?? 0f;
            var pivotWorld = new Vector2(rect.X, rect.Y) + RotateVector(pivotOffset, parentAngle);
            var local = RotateVector(point - pivotWorld, -angle) + pivotOffset;
            return local.X >= 0 && local.X <= size.X && local.Y >= 0 && local.Y <= size.Y;
        }

        private static Vector2 RotateVector(Vector2 value, float radians)
        {
            if (Math.Abs(radians) <= 0.0001f)
                return value;

            var cos = MathF.Cos(radians);
            var sin = MathF.Sin(radians);
            return new Vector2(value.X * cos - value.Y * sin, value.X * sin + value.Y * cos);
        }

        private static Drawable FindPreviewHit(Drawable root, Dictionary<Drawable, SkinEditorTarget> targets)
        {
            if (!root.Visible || root.IsDisposed)
                return null!;

            var hovered = ContainsScreenPoint(root, MouseManager.CurrentState.Position);
            if (!hovered && root is ScrollContainer or HorizontalClippingContainer)
                return null!;

            // Children draw in insertion order. Search front to back, ignoring empty layout layers
            for (var i = root.Children.Count - 1; i >= 0; i--)
            {
                var hit = FindPreviewHit(root.Children[i], targets);
                if (hit != null)
                    return hit;
            }

            return hovered && (targets.ContainsKey(root) || root is Sprite { Alpha: > 0, Tint.A: > 0 }) ? root : null!;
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
            UpdateAnchorGuide();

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

            UpdateResizeHandles(left, top, right, bottom);
        }

        private void UpdateResizeHandles(float left, float top, float right, float bottom)
        {
            foreach (var handle in resizeHandles)
                handle.Visible = false;

            if (readOnly || layoutLocked || selectedTarget?.Resize == null)
                return;

            var half = ResizeHandleSize / 2f;
            if (selectedTarget.Resize.Axis == SkinEditorResizeAxis.Width)
            {
                var midY = (top + bottom) / 2f - half;
                PositionResizeHandle(0, left - half, midY);
                PositionResizeHandle(1, right - half, midY);
            }
            else
            {
                PositionResizeHandle(0, left - half, top - half);
                PositionResizeHandle(1, right - half, top - half);
                PositionResizeHandle(2, left - half, bottom - half);
                PositionResizeHandle(3, right - half, bottom - half);
            }
        }

        private void PositionResizeHandle(int index, float x, float y)
        {
            var handle = resizeHandles[index];
            handle.Position = new ScalableVector2(x, y);
            handle.Tint = resizeDrag?.HandleIndex == index ? AccentColor : Color.White;
            handle.Visible = true;
        }

        private void UpdateAnchorGuide()
        {
            if (anchorGuide == null)
                return;

            anchorGuide.Clear();
            anchorBadge.Visible = false;

            if (selectedTarget != null && !string.IsNullOrWhiteSpace(selectedTarget.PlacementPath))
            {
                AddTargetAnchorGuide(selectedTarget, true);
                return;
            }

            if (selectedTarget == null)
            {
                foreach (var target in host.EditorTargets)
                {
                    if (!string.IsNullOrWhiteSpace(target.PlacementPath))
                        AddTargetAnchorGuide(target, false);
                }
            }
        }

        private void AddTargetAnchorGuide(SkinEditorTarget target, bool isSelected)
        {
            var placement = GetTargetPlacement(target);
            if (placement == null)
                return;

            var drawable = ResolveAnchorDrawable(target, isSelected);
            if (drawable == null || !IsPreviewDrawableVisible(drawable))
                return;

            var container = target.AnchorContainer ?? drawable.Parent;
            if (container == null || container.IsDisposed ||
                container.ScreenRectangle.Width <= 0 || container.ScreenRectangle.Height <= 0)
                return;

            var dragging = isSelected && placementDrag != null && placementDrag.Active &&
                           ReferenceEquals(placementDrag.Target, target);
            var anchor = dragging ? placementDrag!.CurrentAnchor : placement.Anchor;
            var offsetX = dragging ? placementDrag!.CurrentOffsetX : placement.OffsetX;
            var offsetY = dragging ? placementDrag!.CurrentOffsetY : placement.OffsetY;

            var containerRect = container.ScreenRectangle;
            var elementRect = drawable.ScreenRectangle;
            var parentPoint = GetAnchorPoint(containerRect, anchor);
            var elementPoint = GetAnchorPoint(elementRect, anchor);

            anchorGuide.Add(containerRect, parentPoint, elementPoint, anchor, isSelected);

            if (!isSelected)
                return;

            var text = $"{anchor} ({offsetX:0.#}, {offsetY:0.#})";
            if (!string.Equals(text, lastAnchorLabel, StringComparison.Ordinal))
            {
                lastAnchorLabel = text;
                anchorLabel.Text = text;
                anchorBadge.Size = new ScalableVector2(anchorLabel.Width + 12, anchorLabel.Height + 6);
            }

            var badgeX = MathHelper.Clamp(parentPoint.X - anchorBadge.Width / 2f, 4,
                Math.Max(4, WindowManager.Width - anchorBadge.Width - 4));
            var badgeY = parentPoint.Y + 12;
            if (badgeY + anchorBadge.Height > WindowManager.Height - 4)
                badgeY = Math.Max(4, parentPoint.Y - anchorBadge.Height - 12);

            anchorBadge.Position = new ScalableVector2(badgeX, badgeY);
            anchorBadge.Visible = true;
        }

        private Drawable ResolveAnchorDrawable(SkinEditorTarget target, bool isSelected)
        {
            var drawable = isSelected
                ? GetSelectedPreviewDrawable()
                : target.SelectedSurface?.Invoke() ?? target.Drawables.FirstOrDefault(IsPreviewDrawableVisible);

            if (drawable == null || target.AnchorContainer == null)
                return drawable!;

            // If a composite target registered child drawables (e.g. ActionButtons inside ActionRow),
            // walk up to the direct child of AnchorContainer that owns the placement.
            var current = drawable;
            while (current.Parent != null && current.Parent != target.AnchorContainer)
                current = current.Parent;

            return current.Parent == target.AnchorContainer ? current : drawable;
        }

        private static Vector2 GetAnchorPoint(RectangleF rect, Alignment alignment)
        {
            var x = alignment switch
            {
                Alignment.TopLeft or Alignment.MidLeft or Alignment.BotLeft => rect.Left,
                Alignment.TopCenter or Alignment.MidCenter or Alignment.BotCenter => rect.X + rect.Width / 2f,
                _ => rect.Right
            };
            var y = alignment switch
            {
                Alignment.TopLeft or Alignment.TopCenter or Alignment.TopRight => rect.Top,
                Alignment.MidLeft or Alignment.MidCenter or Alignment.MidRight => rect.Y + rect.Height / 2f,
                _ => rect.Bottom
            };
            return new Vector2(x, y);
        }

        private sealed class AnchorGuideOverlay : Sprite
        {
            private readonly record struct GuideEntry(
                RectangleF ContainerRect,
                Vector2 ParentPoint,
                Vector2 ElementPoint,
                Alignment Anchor,
                bool IsSelected);

            private readonly List<GuideEntry> entries = new();

            public void Clear() => entries.Clear();

            public void Add(RectangleF containerRect, Vector2 parentPoint,
                Vector2 elementPoint, Alignment anchor, bool isSelected)
            {
                entries.Add(new GuideEntry(containerRect, parentPoint, elementPoint, anchor, isSelected));
            }

            public override void DrawToSpriteBatch()
            {
                if (!Visible || entries.Count == 0 || Image == null)
                    return;

                var spriteBatch = GameBase.Game.SpriteBatch;
                var drawnContainer = false;
                RectangleF firstContainer = default;

                foreach (var entry in entries)
                {
                    if (!drawnContainer || !entry.ContainerRect.Equals(firstContainer))
                    {
                        drawnContainer = true;
                        firstContainer = entry.ContainerRect;
                        DrawContainerGrid(spriteBatch, entry.ContainerRect, entry.IsSelected);
                    }

                    var lineAlpha = entry.IsSelected ? 0.9f : 0.45f;
                    var thickness = entry.IsSelected ? 2f : 1.5f;
                    var lineColor = AnchorColor * lineAlpha;

                    DrawDashedLine(spriteBatch, entry.ParentPoint, entry.ElementPoint, lineColor, thickness,
                        entry.IsSelected ? 8f : 6f, 5f);

                    var elementDotSize = entry.IsSelected ? 8f : 6f;
                    DrawSquare(spriteBatch, entry.ElementPoint, elementDotSize, AccentColor * (entry.IsSelected ? 1f : 0.7f));
                    DrawAnchorMarker(spriteBatch, entry.ParentPoint, entry.IsSelected ? 12f : 9f,
                        AnchorColor * (entry.IsSelected ? 1f : 0.75f));
                }
            }

            private void DrawContainerGrid(SpriteBatch spriteBatch, RectangleF rect, bool emphasized)
            {
                var borderColor = AnchorColor * (emphasized ? 0.35f : 0.18f);
                DrawSolidLine(spriteBatch, new Vector2(rect.Left, rect.Top), new Vector2(rect.Right, rect.Top), borderColor, 1f);
                DrawSolidLine(spriteBatch, new Vector2(rect.Left, rect.Bottom), new Vector2(rect.Right, rect.Bottom), borderColor, 1f);
                DrawSolidLine(spriteBatch, new Vector2(rect.Left, rect.Top), new Vector2(rect.Left, rect.Bottom), borderColor, 1f);
                DrawSolidLine(spriteBatch, new Vector2(rect.Right, rect.Top), new Vector2(rect.Right, rect.Bottom), borderColor, 1f);

                var dotColor = AnchorColor * (emphasized ? 0.55f : 0.3f);
                var dotSize = emphasized ? 6f : 4f;
                foreach (var anchor in AllAnchors)
                    DrawSquare(spriteBatch, GetAnchorPoint(rect, anchor), dotSize, dotColor);
            }

            private void DrawSolidLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color, float thickness)
            {
                var delta = to - from;
                var length = delta.Length();
                if (length < 0.5f)
                    return;

                var angle = (float) Math.Atan2(delta.Y, delta.X);
                spriteBatch.Draw(Image, from, null, color, angle, new Vector2(0, Image.Height / 2f),
                    new Vector2(length / Image.Width, thickness / Image.Height), SpriteEffects.None, 0f);
            }

            private void DrawDashedLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color,
                float thickness, float dashLength, float gapLength)
            {
                var delta = to - from;
                var totalLength = delta.Length();
                if (totalLength < 1f)
                    return;

                var direction = delta / totalLength;
                for (var distance = 0f; distance < totalLength; distance += dashLength + gapLength)
                {
                    var end = Math.Min(totalLength, distance + dashLength);
                    DrawSolidLine(spriteBatch, from + direction * distance, from + direction * end, color, thickness);
                }
            }

            private void DrawSquare(SpriteBatch spriteBatch, Vector2 center, float size, Color color)
            {
                spriteBatch.Draw(Image, center, null, color, 0f,
                    new Vector2(Image.Width / 2f, Image.Height / 2f),
                    new Vector2(size / Image.Width, size / Image.Height), SpriteEffects.None, 0f);
            }

            private void DrawAnchorMarker(SpriteBatch spriteBatch, Vector2 center, float size, Color color)
            {
                spriteBatch.Draw(Image, center, null, color, MathHelper.PiOver4,
                    new Vector2(Image.Width / 2f, Image.Height / 2f),
                    new Vector2(size / Image.Width, size / Image.Height), SpriteEffects.None, 0f);
            }
        }

        private Drawable GetSelectedPreviewDrawable()
        {
            if (selectedPreviewDrawable != null && IsPreviewDrawableVisible(selectedPreviewDrawable))
                return selectedPreviewDrawable;

            var surface = selectedTarget?.SelectedSurface?.Invoke();
            if (IsPreviewDrawableVisible(surface!))
                return surface!;

            return (selectedTarget?.PreviewHitTest == null
                ? selectedTarget?.Drawables.FirstOrDefault(IsPreviewDrawableVisible) : null)!;
        }

        private bool UpdateResizeDrag()
        {
            if (readOnly || layoutLocked || IsModalPickerOpen || DialogManager.Dialogs.Count > 0 ||
                inspectorDragOffset.HasValue || placementDrag != null)
            {
                CancelResizeDrag();
                return false;
            }

            var mouse = MouseManager.CurrentState;
            var mousePos = mouse.Position;

            if (resizeDrag == null)
            {
                if (!MouseManager.IsUniquePress(MouseButton.Left) || IsPointerOverControls ||
                    selectedTarget?.Resize == null)
                    return false;

                var binding = selectedTarget.Resize;
                var property = (binding.Properties ?? session.Properties)
                    .FirstOrDefault(p => p.Path == binding.PropertyPath);
                var drawable = ResolveAnchorDrawable(selectedTarget, true);
                if (property == null || drawable == null || !IsPreviewDrawableVisible(drawable))
                    return false;

                var rawValue = property.GetValue(session.Working);
                if (rawValue == null)
                    return false;

                var startValue = Convert.ToSingle(rawValue, CultureInfo.InvariantCulture);
                var handleCount = binding.Axis == SkinEditorResizeAxis.Width ? 2 : 4;
                var hitIndex = -1;
                for (var i = 0; i < handleCount; i++)
                {
                    if (!resizeHandles[i].Visible)
                        continue;

                    var center = new Vector2(resizeHandles[i].X + ResizeHandleSize / 2f,
                        resizeHandles[i].Y + ResizeHandleSize / 2f);
                    if (Vector2.Distance(mousePos, center) <= ResizeHandleHitRadius)
                    {
                        hitIndex = i;
                        break;
                    }
                }

                if (hitIndex < 0)
                    return false;

                var placement = GetTargetPlacement(selectedTarget);
                resizeDrag = new ResizeDragState(
                    selectedTarget,
                    binding,
                    property,
                    drawable,
                    hitIndex,
                    mousePos,
                    drawable.ScreenRectangle,
                    startValue,
                    placement?.Anchor ?? drawable.Alignment,
                    new Vector2(drawable.Width, drawable.Height));
                PointerCaptured = true;
                return true;
            }

            if (resizeDrag.Drawable.IsDisposed)
            {
                CancelResizeDrag();
                return false;
            }

            var delta = mousePos - resizeDrag.StartMouse;
            if (!resizeDrag.Active && delta.Length() >= DragThreshold)
                resizeDrag.Active = true;

            if (resizeDrag.Active)
            {
                PointerCaptured = true;
                float newValue;
                if (resizeDrag.Binding.Axis == SkinEditorResizeAxis.Width)
                {
                    var isRight = resizeDrag.HandleIndex == 1;
                    var centered = resizeDrag.Anchor is Alignment.TopCenter or Alignment.MidCenter or Alignment.BotCenter;
                    var deltaWidth = isRight ? delta.X : -delta.X;
                    if (centered)
                        deltaWidth *= 2f;

                    newValue = MathF.Round(MathHelper.Clamp(
                        resizeDrag.StartValue + deltaWidth,
                        resizeDrag.Binding.MinValue, resizeDrag.Binding.MaxValue));
                }
                else
                {
                    var pivot = resizeDrag.StartElementRect.Center;
                    var startDistance = Math.Max(8f, Vector2.Distance(resizeDrag.StartMouse, pivot));
                    var currentDistance = Math.Max(1f, Vector2.Distance(mousePos, pivot));
                    newValue = MathF.Round(MathHelper.Clamp(
                        resizeDrag.StartValue * (currentDistance / startDistance),
                        resizeDrag.Binding.MinValue, resizeDrag.Binding.MaxValue), 2);
                }

                resizeDrag.CurrentValue = newValue;
                if (resizeDrag.Binding.ApplyLive != null)
                    resizeDrag.Binding.ApplyLive(resizeDrag.Drawable, newValue);
                else if (resizeDrag.Binding.Axis == SkinEditorResizeAxis.Width)
                    resizeDrag.Drawable.Width = newValue;
                else
                {
                    var ratio = resizeDrag.StartValue > 0.001f ? newValue / resizeDrag.StartValue : 1f;
                    resizeDrag.Drawable.Size = new ScalableVector2(
                        Math.Max(1f, resizeDrag.StartSize.X * ratio),
                        Math.Max(1f, resizeDrag.StartSize.Y * ratio));
                }
            }

            if (mouse.LeftButton == ButtonState.Released)
            {
                var finished = resizeDrag;
                resizeDrag = null!;
                if (finished.Active)
                {
                    CommitResizeDrag(finished);
                    return true;
                }
            }

            return resizeDrag?.Active == true;
        }

        private void CancelResizeDrag()
        {
            if (resizeDrag == null)
                return;

            var cancelled = resizeDrag;
            resizeDrag = null!;
            if (cancelled.Active && !cancelled.Drawable.IsDisposed)
            {
                if (cancelled.Binding.ApplyLive != null)
                    cancelled.Binding.ApplyLive(cancelled.Drawable, cancelled.StartValue);
                else
                    cancelled.Drawable.Size = new ScalableVector2(cancelled.StartSize.X, cancelled.StartSize.Y);
            }
        }

        private void CommitResizeDrag(ResizeDragState drag)
        {
            if (!drag.Property.TrySetValue(session.Working, drag.CurrentValue, out _))
                return;

            invalidPaths.Remove(drag.Property.Path);
            invalidText.Remove(drag.Property.Path);
            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            BuildInspector();
            QueuePreview();
        }

        private sealed class ResizeDragState
        {
            public SkinEditorTarget Target { get; }
            public SkinEditorResizeBinding Binding { get; }
            public SkinEditorProperty Property { get; }
            public Drawable Drawable { get; }
            public int HandleIndex { get; }
            public Vector2 StartMouse { get; }
            public RectangleF StartElementRect { get; }
            public float StartValue { get; }
            public Alignment Anchor { get; }
            public Vector2 StartSize { get; }
            public float CurrentValue { get; set; }
            public bool Active { get; set; }

            public ResizeDragState(SkinEditorTarget target, SkinEditorResizeBinding binding,
                SkinEditorProperty property, Drawable drawable, int handleIndex, Vector2 startMouse,
                RectangleF startElementRect, float startValue, Alignment anchor, Vector2 startSize)
            {
                Target = target;
                Binding = binding;
                Property = property;
                Drawable = drawable;
                HandleIndex = handleIndex;
                StartMouse = startMouse;
                StartElementRect = startElementRect;
                StartValue = startValue;
                Anchor = anchor;
                StartSize = startSize;
                CurrentValue = startValue;
            }
        }

        private bool UpdatePlacementDrag()
        {
            if (readOnly || layoutLocked || IsModalPickerOpen || DialogManager.Dialogs.Count > 0 || inspectorDragOffset.HasValue)
            {
                CancelPlacementDrag();
                return false;
            }

            var mouse = MouseManager.CurrentState;
            var mousePos = mouse.Position;

            if (placementDrag == null)
            {
                if (!MouseManager.IsUniquePress(MouseButton.Left) || IsPointerOverControls ||
                    selectedTarget == null || string.IsNullOrWhiteSpace(selectedTarget.PlacementPath))
                    return false;

                var placement = GetTargetPlacement(selectedTarget);
                var drawable = ResolveAnchorDrawable(selectedTarget, true);
                if (placement == null || drawable == null || !IsPreviewDrawableVisible(drawable))
                    return false;

                var container = selectedTarget.AnchorContainer ?? drawable.Parent;
                if (container == null || container.IsDisposed ||
                    container.ScreenRectangle.Width <= 0 || container.ScreenRectangle.Height <= 0)
                    return false;

                var containerRect = container.ScreenRectangle;
                var elementRect = drawable.ScreenRectangle;
                var pinPoint = GetAnchorPoint(containerRect, placement.Anchor);
                var overPin = Vector2.Distance(mousePos, pinPoint) <= AnchorPinHitRadius;
                var overElement = ContainsScreenPoint(drawable, mousePos);
                if (!overPin && !overElement)
                    return false;

                placementDrag = new PlacementDragState(
                    selectedTarget,
                    drawable,
                    container,
                    mousePos,
                    elementRect,
                    placement.Anchor,
                    placement.OffsetX,
                    placement.OffsetY,
                    drawable.Alignment,
                    new Vector2(drawable.X, drawable.Y));
                PointerCaptured = true;
                return false;
            }

            if (placementDrag.Drawable.IsDisposed || placementDrag.Container.IsDisposed)
            {
                CancelPlacementDrag();
                return false;
            }

            var delta = mousePos - placementDrag.StartMouse;
            if (!placementDrag.Active && delta.Length() >= DragThreshold)
                placementDrag.Active = true;

            if (placementDrag.Active)
            {
                PointerCaptured = true;
                var containerRect = placementDrag.Container.ScreenRectangle;
                var movedRect = new RectangleF(
                    placementDrag.StartElementRect.X + delta.X,
                    placementDrag.StartElementRect.Y + delta.Y,
                    placementDrag.StartElementRect.Width,
                    placementDrag.StartElementRect.Height);

                var snapEnabled = !KeyboardManager.CurrentState.IsKeyDown(Keys.LeftShift) &&
                                  !KeyboardManager.CurrentState.IsKeyDown(Keys.RightShift);
                var targetAnchor = FindNearestAnchor(containerRect, movedRect.Center);
                var rawOffset = GetAnchorPoint(movedRect, targetAnchor) - GetAnchorPoint(containerRect, targetAnchor);

                if (snapEnabled)
                {
                    if (Math.Abs(rawOffset.X) <= AnchorSnapRadius)
                        rawOffset.X = 0;
                    if (Math.Abs(rawOffset.Y) <= AnchorSnapRadius)
                        rawOffset.Y = 0;
                }

                var baseOffset = placementDrag.Target.PlacementBaseOffset?.Invoke(targetAnchor) ?? Vector2.Zero;
                var roundedOffsetX = MathF.Round(MathHelper.Clamp(rawOffset.X - baseOffset.X, -4096f, 4096f));
                var roundedOffsetY = MathF.Round(MathHelper.Clamp(rawOffset.Y - baseOffset.Y, -4096f, 4096f));
                if (placementDrag.Target.KeepWithinAnchorContainer)
                {
                    var clampedOffset = SkinV2PlacementConfig.ClampOffsetWithin(
                        new Vector2(containerRect.Width, containerRect.Height),
                        new Vector2(placementDrag.StartElementRect.Width, placementDrag.StartElementRect.Height),
                        targetAnchor,
                        new Vector2(roundedOffsetX, roundedOffsetY),
                        baseOffset,
                        round: true);
                    roundedOffsetX = clampedOffset.X;
                    roundedOffsetY = clampedOffset.Y;
                }

                placementDrag.CurrentAnchor = targetAnchor;
                placementDrag.CurrentOffsetX = roundedOffsetX;
                placementDrag.CurrentOffsetY = roundedOffsetY;

                if (placementDrag.Container != placementDrag.Drawable.Parent &&
                    host is ISkinV2CustomElementsHost customDragHost &&
                    customDragHost.CustomElementsContainer != null)
                {
                    SkinV2CustomElements.ApplyRelativeToTarget(placementDrag.Drawable,
                        customDragHost.CustomElementsContainer, placementDrag.Container,
                        targetAnchor, roundedOffsetX, roundedOffsetY);
                }
                else
                {
                    placementDrag.Drawable.Alignment = targetAnchor;
                    placementDrag.Drawable.Position = new ScalableVector2(baseOffset.X + roundedOffsetX, baseOffset.Y + roundedOffsetY);
                }

                if (string.IsNullOrWhiteSpace(placementDrag.Target.CustomElementId) &&
                    host is ISkinV2CustomElementsHost hostWithCustom)
                {
                    hostWithCustom.RefreshCustomElementPlacements();
                }
            }

            if (mouse.LeftButton == ButtonState.Released)
            {
                var finished = placementDrag;
                placementDrag = null!;

                if (finished.Active)
                {
                    CommitPlacementDrag(finished);
                    return true;
                }
            }

            return placementDrag?.Active == true;
        }

        private void CancelPlacementDrag()
        {
            if (placementDrag == null)
                return;

            var cancelled = placementDrag;
            placementDrag = null!;
            if (cancelled.Active && !cancelled.Drawable.IsDisposed)
            {
                cancelled.Drawable.Alignment = cancelled.StartAlignment;
                cancelled.Drawable.Position = new ScalableVector2(cancelled.StartPosition.X, cancelled.StartPosition.Y);
            }
        }

        private void CommitPlacementDrag(PlacementDragState drag)
        {
            var changed = false;

            changed |= TrySetPlacementProperty(drag.Target, "Anchor", drag.CurrentAnchor);
            changed |= TrySetPlacementProperty(drag.Target, "OffsetX", drag.CurrentOffsetX);
            changed |= TrySetPlacementProperty(drag.Target, "OffsetY", drag.CurrentOffsetY);

            if (!changed)
                return;

            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            BuildInspector();
            QueuePreview();
        }

        private void ResetArrowNudge()
        {
            arrowNudgeWasHeld = false;
            arrowNudgeRepeatTimer = 0;
            if (arrowNudgeInspectorDirty)
            {
                arrowNudgeInspectorDirty = false;
                BuildInspector();
                QueuePreview();
            }
        }

        private bool TryGetArrowNudgeTarget(out SkinV2PlacementConfig placement, out Drawable drawable)
        {
            placement = null!;
            drawable = null!;

            if (readOnly || layoutLocked || IsModalPickerOpen || DialogManager.Dialogs.Count > 0 ||
                IsTextInputFocused || selectedTarget == null ||
                string.IsNullOrWhiteSpace(selectedTarget.PlacementPath))
                return false;

            placement = GetTargetPlacement(selectedTarget);
            drawable = ResolveAnchorDrawable(selectedTarget, true);
            return placement != null && drawable != null && IsPreviewDrawableVisible(drawable);
        }

        private void UpdateArrowNudge(GameTime gameTime)
        {
            if (placementDrag != null || !TryGetArrowNudgeTarget(out var placement, out var drawable))
            {
                ResetArrowNudge();
                return;
            }

            var keyboard = KeyboardManager.CurrentState;
            var left = keyboard.IsKeyDown(Keys.Left);
            var right = keyboard.IsKeyDown(Keys.Right);
            var up = keyboard.IsKeyDown(Keys.Up);
            var down = keyboard.IsKeyDown(Keys.Down);
            var anyHeld = left || right || up || down;

            if (!anyHeld)
            {
                ResetArrowNudge();
                return;
            }

            var shouldStep = KeyboardManager.IsUniqueKeyPress(Keys.Left) ||
                             KeyboardManager.IsUniqueKeyPress(Keys.Right) ||
                             KeyboardManager.IsUniqueKeyPress(Keys.Up) ||
                             KeyboardManager.IsUniqueKeyPress(Keys.Down);

            if (!arrowNudgeWasHeld)
            {
                arrowNudgeWasHeld = true;
                arrowNudgeRepeatTimer = 350;
                shouldStep = true;
            }
            else if (!shouldStep)
            {
                arrowNudgeRepeatTimer -= gameTime.ElapsedGameTime.TotalMilliseconds;
                if (arrowNudgeRepeatTimer <= 0)
                {
                    arrowNudgeRepeatTimer = 45;
                    shouldStep = true;
                }
            }
            else
            {
                arrowNudgeRepeatTimer = 350;
            }

            if (!shouldStep)
                return;

            var dx = (right ? 1f : 0f) - (left ? 1f : 0f);
            var dy = (down ? 1f : 0f) - (up ? 1f : 0f);
            if (dx == 0f && dy == 0f)
                return;

            var container = selectedTarget.AnchorContainer ?? drawable.Parent;
            var baseOffset = selectedTarget.PlacementBaseOffset?.Invoke(placement.Anchor) ?? Vector2.Zero;
            var newOffsetX = MathF.Round(MathHelper.Clamp(placement.OffsetX + dx, -4096f, 4096f));
            var newOffsetY = MathF.Round(MathHelper.Clamp(placement.OffsetY + dy, -4096f, 4096f));
            if (selectedTarget.KeepWithinAnchorContainer && container != null &&
                container.ScreenRectangle.Width > 0 && container.ScreenRectangle.Height > 0)
            {
                var containerRect = container.ScreenRectangle;
                var elementRect = drawable.ScreenRectangle;
                var clampedOffset = SkinV2PlacementConfig.ClampOffsetWithin(
                    new Vector2(containerRect.Width, containerRect.Height),
                    new Vector2(elementRect.Width, elementRect.Height),
                    placement.Anchor,
                    new Vector2(newOffsetX, newOffsetY),
                    baseOffset,
                    round: true);
                newOffsetX = clampedOffset.X;
                newOffsetY = clampedOffset.Y;
            }
            if (newOffsetX == placement.OffsetX && newOffsetY == placement.OffsetY)
                return;

            var changed = false;
            if (newOffsetX != placement.OffsetX)
                changed |= TrySetPlacementProperty(selectedTarget, "OffsetX", newOffsetX);
            if (newOffsetY != placement.OffsetY)
                changed |= TrySetPlacementProperty(selectedTarget, "OffsetY", newOffsetY);
            if (!changed)
                return;

            if (container != null && container != drawable.Parent &&
                host is ISkinV2CustomElementsHost customNudgeHost &&
                customNudgeHost.CustomElementsContainer != null)
            {
                SkinV2CustomElements.ApplyRelativeToTarget(drawable,
                    customNudgeHost.CustomElementsContainer, container,
                    placement.Anchor, newOffsetX, newOffsetY);
            }
            else
            {
                drawable.Alignment = placement.Anchor;
                drawable.Position = new ScalableVector2(baseOffset.X + newOffsetX, baseOffset.Y + newOffsetY);
            }

            if (string.IsNullOrWhiteSpace(selectedTarget.CustomElementId) &&
                host is ISkinV2CustomElementsHost hostWithCustom)
            {
                hostWithCustom.RefreshCustomElementPlacements();
            }

            arrowNudgeInspectorDirty = true;
            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
        }

        private void MoveTargetLayer(bool toFront)
        {
            if (readOnly || selectedTarget == null || selectedTarget.LockLayerToFront ||
                string.IsNullOrWhiteSpace(selectedTarget.PlacementPath))
                return;

            var current = GetTargetPlacement(selectedTarget);
            if (current == null)
                return;

            var layerContainer = selectedTarget.LayerContainer ?? selectedTarget.AnchorContainer;
            var siblings = host.EditorTargets
                .Where(target => target.Id != selectedTarget.Id &&
                                 !target.LockLayerToFront &&
                                 !string.IsNullOrWhiteSpace(target.PlacementPath) &&
                                 ReferenceEquals(target.LayerContainer ?? target.AnchorContainer, layerContainer))
                .Select(target => (Target: target, Placement: GetTargetPlacement(target)))
                .Where(item => item.Placement != null)
                .ToList();

            var targetLayer = toFront
                ? (siblings.Count > 0 ? siblings.Max(item => item.Placement.Layer) : 0) + 1
                : (siblings.Count > 0 ? siblings.Min(item => item.Placement.Layer) : 0) - 1;

            var changed = false;
            if (targetLayer is >= SkinV2PlacementConfig.MinLayer and <= SkinV2PlacementConfig.MaxLayer)
            {
                if (current.Layer != targetLayer)
                    changed = TrySetPlacementProperty(selectedTarget, "Layer", targetLayer);
            }
            else
            {
                // Compact sibling layers back to 0..N when bumping would exceed the configured range.
                var ordered = siblings.OrderBy(item => item.Placement.Layer).ToList();
                var all = toFront
                    ? ordered.Concat(new[] { (Target: selectedTarget, Placement: current) })
                    : new[] { (Target: selectedTarget, Placement: current) }.Concat(ordered);
                var index = 0;
                foreach (var item in all)
                {
                    if (item.Placement.Layer != index)
                        changed |= TrySetPlacementProperty(item.Target, "Layer", index);
                    index++;
                }
            }

            if (!changed)
                return;

            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            previewPending = false;
            ApplyPreview();
            BuildInspector();
        }

        private bool TrySetPlacementProperty(SkinEditorTarget target, string suffix, object value)
        {
            var path = target.PlacementPath + "." + suffix;
            var property = (target.CustomProperties ?? session.Properties).FirstOrDefault(p => p.Path == path);
            if (property == null || !property.TrySetValue(session.Working, value, out _))
                return false;

            invalidPaths.Remove(path);
            invalidText.Remove(path);
            return true;
        }

        private void OnFileDropped(object? sender, string path) =>
            AddScheduledUpdate(() => HandleDroppedImage(path));

        private void HandleDroppedImage(string sourcePath)
        {
            if (readOnly || DialogManager.Dialogs.Count > 0 || IsModalPickerOpen ||
                host is not ISkinV2CustomElementsHost customHost ||
                customHost.CustomElementsContainer == null)
                return;

            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                return;

            var extension = Path.GetExtension(sourcePath);
            if (!SkinEditorAssetCatalog.IsSupportedImageExtension(extension))
                return;

            var root = SkinManager.SkinV2.RootDirectory;
            var fullSource = Path.GetFullPath(sourcePath);
            var rootWithSeparator = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                                    Path.DirectorySeparatorChar;

            string relativePath;
            if (fullSource.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                relativePath = fullSource.Substring(rootWithSeparator.Length).Replace('\\', '/');
            }
            else
            {
                relativePath = GetUniqueCustomAssetPath(root, Path.GetFileNameWithoutExtension(fullSource), extension);
                try
                {
                    var destination = Path.GetFullPath(Path.Combine(root, relativePath));
                    if (!destination.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Invalid custom asset path '{relativePath}'.");

                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(fullSource, destination, false);
                    BeginAssetRefresh(false);
                }
                catch (Exception e)
                {
                    NotificationManager.Show(NotificationLevel.Error, "Failed to copy dropped image: " + e.Message);
                    return;
                }
            }

            PlaceCustomImage(relativePath, Path.GetFileNameWithoutExtension(fullSource), MouseManager.CurrentState.Position);
        }

        private void PlaceCustomImage(string relativePath, string displayName, Vector2 screenPosition)
        {
            if (readOnly || host is not ISkinV2CustomElementsHost customHost ||
                customHost.CustomElementsContainer == null)
                return;

            var container = customHost.CustomElementsContainer;
            var containerRect = container.ScreenRectangle;
            var anchor = containerRect.Width > 0 && containerRect.Height > 0
                ? FindNearestAnchor(containerRect, screenPosition)
                : Alignment.MidCenter;
            var rawOffset = containerRect.Width > 0 && containerRect.Height > 0
                ? screenPosition - GetAnchorPoint(containerRect, anchor)
                : Vector2.Zero;
            if (Math.Abs(rawOffset.X) <= AnchorSnapRadius)
                rawOffset.X = 0;
            if (Math.Abs(rawOffset.Y) <= AnchorSnapRadius)
                rawOffset.Y = 0;

            var existingElements = customHost.GetCustomElements(session.Working);
            var maxLayer = host.EditorTargets
                .Where(target => !target.LockLayerToFront &&
                                 !string.IsNullOrWhiteSpace(target.PlacementPath) &&
                                 ReferenceEquals(target.LayerContainer ?? target.AnchorContainer, container))
                .Select(GetTargetPlacement)
                .Where(placement => placement != null)
                .Select(placement => placement.Layer)
                .DefaultIfEmpty(0)
                .Max();

            var element = new SkinV2CustomImageConfig
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = string.IsNullOrWhiteSpace(displayName) ? Path.GetFileNameWithoutExtension(relativePath) : displayName,
                Image = relativePath,
                Placement = new SkinV2PlacementConfig(anchor, MathF.Round(rawOffset.X), MathF.Round(rawOffset.Y),
                    Math.Min(SkinV2PlacementConfig.MaxLayer, maxLayer + 1))
            };
            existingElements.Add(element);

            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            previewPending = false;
            ApplyPreview();
            var newTarget = GetEditableTargets().FirstOrDefault(target =>
                target.Id == SkinV2CustomElements.GetTargetId(element));
            var keepBrowserOpen = assetBrowserOpen;
            SelectTarget(newTarget!, false);
            if (keepBrowserOpen)
            {
                assetBrowserOpen = true;
                assetPanel.ClearAnimations(AnimationProperty.Y);
                assetPanel.Y = 0;
            }
        }

        private bool UpdateAssetDrag()
        {
            if (readOnly || !IsAssetBrowserOpen || session.FocusedAssetProperty != null ||
                DialogManager.Dialogs.Count > 0 || IsModalPickerOpen ||
                host is not ISkinV2CustomElementsHost)
            {
                assetDrag = null!;
                if (assetDragGhost != null)
                    assetDragGhost.Visible = false;
                return false;
            }

            var mouse = MouseManager.CurrentState;
            var mousePos = mouse.Position;

            if (assetDrag == null)
            {
                if (!MouseManager.IsUniquePress(MouseButton.Left) ||
                    folderDropdown?.Opened == true ||
                    hierarchyWindow?.IsPointerOverWindow == true ||
                    assetScroll == null || !assetScroll.IsHovered())
                    return false;

                var hit = assetButtons.Values.FirstOrDefault(button =>
                    !button.IsDisposed && button.Visible && button.IsHovered());
                if (hit == null)
                    return false;

                assetDrag = new AssetDragState(hit.Asset, mousePos, hit.ThumbnailTexture);
                PointerCaptured = true;
                return false;
            }

            var delta = mousePos - assetDrag.StartMouse;
            if (!assetDrag.Active && delta.Length() >= DragThreshold)
                assetDrag.Active = true;

            if (assetDrag.Active)
            {
                PointerCaptured = true;
                var texture = assetDrag.PreviewTexture ?? UserInterface.NoPreviewImage;
                var scale = Math.Min(1f, Math.Min(160f / Math.Max(1, texture.Width), 120f / Math.Max(1, texture.Height)));
                var width = Math.Max(1, texture.Width * scale);
                var height = Math.Max(1, texture.Height * scale);
                assetDragGhost.Image = texture;
                assetDragGhost.Size = new ScalableVector2(width, height);
                assetDragGhost.Position = new ScalableVector2(mousePos.X - width / 2f, mousePos.Y - height / 2f);
                assetDragGhost.Visible = true;
            }

            if (mouse.LeftButton == ButtonState.Released)
            {
                var finished = assetDrag;
                assetDrag = null!;
                assetDragGhost.Visible = false;

                if (finished.Active)
                {
                    var overAssetPanel = assetPanel.ScreenRectangle.Contains(mousePos);
                    var overInspector = editorPanel.ScreenRectangle.Contains(mousePos);
                    var overHierarchy = hierarchyWindow?.IsOpen == true &&
                                        hierarchyWindow.WindowBounds.Contains(mousePos);
                    if (!overAssetPanel && !overInspector && !overHierarchy)
                        PlaceCustomImage(finished.Asset.RelativePath,
                            Path.GetFileNameWithoutExtension(finished.Asset.Name), mousePos);

                    return true;
                }
            }

            return assetDrag?.Active == true;
        }

        private sealed class AssetDragState
        {
            public SkinEditorAsset Asset { get; }
            public Vector2 StartMouse { get; }
            public Texture2D PreviewTexture { get; }
            public bool Active { get; set; }

            public AssetDragState(SkinEditorAsset asset, Vector2 startMouse, Texture2D previewTexture)
            {
                Asset = asset;
                StartMouse = startMouse;
                PreviewTexture = previewTexture;
            }
        }

        private string GetUniqueCustomAssetPath(string skinRoot, string rawName, string extension)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var clean = new string((rawName ?? "image").Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
            if (string.IsNullOrWhiteSpace(clean))
                clean = "image";

            var candidate = $"Custom/{clean}{extension.ToLowerInvariant()}";
            var suffix = 2;
            while (File.Exists(Path.Combine(skinRoot, candidate)))
            {
                candidate = $"Custom/{clean}-{suffix++}{extension.ToLowerInvariant()}";
            }

            return candidate;
        }

        private void SetCustomElementAnchorTo(SkinV2CustomImageConfig element, string newAnchorTo,
            ISkinV2CustomElementsHost anchorHost)
        {
            if (readOnly || element == null)
                return;

            var normalized = string.IsNullOrWhiteSpace(newAnchorTo) ? string.Empty : newAnchorTo;
            if (string.Equals(element.AnchorTo ?? string.Empty, normalized, StringComparison.Ordinal))
                return;

            var currentDrawable = ResolveAnchorDrawable(selectedTarget, true);
            var currentRect = currentDrawable != null && IsPreviewDrawableVisible(currentDrawable)
                ? (RectangleF?)currentDrawable.ScreenRectangle
                : null;
            Drawable newContainer = anchorHost.CustomElementsContainer;
            if (!string.IsNullOrEmpty(normalized))
            {
                anchorHost.RevealCustomAnchorTarget(normalized);
                var match = anchorHost.GetCustomAnchorTargets()
                    .FirstOrDefault(item => string.Equals(item.Id, normalized, StringComparison.Ordinal));
                if (match.Drawable != null)
                    newContainer = match.Drawable;
            }

            if (currentRect.HasValue && newContainer != null &&
                newContainer.ScreenRectangle.Width > 0 && newContainer.ScreenRectangle.Height > 0)
            {
                var elementRect = currentRect.Value;
                var newRect = newContainer.ScreenRectangle;
                var offset = GetAnchorPoint(elementRect, element.Placement.Anchor) -
                             GetAnchorPoint(newRect, element.Placement.Anchor);
                element.Placement.OffsetX = MathF.Round(MathHelper.Clamp(offset.X, -4096f, 4096f));
                element.Placement.OffsetY = MathF.Round(MathHelper.Clamp(offset.Y, -4096f, 4096f));
            }

            element.AnchorTo = normalized;
            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            previewPending = false;
            ApplyPreview();
            BuildInspector();
        }

        private void RemoveSelectedCustomElement()
        {
            if (readOnly || string.IsNullOrWhiteSpace(selectedTarget?.CustomElementId) ||
                host is not ISkinV2CustomElementsHost customHost)
                return;

            var removeId = selectedTarget.CustomElementId;
            var elements = customHost.GetCustomElements(session.Working);
            var match = elements.FirstOrDefault(item => SkinV2CustomElements.GetTargetId(item) == removeId);
            if (match == null)
                return;

            ClearInvalidPrefix(removeId + ".");
            elements.Remove(match);
            SelectTarget(null!, false);
            session.RefreshDirtyState();
            session.HasInvalidInput = invalidPaths.Count > 0;
            RefreshSaveState();
            previewPending = false;
            ApplyPreview();
        }

        private static Alignment FindNearestAnchor(RectangleF containerRect, Vector2 point)
        {
            var best = Alignment.MidCenter;
            var bestDistance = float.MaxValue;
            foreach (var anchor in AllAnchors)
            {
                var distance = Vector2.DistanceSquared(GetAnchorPoint(containerRect, anchor), point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = anchor;
                }
            }

            return best;
        }

        private sealed class PlacementDragState
        {
            public SkinEditorTarget Target { get; }
            public Drawable Drawable { get; }
            public Drawable Container { get; }
            public Vector2 StartMouse { get; }
            public RectangleF StartElementRect { get; }
            public Alignment StartAlignment { get; }
            public Vector2 StartPosition { get; }
            public Alignment CurrentAnchor { get; set; }
            public float CurrentOffsetX { get; set; }
            public float CurrentOffsetY { get; set; }
            public bool Active { get; set; }

            public PlacementDragState(SkinEditorTarget target, Drawable drawable, Drawable container,
                Vector2 startMouse, RectangleF startElementRect, Alignment startAnchor,
                float startOffsetX, float startOffsetY, Alignment startAlignment, Vector2 startPosition)
            {
                Target = target;
                Drawable = drawable;
                Container = container;
                StartMouse = startMouse;
                StartElementRect = startElementRect;
                StartAlignment = startAlignment;
                StartPosition = startPosition;
                CurrentAnchor = startAnchor;
                CurrentOffsetX = startOffsetX;
                CurrentOffsetY = startOffsetY;
            }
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
                !IsOverFolderMenu && !hierarchyWindow.IsPointerOverWindow && !assetPanel.IsHovered())
            {
                var offset = mouse.Position - new Vector2(editorPanel.X, editorPanel.Y);
                var minDragX = lockButton?.Visible == true ? 128 : 88;
                if (offset.Y < 54 && offset.X >= minDragX && offset.X < saveButton.X)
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
            focusedAssetTextbox = null!;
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
            if (!selectedTarget.LockLayerToFront &&
                !string.IsNullOrWhiteSpace(selectedTarget.PlacementPath) &&
                GetTargetPlacement(selectedTarget) != null)
            {
                const float buttonGap = 8;
                var buttonWidth = (InspectorRowWidth - buttonGap) / 2f;
                var backButton = CreateInspectorButton("Send to Back", y, () => MoveTargetLayer(false),
                    buttonWidth, 0);
                backButton.IsClickable = !readOnly;
                var frontButton = CreateInspectorButton("Bring to Front", y, () => MoveTargetLayer(true),
                    buttonWidth, buttonWidth + buttonGap);
                frontButton.IsClickable = !readOnly;
                y += 44;
            }
            if (!string.IsNullOrWhiteSpace(selectedTarget.CustomElementId))
            {
                var removeButton = CreateInspectorButton("Remove Element", y, RemoveSelectedCustomElement,
                    InspectorRowWidth, 0);
                removeButton.Tint = new Color(180, 56, 62);
                removeButton.IsClickable = !readOnly;
                y += 46;

                if (host is ISkinV2CustomElementsHost anchorHost)
                {
                    var element = anchorHost.GetCustomElements(session.Working)
                        .FirstOrDefault(item => SkinV2CustomElements.GetTargetId(item) == selectedTarget.CustomElementId);
                    var anchorTargets = anchorHost.GetCustomAnchorTargets();
                    if (element != null && anchorTargets.Count > 0)
                    {
                        AddInspectorText("Anchor To", y, MutedColor, 13);
                        y += 18;
                        var options = new List<DropdownOption<string>>
                        {
                            new(string.Empty, "Screen")
                        };
                        foreach (var (targetId, targetLabel, _) in anchorTargets)
                            options.Add(new(targetId, targetLabel));

                        var currentAnchorTo = string.IsNullOrWhiteSpace(element.AnchorTo) ? string.Empty : element.AnchorTo;
                        var anchorDropdown = new V2Dropdown<string>(InspectorRowWidth, new Bindable<string>(currentAnchorTo),
                            options, FontManager.GetWobbleFont(Fonts.InterSemiBold), new SkinV2DropdownConfig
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
                            Y = y
                        };
                        anchorDropdown.OptionSelected += (_, args) =>
                            SetCustomElementAnchorTo(element, args.Option.Value, anchorHost);
                        AddInspectorDrawable(anchorDropdown);
                        y += 46;
                    }
                }
            }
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
            var allProperties = GetTargetProperties(selectedTarget);
            var properties = allProperties
                .Where(property => property.IsVisible(session.Working))
                .Where(property => !IsHiddenAnimationProperty(selectedTarget, property))
                .Where(property => !IsLockedLayerProperty(selectedTarget, property))
                .ToArray();
            ClearHiddenInvalidInputs(allProperties, properties);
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
            lastInspectorVisibilityContent = null!;
            UpdateInspectorVisibility();
        }

        private void ClearHiddenInvalidInputs(
            IReadOnlyList<SkinEditorProperty> allProperties,
            IReadOnlyList<SkinEditorProperty> visibleProperties)
        {
            if (invalidPaths.Count == 0 || allProperties == null)
                return;

            var visibleSet = new HashSet<string>(visibleProperties.Select(x => x.Path), StringComparer.Ordinal);
            var removed = false;
            foreach (var property in allProperties)
            {
                if (visibleSet.Contains(property.Path))
                    continue;

                if (property.IsGradientStops)
                {
                    var prefix = property.Path + "[";
                    foreach (var path in invalidPaths.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
                    {
                        removed |= invalidPaths.Remove(path);
                        invalidText.Remove(path);
                    }
                }
                else if (invalidPaths.Remove(property.Path))
                {
                    invalidText.Remove(property.Path);
                    removed = true;
                }
            }

            if (removed)
            {
                session.HasInvalidInput = invalidPaths.Count > 0;
                RefreshSaveState();
            }
        }

        private IEnumerable<string> GetInspectorErrors()
        {
            foreach (var property in inspectorProperties)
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

            if (inspectorViewport.IsHovered() && !IsOverInspectorMenu && !IsOverFolderMenu && hierarchyWindow?.IsPointerOverWindow != true)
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
                else if (drawable is V2Dropdown<string> stringDropdown)
                    stringDropdown.SetInteractionEnabled(visible && !readOnly);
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
                    SkinV2AnimationLoopMode.PingPong => "Ping-pong",
                    _ => option.ToString()!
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
            RoundedButton swatch = null!;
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
                    OpenAssetBrowser();
                    assetBrowserOpen = false;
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
                    SkinV2Color.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)!),
                    picked =>
                    {
                        textbox.SetAppliedText(picked);
                        CommitText(property, picked);
                        if (!invalidPaths.Contains(property.Path))
                            SetColorSwatchValue(swatch!, SkinV2Color.Parse(picked));
                    }, property.Path != "Shared.Brand.AccentColor" &&
                       property.Attribute<SkinColorAttribute>()?.AllowAlpha != false);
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

            Texture2D previewTexture = null!;
            var stops = CurrentStops(property);
            previewTexture = CreateGradientPreviewTexture(stops, innerWidth, innerHeight);
            inspectorTextures.Add(previewTexture);

            Sprite previewSprite = null!;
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
                    previewSprite!.Image = updated;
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
            RoundedButton swatch = null!;
            swatch = new RoundedButton((sender, args) =>
            {
                gradientPicker.Close();
                CaptureButtonClickability();
                colorPicker.Open(swatch!.Tint, picked =>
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

            var defaultValue = property.GetDefaultValue(session.Defaults);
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
            var wasAnimated = IsAnimatedCustomTarget(selectedTarget!);
            host.ApplySkinEditorPreview(session.Working);
            var editableTargets = GetEditableTargets();
            selectedTarget = (selectedId == null ? null : editableTargets.FirstOrDefault(x => x.Id == selectedId))!;
            selectedPreviewDrawable = null!;
            NotifyTargetSelected(false);
            if (selectedTarget != null && wasAnimated != IsAnimatedCustomTarget(selectedTarget))
                BuildInspector();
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

            RebuildFolderDropdown();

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
            assetScanTask = null!;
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

            selectedFolder = string.Empty;
            RebuildFolderDropdown();
            RefreshAssetBreadcrumb();
            BuildAssetButtons();
            if (reloadTextures)
            {
                skin.InvalidateTextureCache();
                QueuePreview();
            }
        }

        private void RebuildFolderDropdown()
        {
            if (folderDropdown != null)
            {
                folderDropdown.CloseImmediately();
                folderDropdown.Destroy();
            }

            var folderEntries = new[] { string.Empty }
                .Concat(assets.Select(x => x.Folder)
                    .Where(x => !string.IsNullOrEmpty(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                .Select(folder => (DropdownEntry<string>) new DropdownOption<string>(
                    folder,
                    string.IsNullOrEmpty(folder)
                        ? LocalizationManager.Get("SkinEditor_AllFolders")
                        : folder))
                .ToList();

            folderDropdown = new V2Dropdown<string>(260, new Bindable<string>(selectedFolder), folderEntries,
                FontManager.GetWobbleFont(Fonts.InterSemiBold), new SkinV2DropdownConfig
                {
                    Height = 34,
                    ItemHeight = 34,
                    FontSize = 14,
                    TriggerColor = SkinV2Color.ToHexAlpha(FieldColor),
                    HoverColor = "#354451FF",
                    SelectedItemColor = "#6B83B2FF",
                    CornerRadius = 5
                }, inspectorMenus)
            {
                Parent = assetPanel,
                Group = assetDropdowns,
                X = 272,
                Y = 48
            };
            folderDropdown.OptionSelected += (_, args) =>
            {
                selectedFolder = args.Option.Value;
                RefreshAssetBreadcrumb();
                BuildAssetButtons();
            };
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
        }

        private void BuildNextAssetButtons()
        {
            if (!IsAssetBrowserOpen)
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
            if (!IsAssetBrowserOpen)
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
            CancelPlacementDrag();
            CancelResizeDrag();
            Size = new ScalableVector2(lastWidth, lastHeight);
            if (anchorGuide != null)
                anchorGuide.Size = Size;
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
            assetPanel.Y = IsAssetBrowserOpen ? 0 : assetPanel.Height;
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
                string initialText = "", string placeholderText = "", Action<string> onApply = null!)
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
            public SkinEditorAsset Asset => asset;
            public Texture2D ThumbnailTexture => thumbnail?.Image!;
            private readonly Action<SkinEditorAssetButton> requestThumbnailLoad;
            private readonly Sprite thumbnail;
            private Task<byte[]?> thumbnailReadTask = null!;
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
                thumbnailReadTask = null!;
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
