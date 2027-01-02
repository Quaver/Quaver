using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Quaver.Shared.Assets;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Assets;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;
using Wobble.Window;

namespace Quaver.Shared.Graphics.Form.Dropdowns
{
    public enum DropdownSelectionMode
    {
        Single,
        Multiple,
        Action
    }

    public abstract class DropdownEntry<T>
    {
    }

    public sealed class DropdownOption<T> : DropdownEntry<T>
    {
        public T Value { get; }

        public string Label { get; }

        public string ShortLabel { get; }

        public Color? TextColor { get; }
        public TextureRegion? Icon { get; }
        public string Tooltip { get; }

        public DropdownOption(T value, string label, Color? textColor = null, string shortLabel = null!,
            TextureRegion? icon = null, string tooltip = null!)
        {
            Value = value;
            TextColor = textColor;
            Label = label ?? string.Empty;
            ShortLabel = shortLabel;
            Icon = icon;
            Tooltip = tooltip;
        }
        
        public DropdownOption(T value, string label, Texture2D icon, string shortLabel = null!)
            : this(value, label, null, shortLabel, icon == null ? (TextureRegion?) null : new TextureRegion(icon, icon.Bounds))
        {
        }
    }

    public sealed class DropdownDivider<T> : DropdownEntry<T>
    {
    }

    public sealed class DropdownOptionEventArgs<T> : EventArgs
    {
        public DropdownOption<T> Option { get; }

        public bool Selected { get; }

        public DropdownOptionEventArgs(DropdownOption<T> option, bool selected = true)
        {
            Option = option;
            Selected = selected;
        }
    }

    public abstract class V2DropdownBase : Container
    {
        public event EventHandler? ValueEdited;

        internal DropdownGroup Group { get; init; } = V2DropdownRegistry.Shared;

        public Func<bool> CanSelect { get; set; } = null!;

        public bool Opened { get; protected set; }
        public abstract void Open();

        internal abstract Drawable EditorMenuSurface { get; }
        internal abstract Drawable EditorScrollbarSurface { get; }

        protected V2DropdownBase()
        {
        }

        protected void NotifyValueEdited() => ValueEdited?.Invoke(this, EventArgs.Empty);

        internal abstract void CloseImmediatelyFromRegistry();

        internal abstract void SetExternalAlphaInternal(float alpha);

        internal abstract void SetTriggerColorInternal(Color color);

        internal abstract void SetTextColorInternal(Color color);
    }

    internal static class V2DropdownRegistry
    {
        internal static DropdownGroup Shared { get; } = new();
        internal static V2DropdownBase ActiveDropdown => Shared.ActiveDropdown;
        internal static bool HasActiveDropdown => ActiveDropdown != null;
        internal static void CloseActive() => ActiveDropdown?.CloseImmediatelyFromRegistry();
    }

    internal sealed class DropdownGroup
    {
        internal V2DropdownBase ActiveDropdown { get; private set; } = null!;

        public void Activate(V2DropdownBase dropdown)
        {
            if (ActiveDropdown != null && ActiveDropdown != dropdown)
                ActiveDropdown.CloseImmediatelyFromRegistry();

            ActiveDropdown = dropdown;
        }

        public void Deactivate(V2DropdownBase dropdown)
        {
            if (ActiveDropdown == dropdown)
                ActiveDropdown = null!;
        }
    }

    /// <summary>
    ///     Shared V2 dropdown menu. Selectors keep a trigger in their owner's layout; action menus
    ///     use a triggerless anchor. Both draw their options in the caller-provided overlay host.
    /// </summary>
    public class V2Dropdown<T> : V2DropdownBase
    {
        private const int MinimumMenuHeight = 1;
        private const float DisabledOpacity = 0.4f;
        // ButtonManager resolves overlapping buttons from the lowest depth first. Keep transient
        // menu rows ahead of controls underneath the menu, even when their rectangles overlap.
        private const int OpenMenuButtonDepth = int.MinValue;

        private IReadOnlyList<DropdownEntry<T>> Entries { get; }

        private Bindable<T> Value { get; } = null!;

        private HashSet<T> SelectedValues { get; }

        private WobbleFontStore Font { get; }

        private SkinV2DropdownConfig Config { get; }

        private Container OverlayHost { get; }

        private DropdownTrigger Trigger { get; } = null!;

        private IDisposable TriggerTooltipRegistration { get; set; } = null!;

        private string TriggerTooltipText { get; set; } = null!;

        private Container OpenTooltip { get; set; } = null!;

        private Container Menu { get; set; } = null!;

        private HorizontalClippingContainer MenuClip { get; set; } = null!;

        private ScrollContainer MenuScroll { get; set; } = null!;

        internal override Drawable EditorMenuSurface => MenuScroll;
        internal override Drawable EditorScrollbarSurface => MenuScroll?.Scrollbar!;

        private List<V2DropdownOptionButton> OptionButtons { get; } =
            new List<V2DropdownOptionButton>();

        private List<Sprite> EntryDividers { get; } = new List<Sprite>();

        private bool OpensDown { get; set; }

        private bool IsClosing { get; set; }

        private bool IsOpening { get; set; }

        private bool CloseImmediatelyRequested { get; set; }

        private bool IgnoreOpeningClick { get; set; }

        private float RequestedMenuHeight { get; set; }

        private float TargetMenuHeight { get; set; }

        private int OptionCount { get; set; }

        private bool? OptionCornerRadiiOpenDown { get; set; }


        private float ExternalAlpha { get; set; } = 1;

        private bool InteractionEnabled { get; set; } = true;

        private TextureRegion? SummaryIcon { get; set; }

        private bool SquareLeftTriggerCorners { get; set; }

        public DropdownSelectionMode SelectionMode { get; }


        public int MaxVisibleItems { get; set; }

        public string EmptySelectionText { get; set; } = string.Empty;

        private Func<IReadOnlyList<DropdownOption<T>>, string> _summaryFormatter = null!;

        public Func<IReadOnlyList<DropdownOption<T>>, string> SummaryFormatter
        {
            get => _summaryFormatter;
            set
            {
                _summaryFormatter = value;
                RefreshTrigger();
            }
        }

        public bool ShowSelectedCheckmark { get; set; }

        private string _dropdownTooltip = null!;

        public string DropdownTooltip
        {
            get => _dropdownTooltip;
            set
            {
                _dropdownTooltip = value;
                RefreshTrigger();
            }
        }

        public event EventHandler<DropdownOptionEventArgs<T>>? OptionSelected;

        public event EventHandler? SelectionChanged;

        public IReadOnlyCollection<T> SelectedItems => SelectedValues;

        public V2Dropdown(float width, Bindable<T> value, IReadOnlyList<DropdownEntry<T>> entries,
            WobbleFontStore font, SkinV2DropdownConfig config, Container overlayHost,
            TextureRegion? selectedIcon = null)
            : this(width, entries, font, config, overlayHost, DropdownSelectionMode.Single,
                selectedIcon, null!)
        {
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Value.ValueChanged += OnValueChanged;
            RefreshTrigger();
        }

        public V2Dropdown(float width, IReadOnlyList<DropdownEntry<T>> entries,
            IEnumerable<T> selectedValues, WobbleFontStore font, SkinV2DropdownConfig config,
            Container overlayHost, TextureRegion? selectedIcon = null)
            : this(width, entries, font, config, overlayHost, DropdownSelectionMode.Multiple,
                selectedIcon, selectedValues)
        {
            RefreshTrigger();
        }

        protected V2Dropdown(float width, IReadOnlyList<DropdownEntry<T>> entries,
            WobbleFontStore font, SkinV2DropdownConfig config, Container overlayHost)
            : this(width, entries, font, config, overlayHost, DropdownSelectionMode.Action,
                null, null!)
        {
        }

        private V2Dropdown(float width, IReadOnlyList<DropdownEntry<T>> entries,
            WobbleFontStore font, SkinV2DropdownConfig config, Container overlayHost,
            DropdownSelectionMode selectionMode, TextureRegion? selectedIcon,
            IEnumerable<T> selectedValues)
        {
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));
            if (entries.Count == 0)
                throw new ArgumentException("A dropdown must contain at least one entry.", nameof(entries));
            if (font == null)
                throw new ArgumentNullException(nameof(font));
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            if (overlayHost == null)
                throw new ArgumentNullException(nameof(overlayHost));

            Entries = entries;
            Font = font;
            Config = config;
            OverlayHost = overlayHost;
            SelectionMode = selectionMode;
            SummaryIcon = selectedIcon;
            SelectedValues = new HashSet<T>(selectedValues ?? Array.Empty<T>());
            MaxVisibleItems = config.DefaultMaxVisibleItems;

            Size = new ScalableVector2(width, selectionMode == DropdownSelectionMode.Action ? 0 : config.Height);
            if (selectionMode != DropdownSelectionMode.Action)
            {
                Trigger = new DropdownTrigger(null!)
                {
                    Parent = this,
                    Size = Size,
                    Depth = -1,
                    PerformHoverFade = true
                };
                Trigger.Configure(Font, config);
                Trigger.Clicked += OnTriggerClicked;
            }
        }

        public override void Update(GameTime gameTime)
        {
            if (Opened && !DialogManager.IsInputAllowed(OverlayHost))
                CloseImmediatelyInternal();

            base.Update(gameTime);

            if (IsOpening && Menu != null && Menu.Height >= TargetMenuHeight - 0.5f)
                IsOpening = false;

            if (Trigger != null)
            {
                ApplyTriggerInteractionState();
            }

            if (Menu == null)
                return;

            if (CloseImmediatelyRequested || IsClosing && Menu.Height <= MinimumMenuHeight)
            {
                DestroyMenu();
                return;
            }

            RefreshMenuLayout();
            MenuScroll.InputEnabled = IsMenuScrollInputAllowed();
            RefreshMenuVisibility();

            if (IgnoreOpeningClick)
            {
                IgnoreOpeningClick = false;
                return;
            }

            var outsideClick = MouseManager.IsUniqueClick(MouseButton.Left) ||
                               SelectionMode == DropdownSelectionMode.Action &&
                               MouseManager.IsUniqueClick(MouseButton.Right);
            if (outsideClick &&
                (Trigger == null || !Contains(Trigger.ScreenRectangle, MouseManager.CurrentState.Position)) &&
                !Contains(Menu.ScreenRectangle, MouseManager.CurrentState.Position))
                Close();
        }

        public override void Destroy()
        {
            if (Value != null)
                Value.ValueChanged -= OnValueChanged;

            ClearTriggerTooltip();
            Group.Deactivate(this);
            DestroyMenu();
            base.Destroy();
        }

        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();
            if (Trigger == null)
                return;

            Trigger.Size = Size;
            RefreshTrigger();
            if (Menu != null)
                RefreshMenuLayout();
        }

        public override void Open()
        {
            if (Opened || !InteractionEnabled || !DialogManager.IsInputAllowed(OverlayHost) ||
                ExternalAlpha <= 0.001f)
                return;

            Group.Activate(this);
            BringOverlayHostToFront();
            DestroyMenu();
            ClearTriggerTooltip();
            Opened = true;
            IsClosing = false;
            CloseImmediatelyRequested = false;
            IgnoreOpeningClick = SelectionMode == DropdownSelectionMode.Action;
            CreateMenu();
            if (Trigger != null)
            {
                Trigger.SetOpened(true, Config.AnimationDurationMilliseconds);
                Trigger.IsClickable = true;
                Trigger.IsInteractionEnabled = true;
            }
        }

        private void BringOverlayHostToFront()
        {
            // Drawable.Draw() follows the parent's child insertion order and updates DrawOrder
            // after the draw has already happened. Re-assigning the same parent moves the
            // explicitly supplied overlay host to the end of its sibling list, which makes the
            // transient menu render above the screen content regardless of when the host was
            // created.
            var parent = OverlayHost.Parent;
            if (parent != null)
                OverlayHost.Parent = parent;
        }

        public void Close(int time = -1)
        {
            if (Menu == null)
            {
                Opened = false;
                if (Trigger != null)
                {
                    Trigger.SetOpened(false, time);
                }

                Group.Deactivate(this);
                RefreshTrigger();
                return;
            }

            if (time < 0)
                time = Config.AnimationDurationMilliseconds;

            Opened = false;
            if (Trigger != null)
            {
                Trigger.SetOpened(false, time);
            }

            Group.Deactivate(this);
            if (Trigger != null)
            {
                Trigger.IsClickable = false;
                Trigger.IsInteractionEnabled = false;
            }
            IsOpening = false;

            if (time <= 0)
            {
                CloseImmediatelyInternal();
                return;
            }

            IsClosing = true;
            CloseImmediatelyRequested = false;
            Menu.ClearAnimations();
            Menu.ChangeHeightTo(MinimumMenuHeight, Easing.InCubic, time);
            FadeMenuTo(0, time);
            RefreshTrigger();
        }

        public void CloseImmediately()
        {
            CloseImmediatelyInternal();
        }

        internal override void CloseImmediatelyFromRegistry()
        {
            CloseImmediatelyInternal();
        }

        public void SetSummaryIcon(TextureRegion? icon)
        {
            SummaryIcon = icon;
            RefreshTrigger();
        }

        public void SetSquareLeftTriggerCorners(bool square)
        {
            SquareLeftTriggerCorners = square;
            if (Trigger != null)
                Trigger.CornerRadii = GetTriggerRadii();

            PositionOpenTooltip();
        }

        public void SetSelected(T value, bool selected, bool invokeEvent = true)
        {
            if (SelectionMode != DropdownSelectionMode.Multiple)
                throw new InvalidOperationException("SetSelected is only valid for multi-select dropdowns.");

            var changed = selected ? SelectedValues.Add(value) : SelectedValues.Remove(value);
            if (!changed)
                return;

            RefreshTrigger();
            RefreshOptionButtons();
            if (invokeEvent)
                SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SetExternalAlpha(float alpha)
        {
            ExternalAlpha = MathHelper.Clamp(alpha, 0, 1);
            if (ExternalAlpha <= 0.001f && Menu != null)
                CloseImmediatelyInternal();

            ApplyTriggerInteractionState();
        }

        public void SetInteractionEnabled(bool enabled)
        {
            InteractionEnabled = enabled;
            if (!enabled && Menu != null)
                CloseImmediatelyInternal();

            ApplyTriggerInteractionState();
        }

        internal override void SetExternalAlphaInternal(float alpha) => SetExternalAlpha(alpha);

        internal override void SetTriggerColorInternal(Color color)
        {
            Config.TriggerColor = SkinV2Color.ToHexAlpha(color);
            Trigger.Tint = color;
        }

        internal override void SetTextColorInternal(Color color)
        {
            Config.TextColor = SkinV2Color.ToHexAlpha(color);

            RefreshTrigger();
            RefreshOptionButtons();
        }

        private void ToggleMenu()
        {
            if (Opened)
                Close();
            else
                Open();
        }

        private void OnTriggerClicked(object? sender, EventArgs args)
        {
            if (!InteractionEnabled || ExternalAlpha <= 0.001f)
                return;

            ToggleMenu();
        }

        private void ApplyTriggerInteractionState()
        {
            if (Trigger == null)
                return;

            var acceptsInput = InteractionEnabled && ExternalAlpha > 0.001f && !IsClosing;
            Trigger.ExternalAlpha = ExternalAlpha * (InteractionEnabled ? 1 : DisabledOpacity);
            Trigger.IsInteractionEnabled = acceptsInput;
            Trigger.IsClickable = acceptsInput;
        }

        private void OnValueChanged(object? sender, BindableValueChangedEventArgs<T> args)
        {
            RefreshTrigger();
            RefreshOptionButtons();
        }

        private void CreateMenu()
        {
            Menu = new Container
            {
                Parent = OverlayHost,
                Size = new ScalableVector2(Width, MinimumMenuHeight),
                DrawOrder = 1000
            };

            if (!string.IsNullOrWhiteSpace(DropdownTooltip))
                CreateOpenTooltip();

            var contentWidth = Math.Max(1, Width);
            MenuClip = new HorizontalClippingContainer
            {
                Parent = Menu,
                Size = new ScalableVector2(contentWidth, 1),
                UsePreviousSpriteBatchOptions = true
            };

            MenuScroll = new DropdownScrollContainer(new ScalableVector2(contentWidth, 1),
                new ScalableVector2(contentWidth, 1),
                IsMenuScrollInputAllowed, IsMenuMouseWheelCaptureActive)
            {
                Parent = MenuClip,
                Tint = Color.Transparent,
                InputEnabled = false,
                AllowScrollbarDragging = true,
                AllowMiddleMouseDragging = false,
                Alpha = 0
            };
            MenuScroll.Scrollbar.Width = Config.ScrollbarWidth;
            MenuScroll.Scrollbar.Tint = SkinV2Color.Parse(Config.ScrollbarColor);
            MenuScroll.Scrollbar.Visible = false;

            var y = 0f;
            var optionCount = 0;
            for (var i = 0; i < Entries.Count; i++)
            {
                var option = Entries[i] as DropdownOption<T>;
                if (option != null)
                {
                    var button = CreateOptionButton(option);
                    button.Position = new ScalableVector2(0, y);
                    button.Size = new ScalableVector2(contentWidth, Config.ItemHeight);
                    MenuScroll.AddContainedDrawable(button);
                    OptionButtons.Add(button);
                    y += Config.ItemHeight;
                    optionCount++;
                }
                else
                {
                    var divider = new Sprite
                    {
                        Parent = MenuScroll.ContentContainer,
                        Position = new ScalableVector2(Config.DividerInset, y),
                        Size = new ScalableVector2(Math.Max(1, contentWidth - Config.DividerInset * 2),
                            Config.DividerThickness),
                        Image = WobbleAssets.WhiteBox,
                        Tint = SkinV2Color.Parse(Config.DividerColor),
                        Alpha = 0
                    };
                    MenuScroll.AddContainedDrawable(divider);
                    EntryDividers.Add(divider);
                    y += Config.DividerThickness;
                }

                if (i < Entries.Count - 1)
                    y += Config.ItemSpacing;
            }

            MenuScroll.ContentContainer.Height = Math.Max(1, y);
            OptionCount = optionCount;
            RequestedMenuHeight = CalculateTargetMenuHeight(y, optionCount);
            TargetMenuHeight = RequestedMenuHeight;
            Menu.Height = MinimumMenuHeight;
            IsOpening = true;
            RefreshMenuLayout(false);

            var duration = Math.Max(1, Config.AnimationDurationMilliseconds);
            Menu.ChangeHeightTo((int)TargetMenuHeight, Easing.OutQuint, duration);
            FadeMenuTo(1, duration);

            for (var i = 0; i < OptionButtons.Count; i++)
            {
                var button = OptionButtons[i];
                button.Alpha = 0;
                button.FadeTo(1, Easing.OutQuint, duration + i * 12);
            }

            foreach (var divider in EntryDividers)
                divider.FadeTo(1, Easing.OutQuint, duration);
        }

        private V2DropdownOptionButton CreateOptionButton(DropdownOption<T> option)
        {
            var selected = IsSelected(option);
            var button = new V2DropdownOptionButton(option, Config)
            {
                Parent = MenuScroll.ContentContainer,
                Tint = SkinV2Color.Parse(selected ? Config.SelectedItemColor : Config.ItemColor),
                Depth = OpenMenuButtonDepth,
                IsClickable = true,
                IsInteractionEnabled = true,
                CornerRadius = 0,
                PerformHoverFade = false
            };
            button.SetViewportHitTest(() => MenuScroll != null &&
                Contains(MenuScroll.ScreenRectangle, MouseManager.CurrentState.Position));
            button.Clicked += (sender, args) => OnOptionClicked(option);
            button.Configure(Font, Config, selected, ShowSelectedCheckmark);
            return button;
        }

        private void OnOptionClicked(DropdownOption<T> option)
        {
            if (!Opened || IsClosing || CanSelect?.Invoke() == false)
                return;

            if (SelectionMode == DropdownSelectionMode.Multiple)
            {
                var selected = !SelectedValues.Contains(option.Value);
                if (selected)
                    SelectedValues.Add(option.Value);
                else
                    SelectedValues.Remove(option.Value);

                RefreshTrigger();
                RefreshOptionButtons();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
                OptionSelected?.Invoke(this, new DropdownOptionEventArgs<T>(option, selected));
                NotifyValueEdited();
                return;
            }

            if (SelectionMode == DropdownSelectionMode.Action)
            {
                Close(0);
                OptionSelected?.Invoke(this, new DropdownOptionEventArgs<T>(option));
                return;
            }

            Close(0);
            if (EqualityComparer<T>.Default.Equals(Value.Value, option.Value))
                return;

            Value.Value = option.Value;
            OptionSelected?.Invoke(this, new DropdownOptionEventArgs<T>(option));
            NotifyValueEdited();
        }

        private void RefreshTrigger()
        {
            if (Trigger == null)
                return;

            var selected = GetSelectedOptions();
            var label = GetSummaryLabel(selected);
            var icon = SummaryIcon;
            if (icon == null && selected.Count == 1)
                icon = selected[0].Icon;
            var textColor = selected.Count == 1 ? selected[0].TextColor : null;

            Trigger.SetContent(label, icon, Config, textColor);
            Trigger.CornerRadii = GetTriggerRadii();
            UpdateTriggerTooltip(selected);
        }

        private void UpdateTriggerTooltip(IReadOnlyList<DropdownOption<T>> selected)
        {
            var hasDropdownTooltip = !string.IsNullOrWhiteSpace(DropdownTooltip);
            var tooltip = !Opened
                ? (hasDropdownTooltip
                    ? DropdownTooltip
                    : SelectionMode == DropdownSelectionMode.Single && selected.Count == 1
                        ? selected[0].Tooltip
                        : null)
                : null;

            if (string.IsNullOrWhiteSpace(tooltip))
            {
                ClearTriggerTooltip();
                return;
            }

            if (TriggerTooltipRegistration != null && TriggerTooltipText == tooltip)
                return;

            ClearTriggerTooltip();
            TriggerTooltipText = tooltip;
            TriggerTooltipRegistration = Trigger.AddTooltip(new TooltipOptions(tooltip)
            {
                Anchor = hasDropdownTooltip ? TooltipAnchor.TopCenter : TooltipAnchor.CenterLeft,
                MaximumWidth = hasDropdownTooltip ? 340 : 360
            });
        }

        private void ClearTriggerTooltip()
        {
            TriggerTooltipRegistration?.Dispose();
            TriggerTooltipRegistration = null!;
            TriggerTooltipText = null!;
        }

        private void RefreshOptionButtons()
        {
            foreach (var button in OptionButtons)
                button.SetSelected(IsSelected(button.Option));
        }

        private void RefreshMenuVisibility()
        {
            if (MenuScroll == null)
                return;

            // ScrollContainer owns clipping. Do not fade rows based on their current screen
            // rectangle: that makes rows pop in and out while the viewport is animating or
            // while the content is being scrolled. Rows should keep their menu animation alpha
            // and simply be clipped by the scroll container at its edges.
            foreach (var button in OptionButtons)
                button.Visible = true;

            foreach (var divider in EntryDividers)
                divider.Visible = true;
        }

        private bool IsMenuScrollable()
        {
            if (MenuScroll == null)
                return false;

            var targetViewportHeight = Math.Max(MinimumMenuHeight, TargetMenuHeight);
            return MenuScroll.ContentContainer.Height > targetViewportHeight + 0.5f;
        }

        private bool IsMenuScrollInputAllowed() =>
            Opened && ExternalAlpha > 0.001f && MenuScroll != null && MenuScroll.IsHovered() &&
            IsMenuScrollable();

        private bool IsMenuMouseWheelCaptureActive() =>
            ExternalAlpha > 0.001f && Menu != null &&
            (Contains(Menu.ScreenRectangle, MouseManager.CurrentState.Position) ||
             Trigger != null && Contains(Trigger.ScreenRectangle, MouseManager.CurrentState.Position));

        private void RefreshMenuLayout(bool applyMenuHeight = true)
        {
            if (Menu == null || MenuClip == null || MenuScroll == null)
                return;

            var anchor = Trigger?.ScreenRectangle ?? ScreenRectangle;
            var availableBelow = WindowManager.Height - anchor.Bottom - Config.MenuGap;
            var availableAbove = anchor.Top - Config.MenuGap;
            var desiredHeight = Math.Max(MinimumMenuHeight, RequestedMenuHeight);
            var enoughBelow = availableBelow >= desiredHeight;
            OpensDown = enoughBelow || availableBelow >= availableAbove;

            var available = Math.Max(MinimumMenuHeight, OpensDown ? availableBelow : availableAbove);
            var currentHeight = Math.Max(MinimumMenuHeight, Menu.Height);
            var menuHeight = Math.Min(desiredHeight, available);
            TargetMenuHeight = menuHeight;
            if (IsClosing)
                menuHeight = currentHeight;

            var x = MathHelper.Clamp(anchor.Left, 0,
                Math.Max(0, WindowManager.Width - Width));
            var y = OpensDown
                ? anchor.Bottom + Config.MenuGap
                : anchor.Top - Config.MenuGap - currentHeight;
            var hostX = x - OverlayHost.ScreenRectangle.Left;
            var hostY = y - OverlayHost.ScreenRectangle.Top;
            Menu.Position = new ScalableVector2(hostX, hostY);
            Menu.Width = Width;

            var viewportHeight = Math.Max(MinimumMenuHeight, currentHeight);
            var viewportPosition = new ScalableVector2(0, 0);
            var viewportSize = new ScalableVector2(Math.Max(1, Width), viewportHeight);

            MenuClip.Position = viewportPosition;
            MenuClip.Size = viewportSize;
            MenuScroll.Position = new ScalableVector2(0, 0);
            MenuScroll.Size = viewportSize;
            // Use the requested item limit and the available viewport as the source of truth.
            // Comparing the animated viewport to content height directly can expose a scrollbar
            // for a rounding remainder even when every option is already visible.
            var itemLimitRequiresScroll = MaxVisibleItems > 0 && MaxVisibleItems < OptionCount;
            var viewportRequiresScroll = available < desiredHeight - 0.5f;
            MenuScroll.Scrollbar.Visible = itemLimitRequiresScroll || viewportRequiresScroll;
            MenuScroll.InputEnabled = IsMenuScrollInputAllowed();
            RefreshOptionCornerRadii();

            if (applyMenuHeight && Math.Abs(Menu.Height - menuHeight) > 0.5f &&
                !IsClosing && !IsOpening)
                Menu.Height = menuHeight;

            if (Trigger != null)
                Trigger.CornerRadii = GetTriggerRadii();

            PositionOpenTooltip();
        }

        private void RefreshOptionCornerRadii()
        {
            if (OptionButtons.Count == 0 || OptionCornerRadiiOpenDown == OpensDown)
                return;

            foreach (var button in OptionButtons)
                button.CornerRadii = RoundedRectCornerRadii.All(0);

            if (SelectionMode == DropdownSelectionMode.Action)
            {
                if (OptionButtons.Count == 1)
                    OptionButtons[0].CornerRadii = RoundedRectCornerRadii.All(Config.CornerRadius);
                else
                {
                    OptionButtons[0].CornerRadii = new RoundedRectCornerRadii(Config.CornerRadius, Config.CornerRadius, 0, 0);
                    OptionButtons[OptionButtons.Count - 1].CornerRadii = new RoundedRectCornerRadii(0, 0, Config.CornerRadius, Config.CornerRadius);
                }
            }
            else if (OpensDown)
            {
                OptionButtons[OptionButtons.Count - 1].CornerRadii = new RoundedRectCornerRadii(0, 0, Config.CornerRadius, Config.CornerRadius);
            }
            else
            {
                OptionButtons[0].CornerRadii = new RoundedRectCornerRadii(Config.CornerRadius, Config.CornerRadius, 0, 0);
            }

            OptionCornerRadiiOpenDown = OpensDown;
        }

        private float CalculateTargetMenuHeight(float contentHeight, int optionCount)
        {
            var visibleItems = MaxVisibleItems <= 0 ? optionCount : MaxVisibleItems;
            if (visibleItems >= optionCount)
                return (float) Math.Ceiling(contentHeight + (SelectionMode == DropdownSelectionMode.Action ? 0 : Config.DividerThickness));

            var visibleHeight = 0f;
            var shown = 0;
            for (var i = 0; i < Entries.Count && shown < visibleItems; i++)
            {
                var option = Entries[i] as DropdownOption<T>;
                visibleHeight += option == null ? Config.DividerThickness : Config.ItemHeight;
                if (option != null)
                    shown++;

                if (i < Entries.Count - 1 && shown < visibleItems)
                    visibleHeight += Config.ItemSpacing;
            }

            return (float) Math.Ceiling(visibleHeight + (SelectionMode == DropdownSelectionMode.Action ? 0 : Config.DividerThickness));
        }

        private RoundedRectCornerRadii GetTriggerRadii()
        {
            RoundedRectCornerRadii radii;
            if (!Opened && !IsClosing)
                radii = RoundedRectCornerRadii.All(Config.CornerRadius);
            else
                radii = OpensDown
                    ? new RoundedRectCornerRadii(Config.CornerRadius, Config.CornerRadius, 0, 0)
                    : new RoundedRectCornerRadii(0, 0, Config.CornerRadius, Config.CornerRadius);

            return SquareLeftTriggerCorners ? new RoundedRectCornerRadii(0, radii.TopRight, radii.BottomRight, 0) : radii;
        }

        private void FadeMenuTo(float alpha, int time)
        {
            MenuScroll?.FadeTo(alpha, Easing.OutQuint, time);
            if (alpha <= 0.001f)
                DestroyOpenTooltip();
        }

        private IReadOnlyList<DropdownOption<T>> GetSelectedOptions()
        {
            var selected = new List<DropdownOption<T>>();
            foreach (var entry in Entries)
            {
                var option = entry as DropdownOption<T>;
                if (option == null)
                    continue;

                if (SelectionMode == DropdownSelectionMode.Single)
                {
                    if (Value != null && EqualityComparer<T>.Default.Equals(Value.Value, option.Value))
                    {
                        selected.Add(option);
                        break;
                    }
                }
                else if (SelectedValues.Contains(option.Value))
                    selected.Add(option);
            }

            if (SelectionMode == DropdownSelectionMode.Single && selected.Count == 0)
            {
                foreach (var entry in Entries)
                {
                    var option = entry as DropdownOption<T>;
                    if (option != null)
                    {
                        selected.Add(option);
                        break;
                    }
                }
            }

            return selected;
        }

        private string GetSummaryLabel(IReadOnlyList<DropdownOption<T>> selected)
        {
            if (SummaryFormatter != null)
                return SummaryFormatter(selected);

            if (SelectionMode == DropdownSelectionMode.Multiple)
            {
                if (selected.Count == 0)
                    return EmptySelectionText;

                var labels = new List<string>();
                foreach (var option in selected)
                    labels.Add(string.IsNullOrEmpty(option.ShortLabel) ? option.Label : option.ShortLabel);
                return string.Join(", ", labels);
            }

            return selected.Count == 0 ? EmptySelectionText : selected[0].Label;
        }

        private bool IsSelected(DropdownOption<T> option)
        {
            if (SelectionMode == DropdownSelectionMode.Action)
                return false;

            if (SelectionMode == DropdownSelectionMode.Multiple)
                return SelectedValues.Contains(option.Value);

            return Value != null && EqualityComparer<T>.Default.Equals(Value.Value, option.Value);
        }

        private void CloseImmediatelyInternal()
        {
            Opened = false;
            IsClosing = false;
            CloseImmediatelyRequested = true;
            Group.Deactivate(this);
            DestroyMenu();
            RefreshTrigger();
        }

        private void CreateOpenTooltip()
        {
            DestroyOpenTooltip();

            var theme = TooltipManager.Theme;
            var padding = Math.Max(0, theme.Padding);
            var borderThickness = Math.Max(0, theme.BorderThickness);
            var inset = padding + borderThickness;
            var maxWidth = Math.Min(340f, Math.Max(1f, WindowManager.Width - inset * 2));

            var tooltipFont = Font;
            if (theme.Fonts != null && theme.Fonts.Count > 0)
            {
                var bestDistance = int.MaxValue;
                foreach (var pair in theme.Fonts)
                {
                    var distance = Math.Abs(pair.Key - theme.TextWeight);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        tooltipFont = pair.Value;
                    }
                }
            }

            var text = new SpriteTextPlus(tooltipFont, DropdownTooltip, theme.TextSize)
            {
                Tint = theme.TextColor,
                MaxWidth = maxWidth - inset * 2,
                Position = new ScalableVector2(inset, inset),
                DrawIfOffScreen = true
            };

            var totalWidth = Math.Max(1f, (float)Math.Ceiling(text.Width + inset * 2));
            var totalHeight = Math.Max(1f, (float)Math.Ceiling(text.Height + inset * 2));
            var outerRadius = theme.RoundedCorners ? (theme.CornerRadius ?? Math.Min(totalWidth, totalHeight) / 2f) : 0f;
            var innerWidth = Math.Max(1f, totalWidth - borderThickness * 2);
            var innerHeight = Math.Max(1f, totalHeight - borderThickness * 2);
            var innerRadius = Math.Max(0f, outerRadius - borderThickness);

            OpenTooltip = new Container
            {
                Parent = OverlayHost,
                Size = new ScalableVector2(totalWidth, totalHeight),
                DrawOrder = 1001,
                DrawIfOffScreen = true
            };

            if (borderThickness > 0)
            {
                new Sprite
                {
                    Parent = OpenTooltip,
                    Size = OpenTooltip.Size,
                    Image = outerRadius > 0 ? RoundedRectTextureCache.Get(totalWidth, totalHeight, outerRadius) : WobbleAssets.WhiteBox,
                    Tint = theme.BorderColor,
                    DrawIfOffScreen = true
                };
            }

            new Sprite
            {
                Parent = OpenTooltip,
                Position = new ScalableVector2(borderThickness, borderThickness),
                Size = new ScalableVector2(innerWidth, innerHeight),
                Image = innerRadius > 0 ? RoundedRectTextureCache.Get(innerWidth, innerHeight, innerRadius) : WobbleAssets.WhiteBox,
                Tint = theme.BackgroundColor,
                DrawIfOffScreen = true
            };

            text.Parent = OpenTooltip;
            PositionOpenTooltip();
        }

        private void PositionOpenTooltip()
        {
            if (OpenTooltip == null)
                return;

            var anchor = Trigger?.ScreenRectangle ?? ScreenRectangle;
            var offset = Math.Max(0, TooltipManager.Theme.Offset);

            var x = anchor.Center.X - OpenTooltip.Width / 2f;
            x = MathHelper.Clamp(x, 8f, Math.Max(8f, WindowManager.Width - OpenTooltip.Width - 8f));

            var y = OpensDown
                ? anchor.Top - offset - OpenTooltip.Height
                : anchor.Bottom + offset;
            y = MathHelper.Clamp(y, 8f, Math.Max(8f, WindowManager.Height - OpenTooltip.Height - 8f));

            OpenTooltip.Position = new ScalableVector2(
                x - OverlayHost.ScreenRectangle.Left,
                y - OverlayHost.ScreenRectangle.Top);
        }

        private void DestroyOpenTooltip()
        {
            if (OpenTooltip == null)
                return;

            OpenTooltip.Destroy();
            OpenTooltip = null!;
        }

        private void DestroyMenu()
        {
            DestroyOpenTooltip();

            if (Menu != null)
                Menu.Destroy();

            Menu = null!;
            MenuClip = null!;
            MenuScroll = null!;
            OptionButtons.Clear();
            EntryDividers.Clear();
            IsOpening = false;
            RequestedMenuHeight = 0;
            TargetMenuHeight = 0;
            OptionCount = 0;
            OptionCornerRadiiOpenDown = null;
            IsClosing = false;
            CloseImmediatelyRequested = false;
            RefreshTrigger();
        }

        private static bool Contains(RectangleF rectangle, Vector2 point) =>
            point.X >= rectangle.Left && point.X <= rectangle.Right &&
            point.Y >= rectangle.Top && point.Y <= rectangle.Bottom;

        private sealed class DropdownScrollContainer : ScrollContainer
        {
            private Func<bool> InputGate { get; }

            private Func<bool> MouseWheelCaptureGate { get; }

            public DropdownScrollContainer(ScalableVector2 size, ScalableVector2 contentSize,
                Func<bool> inputGate, Func<bool> mouseWheelCaptureGate) : base(size, contentSize)
            {
                InputGate = inputGate;
                MouseWheelCaptureGate = mouseWheelCaptureGate;
                CapturesMouseWheelInput = true;
                Scrollbar.UsePreviousSpriteBatchOptions = true;
            }

            public override void Update(GameTime gameTime)
            {
                InputEnabled = InputGate?.Invoke() == true;
                base.Update(gameTime);
            }

            protected override bool IsMouseWheelInputCaptureActive() =>
                CapturesMouseWheelInput && Visible && !IsDisposed &&
                MouseWheelCaptureGate?.Invoke() == true;
        }

        private sealed class DropdownTrigger : RoundedButton
        {
            private const int IconSpacing = 8;

            private WobbleFontStore Font { get; set; } = null!;

            private SkinV2DropdownConfig Config { get; set; } = null!;

            private Sprite SelectedIcon { get; }

            private Sprite Chevron { get; }

            private MarqueeSpriteText MarqueeLabel { get; set; } = null!;

            private float LastMarqueeWidth { get; set; } = -1;

            private float HoverAlpha { get; set; } = 1;

            public float ExternalAlpha { get; set; } = 1;

            public DropdownTrigger(EventHandler clickAction) : base(clickAction)
            {
                SelectedIcon = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    UsePreviousSpriteBatchOptions = true
                };
                Chevron = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.MidRight,
                    Region = UserInterface.DropdownIcon,
                    UsePreviousSpriteBatchOptions = true
                };
            }

            public void Configure(WobbleFontStore font, SkinV2DropdownConfig config)
            {
                Font = font;
                Config = config;
                Tint = SkinV2Color.Parse(config.TriggerColor);
                CornerRadius = config.CornerRadius;
                MarqueeLabel = new MarqueeSpriteText(font, string.Empty, config.FontSize, 1)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    UsePreviousSpriteBatchOptions = true
                };
                MarqueeLabel.StartDelayMilliseconds = 450;
                MarqueeLabel.TextSprite.Tint = SkinV2Color.Parse(config.TextColor);
                Chevron.Size = new ScalableVector2(config.ChevronWidth, config.ChevronHeight);
                Chevron.X = -config.HorizontalPadding;
                Chevron.Tint = SkinV2Color.Parse(config.IconColor);
                SelectedIcon.Tint = SkinV2Color.Parse(config.IconColor);
            }

            public void SetOpened(bool opened, int duration)
            {
                Chevron.ClearAnimations();

                var rotationAngle = opened ? MathF.PI : 0;

                if (duration <= 0)
                {
                    Chevron.Rotation = rotationAngle;
                    return;
                }

                Chevron.Animations.Add(new Animation(AnimationProperty.Rotation, Easing.OutQuint, Chevron.Rotation, rotationAngle, duration));
            }

            public void SetContent(string label, TextureRegion? icon,
                SkinV2DropdownConfig config, Color? textColor = null)
            {
                MarqueeLabel.TextSprite.Text = label ?? string.Empty;
                MarqueeLabel.TextSprite.Tint = textColor ?? SkinV2Color.Parse(Config.TextColor);
                MarqueeLabel.ResetPosition();
                MarqueeLabel.IsActive = false;
                Chevron.X = -config.HorizontalPadding;
                SelectedIcon.Visible = icon.HasValue;
                if (icon.HasValue)
                {
                    SelectedIcon.Region = icon;
                    SelectedIcon.Size = new ScalableVector2(config.IconSize, config.IconSize);
                }

                LayoutContent(config);
            }

            public override void Update(GameTime gameTime)
            {
                MarqueeLabel.IsActive = IsHovered && ExternalAlpha > 0.001f;
                Alpha = HoverAlpha;
                base.Update(gameTime);
                HoverAlpha = Alpha;
                Alpha = HoverAlpha * ExternalAlpha;
                MarqueeLabel.TextSprite.Alpha = ExternalAlpha;
                SelectedIcon.Alpha = ExternalAlpha;
                Chevron.Alpha = ExternalAlpha;
                MarqueeLabel.IsActive = IsHovered && ExternalAlpha > 0.001f;
                if (Config != null)
                    LayoutContent(Config);
            }

            private void LayoutContent(SkinV2DropdownConfig config)
            {
                if (MarqueeLabel == null || Chevron == null)
                    return;

                var left = config.HorizontalPadding +
                           (SelectedIcon.Visible ? config.IconSize + IconSpacing : 0);
                var right = config.HorizontalPadding + config.ChevronWidth + IconSpacing;
                MarqueeLabel.Alignment = Alignment.MidLeft;
                MarqueeLabel.X = left;
                var marqueeWidth = Math.Max(1, Width - left - right);
                if (Math.Abs(LastMarqueeWidth - marqueeWidth) > 0.5f)
                {
                    LastMarqueeWidth = marqueeWidth;
                    MarqueeLabel.ResetPosition();
                }

                MarqueeLabel.Width = marqueeWidth;
                Chevron.Alignment = Alignment.MidRight;
                Chevron.X = -config.HorizontalPadding;
            }
        }

        private sealed class V2DropdownOptionButton : RoundedButton
        {
            private const float TooltipIconSize = 26;
            private const float CheckmarkIconSize = 32;

            private SkinV2DropdownConfig Config { get; set; }

            private Func<bool> ViewportHitTest { get; set; } = null!;

            private Sprite OptionIcon { get; }

            private Sprite TooltipIcon { get; }

            private Sprite SelectedCheckmark { get; }

            private MarqueeSpriteText MarqueeLabel { get; set; } = null!;

            private float LastMarqueeWidth { get; set; } = -1;

            private IDisposable TooltipRegistration { get; set; } = null!;

            public DropdownOption<T> Option { get; }

            private bool Selected { get; set; }

            private bool ShowSelectedCheckmark { get; set; }

            public V2DropdownOptionButton(DropdownOption<T> option, SkinV2DropdownConfig config)
            {
                Option = option;
                Config = config;
                OptionIcon = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    Size = new ScalableVector2(config.IconSize, config.IconSize),
                    Tint = SkinV2Color.Parse(config.IconColor),
                    UsePreviousSpriteBatchOptions = true
                };
                TooltipIcon = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.MidRight,
                    Size = new ScalableVector2(TooltipIconSize, TooltipIconSize),
                    Region = GlobalIcons.Get(GlobalIcon.QuestionMark),
                    Tint = SkinV2Color.Parse(config.TextColor),
                    Alpha = 0.85f,
                    Visible = false,
                    UsePreviousSpriteBatchOptions = true
                };
                SelectedCheckmark = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.MidRight,
                    Size = new ScalableVector2(CheckmarkIconSize, CheckmarkIconSize),
                    Region = GlobalIcons.Get(GlobalIcon.Check),
                    Tint = SkinV2Color.Parse(config.SelectedTextColor),
                    Visible = false,
                    UsePreviousSpriteBatchOptions = true
                };
                Hovered += OnHovered;
                LeftHover += OnLeftHover;
            }

            public void Configure(WobbleFontStore font, SkinV2DropdownConfig config, bool selected, bool showSelectedCheckmark)
            {
                Config = config;
                ShowSelectedCheckmark = showSelectedCheckmark;
                MarqueeLabel = new MarqueeSpriteText(font, Option.Label, config.FontSize, 1)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    UsePreviousSpriteBatchOptions = true
                };
                MarqueeLabel.StartDelayMilliseconds = 450;
                MarqueeLabel.ResetPosition();
                if (Option.Icon.HasValue)
                {
                    OptionIcon.Region = Option.Icon;
                    OptionIcon.Visible = true;
                }
                else
                    OptionIcon.Visible = false;

                var hasTooltip = !string.IsNullOrWhiteSpace(Option.Tooltip);
                TooltipIcon.Visible = hasTooltip;
                SetSelected(selected);

                TooltipRegistration?.Dispose();
                TooltipRegistration = (hasTooltip
                    ? this.AddTooltip(new TooltipOptions(Option.Tooltip)
                    {
                        Anchor = TooltipAnchor.CenterLeft,
                        MaximumWidth = 360
                    })
                    : null)!;
            }

            public override void Destroy()
            {
                TooltipRegistration?.Dispose();
                TooltipRegistration = null!;
                base.Destroy();
            }

            public void SetSelected(bool selected)
            {
                Selected = selected;
                Tint = SkinV2Color.Parse(selected ? Config.SelectedItemColor : Config.ItemColor);
                var textTint = Option.TextColor ?? SkinV2Color.Parse(
                    selected ? Config.SelectedTextColor : Config.TextColor);
                if (MarqueeLabel != null)
                    MarqueeLabel.TextSprite.Tint = textTint;
                TooltipIcon.Tint = textTint;
                SelectedCheckmark.Tint = textTint;
                SelectedCheckmark.Visible = ShowSelectedCheckmark && selected;
                LayoutContent();
            }

            public void SetViewportHitTest(Func<bool> viewportHitTest)
            {
                ViewportHitTest = viewportHitTest;
            }

            protected override bool IsMouseInClickArea()
            {
                var inButton = base.IsMouseInClickArea();
                var inViewport = ViewportHitTest == null || ViewportHitTest();
                return inButton && inViewport;
            }

            protected override void OnRectangleRecalculated()
            {
                base.OnRectangleRecalculated();
                LayoutContent();
            }

            public override void Update(GameTime gameTime)
            {
                if (MarqueeLabel != null)
                    MarqueeLabel.IsActive = IsHovered;
                base.Update(gameTime);
                if (MarqueeLabel != null)
                    MarqueeLabel.IsActive = IsHovered;
            }

            private void OnHovered(object? sender, EventArgs args)
            {
                Tint = SkinV2Color.Parse(Config.HoverColor);
            }

            private void OnLeftHover(object? sender, EventArgs args)
            {
                Tint = SkinV2Color.Parse(Selected ? Config.SelectedItemColor : Config.ItemColor);
            }

            private void LayoutContent()
            {
                if (MarqueeLabel == null)
                    return;

                var left = Config.HorizontalPadding +
                           (OptionIcon.Visible ? Config.IconSize + 8 : 0);
                var right = Config.HorizontalPadding;
                if (TooltipIcon.Visible)
                {
                    TooltipIcon.X = -right;
                    right += TooltipIconSize + 4;
                }

                if (SelectedCheckmark.Visible)
                {
                    SelectedCheckmark.X = -right;
                    right += CheckmarkIconSize + 6;
                }

                MarqueeLabel.Alignment = Alignment.MidLeft;
                MarqueeLabel.X = left;
                var marqueeWidth = Math.Max(1, Width - left - right);
                if (Math.Abs(LastMarqueeWidth - marqueeWidth) > 0.5f)
                {
                    LastMarqueeWidth = marqueeWidth;
                    MarqueeLabel.ResetPosition();
                }

                MarqueeLabel.Width = marqueeWidth;
                OptionIcon.X = Config.HorizontalPadding;
            }
        }
    }
}
