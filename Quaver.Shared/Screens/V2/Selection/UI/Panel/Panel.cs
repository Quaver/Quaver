using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Modifiers.Mods;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Modifiers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel
{
    /// <summary>
    ///     Owns the Song Select left-side tabs and its content
    /// </summary>
    internal sealed class Panel : Container
    {
        private const float MapViewButtonSize = 40;

        private Bindable<SelectContainerPanel> ActivePanel { get; }
        private SkinV2SelectionLeftPanelConfig Config { get; }
        private FlexContainer Layout { get; }
        private Container Header { get; }
        private Container HeaderGap { get; }
        private FlexContainer HeaderLayout { get; }
        private Container Content { get; }
        private Container FooterGap { get; }
        private Container Footer { get; }
        private Container LeaderboardFooterContent { get; }
        private Container ModifiersFooterContent { get; }
        private RoundedButton LeaderboardButton { get; }
        private RoundedButton ModifiersButton { get; }
        private V2Dropdown<LeaderboardType> LeaderboardTypeDropdown { get; }
        private RoundedButton TheaterButton { get; }
        private RoundedButton MapViewButton { get; }
        private float ModifiersButtonBaseWidth { get; }
        private List<Sprite> ModifierIcons { get; } = new();
        private bool TheaterEnabled { get; set; }
        private Container LeaderboardContent { get; }
        private Container ModifiersContent { get; }
        private Container MapPreviewContent { get; }
        private SkinV2SelectionLeaderboardConfig LeaderboardConfig { get; }
        private SkinV2SelectionModifiersConfig ModifiersConfig { get; }
        private Container OverlayHost { get; }
        private LeaderboardPanel LeaderboardPanel { get; set; }
        private ModifiersPanel ModifiersPanel { get; set; }

        internal Panel(Bindable<SelectContainerPanel> activePanel,
            SkinV2SelectionLeftPanelConfig config,
            SkinV2SelectionLeaderboardConfig leaderboardConfig,
            SkinV2SelectionModifiersConfig modifiersConfig, Container overlayHost)
        {
            ActivePanel = activePanel;
            Config = config;
            LeaderboardConfig = leaderboardConfig;
            ModifiersConfig = modifiersConfig;
            OverlayHost = overlayHost;

            Layout = new FlexContainer
            {
                Parent = this,
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.Stretch
            };
            Header = CreatePanel(Layout, Config.HeaderColor);
            Layout.SetItemOptions(Header, new FlexItemOptions { Basis = Config.HeaderHeight, Shrink = 0 });

            HeaderLayout = new FlexContainer
            {
                Parent = Header,
                Position = new ScalableVector2(Config.Padding, 0),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Center,
                JustifyContent = FlexJustifyContent.FlexStart,
                ColumnGap = Config.ButtonGap
            };

            LeaderboardButton = CreateTabButton("Leaderboard", SelectContainerPanel.Leaderboard);
            ModifiersButton = CreateTabButton(SelectionLocalization.Get("Modifiers"), SelectContainerPanel.Modifiers);
            ModifiersButtonBaseWidth = ModifiersButton.Width;
            ModifiersButton.WidthMode = ButtonSizeMode.Fixed;

            LeaderboardTypeDropdown = new V2Dropdown<LeaderboardType>(LeaderboardConfig.TypeDropdownWidth, ConfigManager.LeaderboardSection,
                CreateLeaderboardEntries(), FontManager.GetWobbleFont(LeaderboardConfig.Font), CreateLeaderboardDropdownStyle(), OverlayHost)
            {
                Parent = Header,
                Alignment = Alignment.MidRight,
                Size = new ScalableVector2(LeaderboardConfig.TypeDropdownWidth, LeaderboardConfig.HeaderHeight)
            };
            RefreshModifierIcons();

            TheaterButton = new RoundedButton(OnTheaterButtonClicked)
            {
                Parent = Header,
                Alignment = Alignment.MidRight,
                Size = new ScalableVector2(MapViewButtonSize, MapViewButtonSize),
                CornerRadius = Config.CornerRadius,
                PerformHoverFade = false
            };
            TheaterButton.SetIcon(GlobalIcons.Get(GlobalIcon.Theatre), new Vector2(MapViewButtonSize, MapViewButtonSize));

            MapViewButton = new RoundedButton((sender, args) => ActivePanel.Value = SelectContainerPanel.MapPreview)
            {
                Parent = Header,
                Alignment = Alignment.MidRight,
                X = -Config.Padding,
                Size = new ScalableVector2(MapViewButtonSize, MapViewButtonSize),
                CornerRadius = Config.CornerRadius,
                PerformHoverFade = false
            };
            MapViewButton.SetIcon(GlobalIcons.Get(GlobalIcon.ViewMap), new Vector2(MapViewButtonSize, MapViewButtonSize));

            HeaderGap = new Container { Parent = Layout };
            Layout.SetItemOptions(HeaderGap, new FlexItemOptions { Basis = Config.Gap, Shrink = 0 });

            Content = CreatePanel(Layout, Config.ContentColor);
            Layout.SetItemOptions(Content, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1 });
            Content.SizeChanged += OnContentSizeChanged;

            LeaderboardContent = new Container { Parent = Content };
            ModifiersContent = new Container { Parent = Content };
            MapPreviewContent = new Container { Parent = Content };

            FooterGap = new Container { Parent = Layout };
            Layout.SetItemOptions(FooterGap, new FlexItemOptions { Basis = 0, Shrink = 0 });

            Footer = CreatePanel(Layout, Config.FooterColor);
            Layout.SetItemOptions(Footer, new FlexItemOptions { Basis = 0, Shrink = 0 });
            Footer.SizeChanged += OnFooterSizeChanged;
            LeaderboardFooterContent = new Container { Parent = Footer };
            ModifiersFooterContent = new Container { Parent = Footer };

            SizeChanged += OnSizeChanged;
            ActivePanel.ValueChanged += OnActivePanelChanged;
            ModManager.ModsChanged += OnModsChanged;

            RefreshSelectedPanel();
        }

        private RoundedButton CreateTabButton(string label, SelectContainerPanel panel)
        {
            var button = new RoundedButton((sender, args) => ActivePanel.Value = panel)
            {
                Parent = HeaderLayout,
                Size = new ScalableVector2(1, Config.ButtonHeight),
                WidthMode = ButtonSizeMode.Auto,
                AutoSizePadding = new Vector2(Config.ButtonHorizontalPadding * 2, 0),
                CornerRadius = Config.CornerRadius,
                PerformHoverFade = false
            };
            button.SetLabel(FontManager.GetWobbleFont(Config.Font), label, Config.FontSize, SkinV2Color.Parse(Config.TextColor));
            button.Label.Alignment = Alignment.MidLeft;
            button.Label.X = Config.ButtonHorizontalPadding;
            HeaderLayout.SetItemOptions(button, new FlexItemOptions { Basis = button.Width, Shrink = 0 });

            return button;
        }

        /// <summary>
        ///     Rebuilds the modifier icons inside the tab button.
        /// </summary>
        private void RefreshModifierIcons()
        {
            foreach (var icon in ModifierIcons)
                icon.Destroy();
            ModifierIcons.Clear();

            var modifiers = ModManager.GetModsList(ModManager.Mods);
            var iconWidth = GlobalGameplayAssets.ModDisplaySize.X;
            var iconHeight = GlobalGameplayAssets.ModDisplaySize.Y;
            Sprite rateIcon = null;

            for (var i = 0; i < modifiers.Count; i++)
            {
                var modifier = modifiers[i];
                var icon = new Sprite
                {
                    Parent = ModifiersButton,
                    Alignment = Alignment.MidLeft,
                    Size = new ScalableVector2(iconWidth, iconHeight),
                    Region = GetModifierIcon(modifier),
                    UsePreviousSpriteBatchOptions = true,
                    Alpha = 1
                };
                ModifierIcons.Add(icon);

                if (ModManager.CurrentModifiersList.Find(x => x.ModIdentifier == modifier) is ModSpeed)
                    rateIcon = icon;
            }

            // Always keep the rate icon on top
            if (rateIcon != null)
            {
                ModifiersButton.Children.Remove(rateIcon);
                ModifiersButton.Children.Add(rateIcon);
            }

            LayoutModifierIcons();
        }

        /// <summary>
        ///     Fits the modifier icon list in the header section button
        /// </summary>
        private void LayoutModifierIcons()
        {
            var count = ModifierIcons.Count;
            var iconWidth = GlobalGameplayAssets.ModDisplaySize.X;
            var showIcons = count > 0 && ActivePanel.Value != SelectContainerPanel.Modifiers;
            var leadingControlWidth = ActivePanel.Value == SelectContainerPanel.Leaderboard
                ? LeaderboardTypeDropdown.Width
                : LeaderboardButton.Width;

            ModifiersButton.Label.Visible = !showIcons;
            foreach (var icon in ModifierIcons)
                icon.Visible = showIcons;

            var defaultIconStep = iconWidth - 6;
            var desiredIconsWidth = count == 0 ? 0 : iconWidth + defaultIconStep * (count - 1);
            var desiredButtonWidth = showIcons
                ? desiredIconsWidth + Config.ButtonHorizontalPadding * 2
                : ModifiersButtonBaseWidth;

            var maximumButtonWidth = HeaderLayout.Width > 0 ? Math.Max(ModifiersButtonBaseWidth, HeaderLayout.Width - leadingControlWidth - Config.ButtonGap) : desiredButtonWidth;
            var buttonWidth = Math.Min(desiredButtonWidth, maximumButtonWidth);

            var availableIconWidth = Math.Max(0, buttonWidth - Config.ButtonHorizontalPadding * 2);
            var iconStep = count <= 1 ? 0 : Math.Min(defaultIconStep, Math.Max(0, (availableIconWidth - iconWidth) / (count - 1)));

            for (var i = 0; i < count; i++)
                ModifierIcons[i].X = Config.ButtonHorizontalPadding + iconStep * i;

            ModifiersButton.Width = buttonWidth;
            HeaderLayout.SetItemOptions(ModifiersButton, new FlexItemOptions { Basis = ModifiersButton.Width, Shrink = 0 });

            HeaderLayout.RefreshLayout();
        }

        private static IReadOnlyList<DropdownEntry<LeaderboardType>> CreateLeaderboardEntries() =>
            Enum.GetValues(typeof(LeaderboardType)).Cast<LeaderboardType>()
                .Select(type => (DropdownEntry<LeaderboardType>) new DropdownOption<LeaderboardType>(type, SelectionLocalization.Get(type.ToString())))
                .ToList();

        private SkinV2DropdownConfig CreateLeaderboardDropdownStyle() => new()
        {
            Height = LeaderboardConfig.HeaderHeight,
            ItemHeight = LeaderboardConfig.HeaderHeight,
            HorizontalPadding = LeaderboardConfig.Padding,
            CornerRadius = LeaderboardConfig.CornerRadius,
            Font = LeaderboardConfig.Font,
            FontSize = LeaderboardConfig.FontSize,
            TriggerColor = Config.SelectedButtonColor,
            ItemColor = LeaderboardConfig.ComponentColor,
            HoverColor = LeaderboardConfig.HoverColor,
            SelectedItemColor = LeaderboardConfig.SelectedColor,
            TextColor = LeaderboardConfig.TextColor,
            SelectedTextColor = LeaderboardConfig.TextColor,
            IconColor = LeaderboardConfig.TextColor,
            ScrollbarWidth = LeaderboardConfig.ScrollbarWidth,
            ScrollbarColor = LeaderboardConfig.ScrollbarColor,
            ScrollbarTrackColor = LeaderboardConfig.ScrollbarTrackColor
        };

        /// <summary>
        ///     Returns the active atlas icon for a modifier
        /// </summary>
        private static TextureRegion GetModifierIcon(ModIdentifier identifier)
        {
            var modifier = ModManager.CurrentModifiersList.Find(x => x.ModIdentifier == identifier);
            return modifier is ModSpeed ? GlobalGameplayAssets.GetRate(ModHelper.GetRateFromMods(ModManager.Mods)) : GlobalGameplayAssets.GetMod(identifier);
        }

        private Container CreatePanel(FlexContainer parent, string color)
        {
            var panel = new Container { Parent = parent };
            var margin = (int) Math.Ceiling(Config.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            var background = new NineSliceSprite
            {
                Parent = panel,
                Image = RoundedRectTextureCache.Get(textureSize, textureSize, Config.CornerRadius),
                Margins = new SliceMargins(margin),
                Tint = SkinV2Color.Parse(color),
                UsePreviousSpriteBatchOptions = true
            };
            panel.SizeChanged += (sender, size) => background.Size = size;

            return panel;
        }

        private void OnSizeChanged(object sender, ScalableVector2 size)
        {
            Layout.Size = size;
            LayoutHeaderControls();
            Layout.RefreshLayout();
        }

        private void LayoutHeaderControls()
        {
            var leaderboardSelected = ActivePanel.Value == SelectContainerPanel.Leaderboard;
            MapViewButton.X = -Config.Padding;
            TheaterButton.X = -(Config.Padding + MapViewButtonSize + Config.ButtonGap);

            var reservedWidth = MapViewButtonSize + Config.ButtonGap;
            if (leaderboardSelected)
                reservedWidth += MapViewButtonSize + Config.ButtonGap;

            HeaderLayout.Size = new ScalableVector2(
                Math.Max(1, Width - Config.Padding * 2 - reservedWidth),
                Config.HeaderHeight);

            LayoutModifierIcons();
        }

        private void OnContentSizeChanged(object sender, ScalableVector2 size)
        {
            LeaderboardContent.Size = size;
            ModifiersContent.Size = size;
            MapPreviewContent.Size = size;
            if (LeaderboardPanel != null)
                LeaderboardPanel.Size = size;
            if (ModifiersPanel != null)
                ModifiersPanel.Size = size;
        }

        private void OnFooterSizeChanged(object sender, ScalableVector2 size)
        {
            LeaderboardFooterContent.Size = size;
            ModifiersFooterContent.Size = size;
        }

        private void OnActivePanelChanged(object sender,
            BindableValueChangedEventArgs<SelectContainerPanel> args) => RefreshSelectedPanel();

        private void OnModsChanged(object sender, ModsChangedEventArgs args) => RefreshModifierIcons();

        private void OnTheaterButtonClicked(object sender, EventArgs args)
        {
            TheaterEnabled = !TheaterEnabled;
            RefreshHeaderButtonTints();
        }

        private void RefreshHeaderButtonTints()
        {
            var leaderboardSelected = ActivePanel.Value == SelectContainerPanel.Leaderboard;
            var modifiersSelected = ActivePanel.Value == SelectContainerPanel.Modifiers;
            var mapPreviewSelected = ActivePanel.Value == SelectContainerPanel.MapPreview;

            LeaderboardButton.Tint = SkinV2Color.Parse(leaderboardSelected ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
            ModifiersButton.Tint = SkinV2Color.Parse(modifiersSelected ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
            TheaterButton.Tint = SkinV2Color.Parse(TheaterEnabled ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
            MapViewButton.Tint = SkinV2Color.Parse(mapPreviewSelected ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
        }

        private void RefreshSelectedPanel()
        {
            var leaderboardSelected = ActivePanel.Value == SelectContainerPanel.Leaderboard;
            var modifiersSelected = ActivePanel.Value == SelectContainerPanel.Modifiers;
            var mapPreviewSelected = ActivePanel.Value == SelectContainerPanel.MapPreview;

            if (leaderboardSelected)
                EnsureLeaderboardPanel();
            else if (modifiersSelected)
                EnsureModifiersPanel();

            RefreshHeaderButtonTints();

            UpdateLeaderboardHeaderControl(leaderboardSelected);

            LeaderboardTypeDropdown.Visible = leaderboardSelected;
            LeaderboardTypeDropdown.UpdateWhenInvisible = leaderboardSelected;
            LeaderboardButton.Visible = !leaderboardSelected;
            LeaderboardButton.UpdateWhenInvisible = !leaderboardSelected;
            TheaterButton.Visible = leaderboardSelected;
            TheaterButton.UpdateWhenInvisible = leaderboardSelected;

            if (!leaderboardSelected && LeaderboardTypeDropdown.Opened)
                LeaderboardTypeDropdown.CloseImmediatelyFromRegistry();

            LayoutHeaderControls();

            LeaderboardContent.Visible = leaderboardSelected;
            LeaderboardContent.UpdateWhenInvisible = leaderboardSelected;
            LeaderboardPanel?.SetActive(leaderboardSelected);

            ModifiersContent.Visible = modifiersSelected;
            ModifiersContent.UpdateWhenInvisible = modifiersSelected;

            MapPreviewContent.Visible = mapPreviewSelected;
            MapPreviewContent.UpdateWhenInvisible = mapPreviewSelected;

            var leaderboardFooterVisible = leaderboardSelected && LeaderboardPanel?.HasPersonalBest == true;
            var footerHeight = leaderboardFooterVisible
                ? Config.LeaderboardFooterHeight
                : modifiersSelected ? Config.ModifiersFooterHeight : 0;
            var footerVisible = footerHeight > 0;
            Layout.SetItemOptions(Content, leaderboardSelected
                ? new FlexItemOptions { Basis = Config.LeaderboardContentHeight, Grow = 1, Shrink = 1 }
                : new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1 });
            
            Layout.SetItemOptions(FooterGap, new FlexItemOptions { Basis = footerVisible ? Config.Gap : 0, Shrink = 0 });
            Layout.SetItemOptions(Footer, new FlexItemOptions { Basis = footerHeight, Shrink = 0 });

            Footer.Visible = footerVisible;
            Footer.UpdateWhenInvisible = footerVisible;

            LeaderboardFooterContent.Visible = leaderboardFooterVisible;
            LeaderboardFooterContent.UpdateWhenInvisible = leaderboardFooterVisible;

            ModifiersFooterContent.Visible = modifiersSelected;
            ModifiersFooterContent.UpdateWhenInvisible = modifiersSelected;

            Layout.RefreshLayout();
        }

        /// <summary>
        ///     Replaces the leaderboard tab button with its type dropdown while selected
        /// </summary>
        private void UpdateLeaderboardHeaderControl(bool leaderboardSelected)
        {
            if (leaderboardSelected)
            {
                if (LeaderboardButton.Parent == HeaderLayout)
                    LeaderboardButton.Parent = Header;

                if (LeaderboardTypeDropdown.Parent != HeaderLayout)
                    LeaderboardTypeDropdown.Parent = HeaderLayout;

                HeaderLayout.SetItemOptions(LeaderboardTypeDropdown, new FlexItemOptions { Basis = LeaderboardConfig.TypeDropdownWidth, Shrink = 0, Order = -1 });
                return;
            }

            if (LeaderboardTypeDropdown.Parent == HeaderLayout)
                LeaderboardTypeDropdown.Parent = Header;

            if (LeaderboardButton.Parent != HeaderLayout)
                LeaderboardButton.Parent = HeaderLayout;

            HeaderLayout.SetItemOptions(LeaderboardButton, new FlexItemOptions { Basis = LeaderboardButton.Width, Shrink = 0, Order = -1 });
        }

        /// <summary>
        ///     Delays score fetching and leaderboard row creation until the tab is opened
        /// </summary>
        private void EnsureLeaderboardPanel()
        {
            if (LeaderboardPanel != null)
                return;

            LeaderboardPanel = new LeaderboardPanel(LeaderboardConfig,
                LeaderboardFooterContent)
            {
                Parent = LeaderboardContent,
                Size = LeaderboardContent.Size
            };
            LeaderboardPanel.PersonalBestAvailabilityChanged += OnPersonalBestAvailabilityChanged;
        }

        private void OnPersonalBestAvailabilityChanged(bool hasPersonalBest) => RefreshSelectedPanel();

        /// <summary>
        ///     Delays modifier controls and their text surfaces until the tab is opened
        /// </summary>
        private void EnsureModifiersPanel()
        {
            if (ModifiersPanel != null)
                return;

            ModifiersPanel = new ModifiersPanel(ModifiersConfig, OverlayHost,
                ModifiersFooterContent)
            {
                Parent = ModifiersContent,
                Size = ModifiersContent.Size
            };
        }

        public override void Destroy()
        {
            ActivePanel.ValueChanged -= OnActivePanelChanged;
            ModManager.ModsChanged -= OnModsChanged;

            if (LeaderboardPanel != null)
                LeaderboardPanel.PersonalBestAvailabilityChanged -= OnPersonalBestAvailabilityChanged;

            base.Destroy();
        }
    }
}
