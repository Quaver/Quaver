using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.API.Replays;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Judgements;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Modifiers.Mods;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Leaderboard;
using Quaver.Shared.Screens.Selection.UI.Preview;
using Quaver.Shared.Screens.Tournament;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard;
using Quaver.Shared.Screens.V2.Selection.UI.Panel.Modifiers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel
{
    /// <summary>
    ///     Owns the Song Select left-side tabs and its content
    /// </summary>
    internal sealed partial class Panel : Container
    {
        private const float MapViewButtonSize = 40;
        private const float TheaterMapViewGap = 10;
        private const float MapPreviewPlayfieldOffsetY = -20;
        private const float MapPreviewSeekBarOffsetX = -11;

        private Bindable<SelectContainerPanel> ActivePanel { get; }
        private SkinV2SelectionLeftPanelConfig Config { get; }
        private SkinStoreV2Lease Skin { get; }
        private FlexContainer Layout { get; }
        private Container Header { get; }
        private Container HeaderGap { get; }
        private FlexContainer HeaderLayout { get; }
        private Container Content { get; }
        private NineSliceSprite ContentBackground { get; }
        private Container FooterGap { get; }
        private Container Footer { get; }
        private NineSliceSprite FooterBackground { get; }
        private NineSliceSprite PersonalBestBackground { get; }
        private Container LeaderboardFooterContent { get; }
        private Container ModifiersFooterContent { get; }
        private RoundedButton LeaderboardButton { get; }
        private RoundedButton ModifiersButton { get; }
        private RoundedButton ResetModifiersButton { get; }
        private Container LeaderboardControl { get; }
        private V2Dropdown<LeaderboardType> LeaderboardTypeDropdown { get; }
        private Container TheaterControl { get; }
        private RoundedButton TheaterToggleButton { get; }
        private RoundedButton TheaterWatchButton { get; }
        private IDisposable TheaterToggleTooltipRegistration { get; }
        private IDisposable TheaterWatchTooltipRegistration { get; }
        private RoundedButton MapViewButton { get; }
        private float ModifiersButtonBaseWidth { get; }
        private List<Drawable> ModifierIcons { get; } = new();
        internal LeaderboardTheaterSelection TheaterSelection { get; } = new();
        private bool IsSkinEditorOpen { get; set; }
        private bool IsLoadingReplays { get; set; }
        private Container LeaderboardContent { get; }
        private Container ModifiersContent { get; }
        private Container MapViewContent { get; }
        private Bindable<bool> IsPlayTestingInPreview { get; }
        private HorizontalClippingContainer MapPreviewClip { get; set; } = null!;
        private SelectMapPreviewContainer MapPreviewContent { get; set; } = null!;
        private SkinV2SelectionLeaderboardConfig LeaderboardConfig { get; }
        private SkinV2SelectionPersonalBestConfig PersonalBestConfig { get; }
        private SkinV2DropdownConfig DropdownStyle { get; }
        private SkinV2SelectionModifiersConfig ModifiersConfig { get; }
        private Container OverlayHost { get; }
        private Action<Score> ShowScoreMenu { get; }
        private LeaderboardPanel LeaderboardPanel { get; set; } = null!;
        private ModifiersPanel ModifiersPanel { get; set; } = null!;

        internal Drawable HeaderAnchor => Header;
        internal Drawable ContentAnchor => Content;
        internal Drawable FooterAnchor => Footer;
        internal Drawable LeaderboardAnchor => LeaderboardContent;
        internal Drawable PersonalBestAnchor => LeaderboardFooterContent;
        internal Drawable ModifiersAnchor => ModifiersContent;
        internal Drawable ModifiersFooterAnchor => ModifiersFooterContent;
        internal Drawable MapViewAnchor => MapViewContent;
        internal bool IsLeaderboardScrollHovered => LeaderboardPanel?.IsScrollAreaHovered == true;
        internal bool IsMapPreviewSeekBarHovered =>
            ActivePanel.Value == SelectContainerPanel.MapPreview &&
            MapPreviewClip?.Visible == true &&
            MapPreviewClip.IsHovered() &&
            MapPreviewContent?.IsSeekBarHovered == true;
        internal bool IsRateInputFocused => ActivePanel.Value == SelectContainerPanel.Modifiers && ModifiersPanel?.IsRateInputFocused == true;
        internal Panel(SkinStoreV2Lease skin, Bindable<SelectContainerPanel> activePanel, Bindable<bool> isPlayTestingInPreview,
            SkinV2SelectionLeftPanelConfig config,
            SkinV2SelectionLeaderboardConfig leaderboardConfig,
            SkinV2SelectionPersonalBestConfig personalBestConfig,
            SkinV2SelectionModifiersConfig modifiersConfig, SkinV2DropdownConfig sharedDropdownConfig,
            Container overlayHost, Action<Score> showScoreMenu,
            Action toggleMapPreview)
        {
            ActivePanel = activePanel;
            IsPlayTestingInPreview = isPlayTestingInPreview;
            Config = config;
            Skin = skin;
            LeaderboardConfig = leaderboardConfig;
            PersonalBestConfig = personalBestConfig;
            ShowScoreMenu = showScoreMenu;
            DropdownStyle = new SkinV2DropdownConfig
            {
                Height = 40,
                ItemHeight = 40,
                HorizontalPadding = 10,
                CornerRadius = 6,
                IconSize = 30,
                Font = SkinV2FontWeightsConfig.Bold,
                FontSize = 18,
                TriggerColor = Config.SelectedButtonColor,
                ItemColor = sharedDropdownConfig.ItemColor,
                HoverColor = sharedDropdownConfig.HoverColor,
                SelectedItemColor = sharedDropdownConfig.SelectedItemColor,
                TextColor = LeaderboardConfig.TextColor,
                SelectedTextColor = LeaderboardConfig.TextColor,
                IconColor = "#FFFFFFFF",
                DividerColor = sharedDropdownConfig.DividerColor,
                ScrollbarColor = sharedDropdownConfig.ScrollbarColor,
                ScrollbarTrackColor = sharedDropdownConfig.ScrollbarTrackColor
            };
            ModifiersConfig = modifiersConfig;
            OverlayHost = overlayHost;

            Layout = new FlexContainer
            {
                Parent = this,
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.Stretch
            };
            Header = CreatePanel(Config.Header, out _);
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
            ResetModifiersButton = new RoundedButton((sender, args) => ModManager.RemoveAllMods())
            {
                Parent = ModifiersButton,
                Alignment = Alignment.MidRight,
                Size = new ScalableVector2(Config.ButtonHeight, Config.ButtonHeight),
                CornerRadius = Config.CornerRadius,
                Tint = Color.Transparent,
                PerformHoverFade = false,
                SetChildrenAlpha = false,
                Depth = -100
            };
            ResetModifiersButton.SetIcon(GlobalIcons.Get(GlobalIcon.Reset), new Vector2(Config.ButtonHeight - Config.ButtonHorizontalPadding));
            ResetModifiersButton.Icon.Tint = SkinV2Color.Parse(Config.TextColor);
            ResetModifiersButton.Hovered += (sender, args) =>
            {
                ResetModifiersButton.Icon.ClearAnimations(AnimationProperty.Alpha);
                ResetModifiersButton.Icon.FadeTo(0.75f, Easing.Linear, 75);
            };
            ResetModifiersButton.LeftHover += (sender, args) =>
            {
                ResetModifiersButton.Icon.ClearAnimations(AnimationProperty.Alpha);
                ResetModifiersButton.Icon.FadeTo(1, Easing.Linear, 75);
            };

            ModifiersButtonBaseWidth = ModifiersButton.Width;
            ModifiersButton.Width = ModifiersButtonBaseWidth;
            ModifiersButton.WidthMode = ButtonSizeMode.Fixed;

            LeaderboardControl = new Container
            {
                Parent = Header,
                Size = new ScalableVector2(LeaderboardConfig.TypeDropdownWidth, LeaderboardConfig.HeaderHeight)
            };

            LeaderboardTypeDropdown = new V2Dropdown<LeaderboardType>(LeaderboardConfig.TypeDropdownWidth, ConfigManager.LeaderboardSection,
                CreateLeaderboardEntries(), FontManager.GetWobbleFont(DropdownStyle.Font), DropdownStyle, OverlayHost)
            {
                Parent = LeaderboardControl,
                Position = new ScalableVector2(0, 0),
                Size = new ScalableVector2(LeaderboardConfig.TypeDropdownWidth, LeaderboardConfig.HeaderHeight)
            };
            RefreshModifierIcons();

            TheaterControl = new Container
            {
                Parent = Header,
                Alignment = Alignment.MidRight,
                Size = new ScalableVector2(1, LeaderboardConfig.HeaderHeight)
            };

            TheaterToggleButton = new RoundedButton(OnTheaterToggleClicked)
            {
                Parent = TheaterControl,
                Size = new ScalableVector2(MapViewButtonSize, LeaderboardConfig.HeaderHeight),
                CornerRadii = new RoundedRectCornerRadii(Config.CornerRadius, 0, 0, Config.CornerRadius),
                Tint = SkinV2Color.Parse(Config.SelectedButtonColor),
                PerformHoverFade = true
            };
            TheaterToggleButton.SetIcon(GlobalIcons.Get(GlobalIcon.Theatre), new Vector2(Math.Min(MapViewButtonSize, LeaderboardConfig.HeaderHeight)));
            TheaterToggleTooltipRegistration = TheaterToggleButton.AddTooltip(new TooltipOptions("Toggle Theater mode")
            {
                Anchor = TooltipAnchor.BottomCenter
            });

            TheaterWatchButton = new RoundedButton(OnTheaterWatchClicked)
            {
                Parent = TheaterControl,
                Position = new ScalableVector2(MapViewButtonSize, 0),
                Size = new ScalableVector2(1, LeaderboardConfig.HeaderHeight),
                CornerRadii = new RoundedRectCornerRadii(0, Config.CornerRadius, Config.CornerRadius, 0),
                PerformHoverFade = true,
                Visible = false
            };
            SkinV2FillRenderer.Bind(TheaterWatchButton, SkinV2FillRenderer.Resolve(Skin, LeaderboardConfig.WatchButtonBackground));
            TheaterControl.Width = TheaterToggleButton.Width;
            TheaterWatchTooltipRegistration = TheaterWatchButton.AddTooltip(new TooltipOptions("Watch selected replays")
            {
                Anchor = TooltipAnchor.BottomCenter
            });

            MapViewButton = new RoundedButton((sender, args) => toggleMapPreview())
            {
                Parent = Header,
                Alignment = Alignment.MidRight,
                X = -Config.Padding,
                Size = new ScalableVector2(MapViewButtonSize, MapViewButtonSize),
                CornerRadius = Config.CornerRadius,
                PerformHoverFade = true
            };
            MapViewButton.SetIcon(GlobalIcons.Get(GlobalIcon.ViewMap), new Vector2(MapViewButtonSize, MapViewButtonSize));

            HeaderGap = new Container { Parent = Layout };
            Layout.SetItemOptions(HeaderGap, new FlexItemOptions { Basis = Config.Gap, Shrink = 0 });

            Content = CreatePanel(Config.Content, out var contentBackground);
            ContentBackground = contentBackground;
            Layout.SetItemOptions(Content, new FlexItemOptions { Basis = 0, Grow = 1, Shrink = 1 });
            Content.SizeChanged += OnContentSizeChanged;

            LeaderboardContent = new Container { Parent = Content };
            ModifiersContent = new Container { Parent = Content };
            MapViewContent = new Container { Parent = Content };

            FooterGap = new Container { Parent = Layout };
            Layout.SetItemOptions(FooterGap, new FlexItemOptions { Basis = 0, Shrink = 0 });

            Footer = CreatePanel(Config.Footer, out var footerBackground);
            FooterBackground = footerBackground;
            PersonalBestBackground = CreateBackground(Footer, PersonalBestConfig.Background);
            Layout.SetItemOptions(Footer, new FlexItemOptions { Basis = 0, Shrink = 0 });
            Footer.SizeChanged += OnFooterSizeChanged;
            LeaderboardFooterContent = new Container { Parent = Footer };
            ModifiersFooterContent = new Container { Parent = Footer };

            SizeChanged += OnSizeChanged;
            ActivePanel.ValueChanged += OnActivePanelChanged;
            ModManager.ModsChanged += OnModsChanged;
            JudgementWindowsDatabaseCache.Selected.ValueChanged += OnJudgementWindowChanged;
            JudgementWindowsDatabaseCache.PresetsChanged += OnJudgementPresetsChanged;
            MapManager.Selected.ValueChanged += OnSelectedMapChanged;
            TheaterSelection.Changed += OnTheaterSelectionChanged;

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
                PerformHoverFade = true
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
            Sprite? rateIcon = null;

            if (!ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, JudgementWindowsDatabaseCache.Standard))
            {
                var judgementBadge = new JudgementWindowBadgeView(JudgementWindowsDatabaseCache.Selected.Value)
                {
                    Parent = ModifiersButton,
                    Alignment = Alignment.MidLeft
                };
                judgementBadge.SetUsePreviousSpriteBatchOptions(true);
                ModifierIcons.Add(judgementBadge);
            }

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
            var hasMods = IsSkinEditorOpen || ModManager.CurrentModifiersList.Count > 0;
            var iconWidth = GlobalGameplayAssets.ModDisplaySize.X;
            var leadingControlWidth = ActivePanel.Value == SelectContainerPanel.Leaderboard
                ? LeaderboardControl.Width
                : LeaderboardButton.Width;

            ModifiersButton.Label.Visible = true;
            ResetModifiersButton.Visible = hasMods;
            ResetModifiersButton.IsInteractionEnabled = hasMods && !IsSkinEditorOpen;

            var defaultIconStep = iconWidth - 6;
            var iconStart = Config.ButtonHorizontalPadding + ModifiersButton.Label.Width + Config.ButtonGap;
            var desiredIconsWidth = count > 0 ? ModifierIcons[count - 1].Width + defaultIconStep * (count - 1) : 0;
            var resetWidth = hasMods ? ResetModifiersButton.Width : 0;
            var desiredButtonWidth = ModifiersButtonBaseWidth + (count > 0 ? Config.ButtonGap + desiredIconsWidth : 0) + resetWidth;

            var minimumButtonWidth = ModifiersButtonBaseWidth + resetWidth;
            var maximumButtonWidth = HeaderLayout.Width > 0 ? Math.Max(minimumButtonWidth, HeaderLayout.Width - leadingControlWidth - Config.ButtonGap) : desiredButtonWidth;
            var buttonWidth = Math.Min(desiredButtonWidth, maximumButtonWidth);

            var availableIconWidth = Math.Max(0, buttonWidth - iconStart - Config.ButtonHorizontalPadding - resetWidth);
            var iconStep = count <= 1 ? 0 : Math.Min(defaultIconStep, Math.Max(0, (availableIconWidth - ModifierIcons[count - 1].Width) / (count - 1)));

            for (var i = 0; i < count; i++)
                ModifierIcons[i].X = iconStart + iconStep * i;

            ModifiersButton.Width = buttonWidth;
            HeaderLayout.SetItemOptions(ModifiersButton, new FlexItemOptions { Basis = ModifiersButton.Width, Shrink = 0 });

            HeaderLayout.RefreshLayout();
        }

        private static IReadOnlyList<DropdownEntry<LeaderboardType>> CreateLeaderboardEntries() =>
            Enum.GetValues(typeof(LeaderboardType)).Cast<LeaderboardType>()
                .Select(type => (DropdownEntry<LeaderboardType>) new DropdownOption<LeaderboardType>(type, SelectionLocalization.Get(type.ToString())))
                .ToList();

        /// <summary>
        ///     Returns the active atlas icon for a modifier
        /// </summary>
        private static TextureRegion GetModifierIcon(ModIdentifier identifier)
        {
            var modifier = ModManager.CurrentModifiersList.Find(x => x.ModIdentifier == identifier);
            return modifier is ModSpeed ? GlobalGameplayAssets.GetRate(ModHelper.GetRateFromMods(ModManager.Mods)) : GlobalGameplayAssets.GetMod(identifier);
        }

        private Container CreatePanel(SkinV2FillConfig config, out NineSliceSprite background)
        {
            var panel = new Container { Parent = Layout };
            background = CreateBackground(panel, config);
            return panel;
        }

        private NineSliceSprite CreateBackground(Container panel, SkinV2FillConfig config)
        {
            var margin = (int) Math.Ceiling(Config.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            var defaultBackground = RoundedRectTextureCache.Get(textureSize, textureSize, Config.CornerRadius);
            var panelBackground = new SkinV2FillSprite
            {
                Parent = panel,
                UsePreviousSpriteBatchOptions = true
            };
            var fill = SkinV2FillRenderer.Resolve(Skin, config);
            SkinV2FillRenderer.Bind(panelBackground, panel, fill, defaultBackground, margin);
            return panelBackground;
        }

        private void OnSizeChanged(object? sender, ScalableVector2 size)
        {
            Layout.Size = size;
            LayoutHeaderControls();
            Layout.RefreshLayout();
        }

        private void LayoutHeaderControls()
        {
            MapViewButton.X = -Config.Padding;
            TheaterControl.X = -Config.Padding - MapViewButtonSize - TheaterMapViewGap;

            var reservedWidth = MapViewButtonSize + Config.ButtonGap + (TheaterControl.Visible ? TheaterControl.Width + TheaterMapViewGap : 0);

            HeaderLayout.Size = new ScalableVector2(
                Math.Max(1, Width - Config.Padding * 2 - reservedWidth),
                Config.HeaderHeight);

            LayoutModifierIcons();
        }

        private void OnContentSizeChanged(object? sender, ScalableVector2 size)
        {
            LeaderboardContent.Size = size;
            ModifiersContent.Size = size;
            MapViewContent.Size = size;
            if (MapPreviewClip != null)
                MapPreviewClip.Size = size;
            if (MapPreviewContent != null)
                MapPreviewContent.Size = size;
            if (LeaderboardPanel != null)
                LeaderboardPanel.Size = size;
            if (ModifiersPanel != null)
                ModifiersPanel.Size = size;
        }

        private void OnFooterSizeChanged(object? sender, ScalableVector2 size)
        {
            LeaderboardFooterContent.Size = size;
            ModifiersFooterContent.Size = size;
        }

        private void OnActivePanelChanged(object? sender, BindableValueChangedEventArgs<SelectContainerPanel> args)
        {
            if (args.Value != SelectContainerPanel.Modifiers)
            {
                ModifiersPanel?.UnfocusRateInput();
                ModifiersPanel?.CloseJudgementDropdown();
            }

            if (args.Value != SelectContainerPanel.Leaderboard)
            {
                LeaderboardTypeDropdown.CloseImmediately();
                TheaterSelection.SetEnabled(false);
            }

            RefreshSelectedPanel();
        }

        private void OnModsChanged(object? sender, ModsChangedEventArgs args) => RefreshModifierIcons();

        private void OnJudgementWindowChanged(object? sender, BindableValueChangedEventArgs<JudgementWindows> args) => RefreshModifierIcons();

        private void OnJudgementPresetsChanged(object? sender, EventArgs args) => AddScheduledUpdate(() =>
        {
            if (!IsDisposed)
                RefreshModifierIcons();
        });

        private void OnTheaterToggleClicked(object? sender, EventArgs args)
        {
            if (!IsSkinEditorOpen)
                TheaterSelection.SetEnabled(!TheaterSelection.Enabled);
        }

        private void OnTheaterWatchClicked(object? sender, EventArgs args)
        {
            if (IsSkinEditorOpen || !TheaterSelection.Enabled || IsLoadingReplays)
                return;

            var selectedScores = TheaterSelection.SelectedScores.ToList();
            if (selectedScores.Count < 2)
            {
                NotificationManager.Show(NotificationLevel.Warning, "Select at least 2 scores to watch.");
                return;
            }

            var map = MapManager.Selected.Value;
            var game = (QuaverGame) GameBase.Game;
            var screen = game.CurrentScreen;
            IsLoadingReplays = true;

            DialogManager.Show(new LoadingDialog("Loading Replays", "Loading selected replays. Please wait...", () =>
            {
                if (!TryLoadReplays(selectedScores, out var replays, out var error))
                {
                    NotificationManager.Show(NotificationLevel.Error, error);
                    AddScheduledUpdate(() => IsLoadingReplays = false);
                    return;
                }

                AddScheduledUpdate(() =>
                {
                    IsLoadingReplays = false;
                    if (IsDisposed || !ReferenceEquals(game.CurrentScreen, screen))
                        return;

                    if (!ReferenceEquals(MapManager.Selected.Value, map))
                    {
                        NotificationManager.Show(NotificationLevel.Warning, "The selected map changed while loading replays.");
                        return;
                    }

                    screen.Exit(() => new TournamentScreen(replays));
                });
            }));
        }

        internal static bool TryLoadReplays(IReadOnlyList<Score> scores, out List<Replay> replays, out string error)
        {
            replays = new List<Replay>(scores.Count);
            error = string.Empty;

            foreach (var score in scores)
            {
                Replay replay;
                try
                {
                    if (score.IsOnline)
                        replay = score.DownloadOnlineReplay();
                    else
                    {
                        var path = Path.Combine(ConfigManager.DataDirectory.Value, "r", $"{score.Id}.qr");
                        if (!File.Exists(path))
                        {
                            error = $"Replay for {score.Name} could not be found.";
                            return false;
                        }

                        replay = new Replay(path);
                    }
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, LogType.Runtime);
                    error = $"Replay for {score.Name} could not be loaded.";
                    return false;
                }

                if (replay == null)
                {
                    error = $"Replay for {score.Name} could not be downloaded.";
                    return false;
                }

                if (!string.Equals(replay.MapMd5, score.MapMd5, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Replay for {score.Name} belongs to another map.";
                    return false;
                }

                if (replays.Count > 0 && !string.Equals(replay.MapMd5, replays[0].MapMd5, StringComparison.OrdinalIgnoreCase))
                {
                    error = "All selected replays must belong to the same map.";
                    return false;
                }

                replays.Add(replay);
            }

            return true;
        }

        private void OnTheaterSelectionChanged()
        {
            var enabled = TheaterSelection.Enabled;
            TheaterToggleButton.CornerRadii = enabled ? new RoundedRectCornerRadii(Config.CornerRadius, 0, 0, Config.CornerRadius) : RoundedRectCornerRadii.All(Config.CornerRadius);
            TheaterToggleButton.Tint = SkinV2Color.Parse(enabled ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
            TheaterToggleButton.IsClickable = ActivePanel.Value == SelectContainerPanel.Leaderboard && !IsSkinEditorOpen;
            TheaterToggleButton.IsInteractionEnabled = TheaterToggleButton.IsClickable;

            if (enabled)
            {
                TheaterWatchButton.SetLabel(FontManager.GetWobbleFont(Config.Font), $"Watch ({TheaterSelection.SelectedScores.Count})", Config.FontSize, SkinV2Color.Parse(Config.TextColor));
                TheaterWatchButton.Width = TheaterWatchButton.Label.Width + Config.ButtonHorizontalPadding * 2;
            }

            TheaterWatchButton.Visible = enabled;
            TheaterWatchButton.UpdateWhenInvisible = enabled;
            TheaterWatchButton.IsClickable = enabled && ActivePanel.Value == SelectContainerPanel.Leaderboard && !IsSkinEditorOpen;
            TheaterWatchButton.IsInteractionEnabled = TheaterWatchButton.IsClickable;
            TheaterControl.Width = TheaterToggleButton.Width + (enabled ? TheaterWatchButton.Width : 0);
            
            LayoutHeaderControls();
        }

        private void OnSelectedMapChanged(object? sender, BindableValueChangedEventArgs<Map> args) => TheaterSelection.Clear();

        private void RefreshHeaderButtonTints()
        {
            var leaderboardSelected = ActivePanel.Value == SelectContainerPanel.Leaderboard;
            var modifiersSelected = ActivePanel.Value == SelectContainerPanel.Modifiers;
            var mapPreviewSelected = ActivePanel.Value == SelectContainerPanel.MapPreview;

            LeaderboardButton.Tint = SkinV2Color.Parse(leaderboardSelected ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
            ModifiersButton.Tint = SkinV2Color.Parse(modifiersSelected ? Config.SelectedButtonColor : Config.UnselectedButtonColor);
            OnTheaterSelectionChanged();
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
            else if (mapPreviewSelected)
                EnsureMapPreviewPanel();

            Layout.SetItemOptions(HeaderGap, new FlexItemOptions { Basis = mapPreviewSelected ? 0 : Config.Gap, Shrink = 0 });
            RefreshHeaderButtonTints();

            UpdateLeaderboardHeaderControl(leaderboardSelected);

            LeaderboardControl.Visible = leaderboardSelected;
            LeaderboardControl.UpdateWhenInvisible = leaderboardSelected;
            LeaderboardTypeDropdown.Visible = leaderboardSelected;
            LeaderboardTypeDropdown.UpdateWhenInvisible = leaderboardSelected;
            LeaderboardButton.Visible = !leaderboardSelected;
            LeaderboardButton.UpdateWhenInvisible = !leaderboardSelected;
            TheaterControl.Visible = leaderboardSelected;
            TheaterControl.UpdateWhenInvisible = leaderboardSelected;
            TheaterToggleButton.IsClickable = leaderboardSelected && !IsSkinEditorOpen;
            TheaterToggleButton.IsInteractionEnabled = TheaterToggleButton.IsClickable;
            TheaterWatchButton.IsClickable = leaderboardSelected && TheaterSelection.Enabled && !IsSkinEditorOpen;
            TheaterWatchButton.IsInteractionEnabled = TheaterWatchButton.IsClickable;
            
            if (!leaderboardSelected)
            {
                TheaterToggleButton.Update(new GameTime());
                TheaterWatchButton.Update(new GameTime());
            }

            LayoutHeaderControls();

            LeaderboardContent.Visible = leaderboardSelected;
            LeaderboardContent.UpdateWhenInvisible = leaderboardSelected;
            LeaderboardPanel?.SetActive(leaderboardSelected);

            ModifiersContent.Visible = modifiersSelected;
            ModifiersContent.UpdateWhenInvisible = modifiersSelected;

            MapViewContent.Visible = mapPreviewSelected;
            MapViewContent.UpdateWhenInvisible = mapPreviewSelected;

            ContentBackground.Visible = !mapPreviewSelected;
            ContentBackground.UpdateWhenInvisible = !mapPreviewSelected;
            if (MapPreviewClip != null)
            {
                MapPreviewClip.Visible = mapPreviewSelected;
                MapPreviewClip.UpdateWhenInvisible = mapPreviewSelected;
            }
            if (MapPreviewContent != null)
            {
                MapPreviewContent.Visible = mapPreviewSelected;
                MapPreviewContent.UpdateWhenInvisible = mapPreviewSelected;
            }

            var leaderboardFooterVisible = leaderboardSelected && (LeaderboardPanel?.HasPersonalBest == true ||
                Preview is LeaderboardPreview.PersonalBest or LeaderboardPreview.EmptyPersonalBest);
            var footerHeight = leaderboardFooterVisible
                ? Config.LeaderboardFooterHeight
                : modifiersSelected ? Config.ModifiersFooterHeight : 0;
            var footerVisible = footerHeight > 0;
            FooterBackground.Visible = modifiersSelected;
            PersonalBestBackground.Visible = leaderboardFooterVisible;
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

                if (LeaderboardControl.Parent != HeaderLayout)
                    LeaderboardControl.Parent = HeaderLayout;

                HeaderLayout.SetItemOptions(LeaderboardControl, new FlexItemOptions { Basis = LeaderboardControl.Width, Shrink = 0, Order = -1 });
                return;
            }

            if (LeaderboardControl.Parent == HeaderLayout)
                LeaderboardControl.Parent = Header;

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

            LeaderboardPanel = new LeaderboardPanel(Skin, LeaderboardConfig, PersonalBestConfig, LeaderboardFooterContent, TheaterSelection, ShowScoreMenu)
            {
                Parent = LeaderboardContent,
                Size = LeaderboardContent.Size
            };
            LeaderboardPanel.PersonalBestAvailabilityChanged += OnPersonalBestAvailabilityChanged;
            LeaderboardPanel.SetPreview(Preview);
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

        /// <summary>
        ///     Reuses the V1 autoplay preview
        /// </summary>
        private void EnsureMapPreviewPanel()
        {
            if (MapPreviewContent != null)
                return;

            MapPreviewClip = new HorizontalClippingContainer
            {
                Parent = MapViewContent,
                Size = MapViewContent.Size
            };

            MapPreviewContent = new SelectMapPreviewContainer(IsPlayTestingInPreview, ActivePanel, (int) Math.Max(1, Content.Height), 
                playfieldOffsetY: MapPreviewPlayfieldOffsetY, seekBarOffsetX: MapPreviewSeekBarOffsetX)
            {
                Parent = MapPreviewClip,
                Size = Content.Size,
                X = -49
            };
        }

        public override void Destroy()
        {
            TheaterToggleTooltipRegistration?.Dispose();
            TheaterWatchTooltipRegistration?.Dispose();
            
            ActivePanel.ValueChanged -= OnActivePanelChanged;
            ModManager.ModsChanged -= OnModsChanged;
            JudgementWindowsDatabaseCache.Selected.ValueChanged -= OnJudgementWindowChanged;
            JudgementWindowsDatabaseCache.PresetsChanged -= OnJudgementPresetsChanged;
            MapManager.Selected.ValueChanged -= OnSelectedMapChanged;
            TheaterSelection.Changed -= OnTheaterSelectionChanged;

            if (LeaderboardPanel != null)
                LeaderboardPanel.PersonalBestAvailabilityChanged -= OnPersonalBestAvailabilityChanged;

            base.Destroy();
        }
    }
}
