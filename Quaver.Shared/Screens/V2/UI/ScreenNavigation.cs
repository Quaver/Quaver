using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.Server.Client;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Graphics.Overlays.Hub;
using Quaver.Shared.Graphics.Overlays.V2Chatting;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.Main.UI;
using Quaver.Shared.Screens.V2.Options;
using Quaver.Shared.Screens.V2.Profile;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Audio.Tracks;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Navigation;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.UI
{
    /// <summary>
    ///     Shared top and bottom chrome for replacement screens.
    /// </summary>
    internal sealed class ScreenNavigation : Container
    {
        public const string ElementKey = "quaver-screen-navigation";

        public static float TopSafetyGap
        {
            get
            {
                if (ScreenManager.TryGetElement<ScreenNavigation>(ElementKey, out var navigation))
                    return navigation.Config.EdgePadding;

                return SkinV2Spacing.SpacingXs;
            }
        }

        private const int LogoEnterAnimationDuration = 220;

        private const int LogoExitAnimationDuration = 180;

        private const int ButtonEnterAnimationDuration = 100;

        private static readonly Rectangle BundledLogoSourceRectangle = new Rectangle(0, 0, 153, 132);

        private const int BundledLogoTextureWidth = 53;

        private const int BundledLogoTextureHeight = 46;

        private SkinStoreV2Lease Skin { get; }

        private SkinV2NavigationConfig Config { get; }

        private SkinV2BrandConfig BrandConfig { get; }

        private SkinV2FooterMusicPlayerConfig MusicPlayerConfig { get; }

        private NavigationBar TopBar { get; }

        private NavigationBar BottomBar { get; }

        private MusicPlaybackController MusicPlayback { get; }

        private Container MusicPlayerHost { get; set; } = null!;

        private FooterMusicPlayer MusicPlayer { get; set; } = null!;

        private bool HasMusicPlayer => MusicPlayer != null && !MusicPlayer.IsDisposed && MusicPlayerHost.Parent == BottomBar;

        internal Drawable VolumeDialogAnchor => (HasMusicPlayer ? MusicPlayer.VolumeDialogAnchor : null)!;

        internal Drawable QueueDialogAnchor => (HasMusicPlayer ? MusicPlayer.QueueDialogAnchor : null)!;

        internal MusicPlaybackController MusicPlaybackController => MusicPlayback;

        internal Drawable TopBarAnchor => TopBar;

        internal Drawable BottomBarAnchor => BottomBar;

        internal Drawable MusicPlayerAnchor => (HasMusicPlayer ? MusicPlayer : null)!;

        internal Drawable SelectionStatsEditorSurface => (HasMusicPlayer ? MusicPlayer.SelectionStatsEditorSurface : null)!;
        internal Drawable MusicPlayerBackgroundEditorSurface => (HasMusicPlayer ? MusicPlayer.BackgroundEditorSurface : null)!;
        internal Drawable MusicPlayerControlsEditorSurface => (HasMusicPlayer ? MusicPlayer.ControlsEditorSurface : null)!;
        internal Drawable MusicPlayerTitleEditorSurface => (HasMusicPlayer ? MusicPlayer.SelectionTitleEditorSurface : null)!;
        internal Drawable MusicPlayerTimeEditorSurface => (HasMusicPlayer ? MusicPlayer.TimeEditorSurface : null)!;

        private VolumeDialog VolumeDialog { get; set; } = null!;

        private MusicQueueDialog MusicQueueDialog { get; set; } = null!;

        private HeaderScreenNavigation HeaderControls { get; }

        private ProfileSummary ProfileButton => HeaderControls.ProfileButton;

        private bool AccountDropdownOpen { get; set; }

        private RoundedButton DonateButton { get; }

        private RoundedButton HubButton { get; }

        private TextureRegion HubListIcon { get; }

        private TextureRegion HubMenuIcon { get; }

        private OnlineHub SubscribedOnlineHub { get; set; } = null!;

        private List<Drawable> NavigationButtons { get; } = new List<Drawable>();

        private List<Drawable> FooterButtons { get; } = new List<Drawable>();

        private List<Drawable> TopLayoutButtons { get; } = new List<Drawable>();

        private Container InactiveControls { get; }

        private Dictionary<string, ApplicationButtonEntry> ApplicationButtons { get; } = new();

        private Dictionary<FooterLayout, List<(Drawable Item, NavigationBarRegion Region)>> CachedFooters { get; } = new();

        private Action SelectionBackAction { get; set; } = null!;

        private Action SelectionEditAction { get; set; } = null!;

        private Action SelectionPlayAction { get; set; } = null!;
        private Action SelectionCreatePlaylistAction { get; set; } = null!;
        private Action SelectionViewMapAction { get; set; } = null!;

        private Action LobbyBackAction { get; set; } = null!;

        private Action LobbyQuickMatchAction { get; set; } = null!;

        private Action LobbyCreateGameAction { get; set; } = null!;

        private Action DownloadBackAction { get; set; } = null!;

        private List<DelayedButtonReveal> DelayedButtonReveals { get; } =
            new List<DelayedButtonReveal>();

        private Dictionary<string, Texture2D> BundledLogoTextures { get; } =
            new Dictionary<string, Texture2D>();

        private Sprite ApplicationLogo { get; set; } = null!;

        private Container ApplicationLogoSlot { get; set; } = null!;

        private bool ApplicationLogoUsesBundledAsset { get; set; }

        private Container OutgoingApplicationLogoSlot { get; set; } = null!;

        private double OutgoingApplicationLogoTimeRemaining { get; set; }

        private FooterLayout? CurrentFooterLayout { get; set; }

        private TopLayout? CurrentTopLayout { get; set; }

        private QuaverScreenType CurrentActiveScreen { get; set; } = QuaverScreenType.None;

        private string Language { get; } = ConfigManager.Language.Value;

        private ScreenNavigation(SkinV2Config? previewConfig = null)
        {
            Skin = SkinManager.AcquireV2();
            var rootConfig = previewConfig ?? Skin.Config;
            InactiveControls = new Container
            {
                Parent = this,
                Visible = false,
                UpdateWhenInvisible = false
            };
            Config = rootConfig.Shared.Navigation;
            BrandConfig = rootConfig.Shared.Brand;
            MusicPlayerConfig = rootConfig.Shared.MusicPlayer;
            Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);

            MusicPlayback = new MusicPlaybackController(() => HasMusicPlayer && CurrentFooterLayout != FooterLayout.Download);

            TopBar = CreateBar(Alignment.TopLeft, Config.Bar);
            BottomBar = CreateBar(Alignment.BotLeft, Config.Footer);

            HeaderControls = new HeaderScreenNavigation(Config);
            ProfileButton.Clicked += OnProfileClicked;
            ProfileButton.AddTooltip(new TooltipOptions(LocalizationManager.Get("Screen_Multiplayer_ViewProfile"))
            {
                Anchor = TooltipAnchor.BottomCenter,
                MaximumWidth = 240
            });

            HubListIcon = GlobalIcons.Get(GlobalIcon.BurgerRedDot);
            HubMenuIcon = GlobalIcons.Get(GlobalIcon.Burger);
            DonateButton = AddIconButton(TopBar, NavigationBarRegion.Right,
                GlobalIcons.Get(GlobalIcon.Heart),
                LocalizationManager.Get("Screen_Main_Menu_Donate"), ShowDonateMessage,
                TooltipAnchor.BottomCenter);
            HubButton = AddIconButton(TopBar, NavigationBarRegion.Right, HubMenuIcon,
                "Online Hub", ToggleOnlineHub, TooltipAnchor.BottomCenter);

            ShowMainTopBar();
            ShowDefaultFooter();
        }

        public void ShowMainTopBar()
        {
            if (CurrentTopLayout == TopLayout.Main)
                return;

            var animateButtonsEntrance = CurrentTopLayout == TopLayout.Application;
            if (animateButtonsEntrance)
                BeginApplicationLogoExit();

            var buttons = new List<RoundedButton>();
            SetTopBar(layout =>
            {
                buttons.Add(layout.AddIconButton(NavigationBarRegion.Left, GlobalIcons.Get(GlobalIcon.Chat),
                    LocalizationManager.Get("Screen_Options_ToggleChatOverlay"), ToggleChat));
                buttons.Add(layout.AddIconButton(NavigationBarRegion.Left, GlobalIcons.Get(GlobalIcon.Edit),
                    LocalizationManager.Get("SkinEditor_Title"), ToggleSkinEditor));
                layout.AddSharedRightControls();
            });

            AttachOutgoingApplicationLogo();
            if (animateButtonsEntrance)
                AnimateNavigationButtonsEntrance(buttons, LogoExitAnimationDuration);

            CurrentTopLayout = TopLayout.Main;
            CurrentActiveScreen = QuaverScreenType.Menu;
        }

        public void ShowApplicationTopBar(QuaverScreenType activeScreen)
        {
            if (CurrentTopLayout == TopLayout.Application)
            {
                if (CurrentActiveScreen != activeScreen)
                {
                    foreach (var entry in ApplicationButtons.Values)
                        SetApplicationButtonActive(entry, IsApplicationButtonActive(entry.Screen, activeScreen));
                    CurrentActiveScreen = activeScreen;
                }
                return;
            }

            var animateLogoEntrance = CurrentTopLayout != TopLayout.Application;
            DestroyOutgoingApplicationLogo();

            var buttons = new List<RoundedButton>();
            SetTopBar(layout =>
            {
                layout.AddApplicationLogo();
                buttons.Add(AddBuiltInApplicationButton(layout, GlobalIcon.Home, "Screen_Main_Menu_Home", NavigateHome, QuaverScreenType.Menu, activeScreen));
                buttons.Add(AddBuiltInApplicationButton(layout, GlobalIcon.SinglePlayer, "Screen_Main_SinglePlayer", NavigateSinglePlayer, QuaverScreenType.Select, activeScreen));
                buttons.Add(AddBuiltInApplicationButton(layout, GlobalIcon.Multiplayer, "Screen_Main_Multiplayer", NavigateMultiplayer, QuaverScreenType.Multiplayer, activeScreen));
                buttons.Add(AddBuiltInApplicationButton(layout, GlobalIcon.Download, "Screen_Download_Download", NavigateDownload, QuaverScreenType.Download, activeScreen));
                buttons.Add(AddBuiltInApplicationButton(layout, GlobalIcon.Chat, "Screen_Main_Menu_Chat", ToggleChat, QuaverScreenType.None, activeScreen));
                buttons.Add(AddBuiltInApplicationButton(layout, GlobalIcon.Edit, "SkinEditor_Title", ToggleSkinEditor, QuaverScreenType.None, activeScreen));
                layout.AddSharedRightControls();
            });

            if (animateLogoEntrance)
            {
                AnimateApplicationLogoEntrance();
                AnimateNavigationButtonsEntrance(buttons, LogoEnterAnimationDuration);
            }

            CurrentTopLayout = TopLayout.Application;
            CurrentActiveScreen = activeScreen;
        }

        public void ShowDefaultFooter()
        {
            ShowBuiltInFooter(FooterLayout.Default, FooterLayout.Default, false, AddDefaultFooterButtons);
        }

        public void HideFooterForDownload()
        {
            SetFooter(null!);
            BottomBar.Visible = false;
        }

        public void ShowDownloadFooter(Action backAction, Action previousAction, Action nextAction,
            Func<IAudioTrack?> getTrack, Action togglePlayback, Func<double, bool> seek)
        {
            ShowBuiltInFooter(FooterLayout.Download, FooterLayout.Download, false, layout =>
            {
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.Back, "Screen_Selection_Back", () => DownloadBackAction?.Invoke()));
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.Options, "Screen_Main_Options", () => DialogManager.Show(new OptionsV2Dialog())));
            });

            DownloadBackAction = backAction;
            MusicPlayer?.SetExternalPlayback(getTrack, togglePlayback, seek, previousAction, nextAction);
        }

        public void ShowMainFooter()
        {
            ShowBuiltInFooter(FooterLayout.Main, FooterLayout.Default, true, AddDefaultFooterButtons);
        }

        public void ShowSelectionFooter(Action backAction, Action editAction, Action playAction, Action createPlaylistAction, Action viewMapAction, bool showCreatePlaylist, Action previousAction, Action nextAction)
        {
            var footer = showCreatePlaylist ? FooterLayout.SelectionPlaylist : FooterLayout.Selection;
            ShowBuiltInFooter(footer, footer, false, layout =>
            {
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.Back, "Screen_Selection_Back", () => SelectionBackAction?.Invoke()));
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.Options, "Screen_Main_Options", () => DialogManager.Show(new OptionsV2Dialog())));
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.ViewMap, "Screen_Selection_ViewMap", () => SelectionViewMapAction?.Invoke()));
                if (showCreatePlaylist)
                {
                    layout.AddRoundedButton(NavigationBarRegion.Right,
                        CreateFooterActionButtonOptions(GlobalIcon.CreatePlaylist, "Screen_Selection_CreatePlaylist", () => SelectionCreatePlaylistAction?.Invoke()));
                }
                layout.AddRoundedButton(NavigationBarRegion.Right,
                    CreateFooterActionButtonOptions(GlobalIcon.Edit, "Screen_Selection_Edit", () => SelectionEditAction?.Invoke()));
                layout.AddRoundedButton(NavigationBarRegion.Right,
                    CreateFooterActionButtonOptions(GlobalIcon.Play, "Screen_Selection_Play", () => SelectionPlayAction?.Invoke()));
            });

            // Cached controls must always invoke the current screen, including after a skin reload.
            SelectionBackAction = backAction;
            SelectionEditAction = editAction;
            SelectionPlayAction = playAction;
            SelectionCreatePlaylistAction = createPlaylistAction;
            SelectionViewMapAction = viewMapAction;
            MusicPlayer.SetSelectionActions(previousAction, nextAction);
        }

        public void ShowMultiplayerLobbyFooter(Action backAction, Action quickMatchAction, Action createGameAction)
        {
            ShowBuiltInFooter(FooterLayout.MultiplayerLobby, FooterLayout.MultiplayerLobby, false, layout =>
            {
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.Back, "Screen_Selection_Back", () => LobbyBackAction?.Invoke()));
                layout.AddRoundedButton(NavigationBarRegion.Left,
                    CreateFooterActionButtonOptions(GlobalIcon.Options, "Screen_Main_Options", () => DialogManager.Show(new OptionsV2Dialog())));
                layout.AddRoundedButton(NavigationBarRegion.Right,
                    CreateFooterActionButtonOptions(null, "Screen_MultiplayerLobby_QuickMatch", () => LobbyQuickMatchAction?.Invoke()));
                layout.AddRoundedButton(NavigationBarRegion.Right,
                    CreateFooterActionButtonOptions(null, "Screen_MultiplayerLobby_CreateGame", () => LobbyCreateGameAction?.Invoke()));
            });

            LobbyBackAction = backAction;
            LobbyQuickMatchAction = quickMatchAction;
            LobbyCreateGameAction = createGameAction;
        }

        private NavigationBarButtonOptions CreateFooterActionButtonOptions(GlobalIcon? icon, string localizationKey, Action action) => new()
        {
            IconRegion = icon.HasValue ? GlobalIcons.Get(icon.Value) : (TextureRegion?) null,
            IconSize = new Vector2(Config.Button.IconSize, Config.Button.IconSize),
            Text = LocalizationManager.Get(localizationKey),
            Font = FontManager.GetWobbleFont(Fonts.InterBold),
            FontSize = SkinV2FontSizesConfig.TextBase,
            Width = Config.Button.Size,
            WidthMode = ButtonSizeMode.Auto,
            Height = Config.Button.Size,
            AutoSizePadding = new Vector2(icon.HasValue ? Config.EdgePadding : Config.EdgePadding * 2, 0),
            CornerRadius = Config.Button.CornerRadius,
            BackgroundColor = SkinV2Color.Parse(Config.Button.BackgroundColor),
            ForegroundColor = SkinV2Color.Parse(Config.Button.ForegroundColor),
            AlwaysShowLabel = icon.HasValue,
            ExpandedLabelRightPadding = Config.Button.ExpandedLabelRightPadding,
            ClickAction = NavigationClick(action)
        };

        private void ShowBuiltInFooter(FooterLayout layoutType, FooterLayout cacheKey, bool expanded, Action<ScreenNavigationLayout> configure)
        {
            BottomBar.Visible = true;
            if (CurrentFooterLayout == layoutType)
                return;

            ClearFooter();
            var layout = new ScreenNavigationLayout(this, BottomBar, FooterButtons, TooltipAnchor.TopCenter);
            if (CachedFooters.TryGetValue(cacheKey, out var items))
            {
                foreach (var entry in items)
                {
                    layout.Add(entry.Item, entry.Region);
                    NavigationButtons.Add(entry.Item);
                }
            }
            else
            {
                items = new List<(Drawable, NavigationBarRegion)>();
                configure(new ScreenNavigationLayout(this, BottomBar, FooterButtons, TooltipAnchor.TopCenter, items));
                CachedFooters.Add(cacheKey, items);
            }

            AddMusicPlayer(layout, expanded, layoutType is FooterLayout.Selection or FooterLayout.SelectionPlaylist, layoutType);
            CurrentFooterLayout = layoutType;
        }

        /// <summary>
        ///     Replaces the top bar contents. Screens may call this again whenever their state changes.
        /// </summary>
        public void SetTopBar(Action<ScreenNavigationLayout> configure)
        {
            ClearTopLayout();
            configure?.Invoke(new ScreenNavigationLayout(this, TopBar, TopLayoutButtons,
                TooltipAnchor.BottomCenter));
            CurrentTopLayout = TopLayout.Custom;
            CurrentActiveScreen = QuaverScreenType.None;
        }

        /// <summary>
        ///     Replaces the footer contents. Screens may call this again whenever their state changes.
        /// </summary>
        public void SetFooter(Action<ScreenNavigationLayout> configure)
        {
            BottomBar.Visible = true;
            ClearFooter();
            configure?.Invoke(new ScreenNavigationLayout(this, BottomBar, FooterButtons,
                TooltipAnchor.TopCenter));
            CurrentFooterLayout = FooterLayout.Custom;
        }

        public static ScreenNavigation EnsureAttached(Container parent, SkinV2Config? previewConfig = null)
        {
            if (ScreenManager.TryGetElement<ScreenNavigation>(ElementKey, out var navigation))
            {
                if (previewConfig == null && navigation.Skin.Generation == SkinManager.SkinV2?.Generation && navigation.Language == ConfigManager.Language.Value)
                {
                    if (navigation.Parent != parent)
                        navigation.Parent = parent;
                    navigation.ResetTransientState();
                    navigation.ResizeToWindow();
                    return navigation;
                }

                ScreenManager.RemoveElement(ElementKey);
            }

            navigation = new ScreenNavigation(previewConfig) { Parent = parent };
            ScreenManager.RegisterElement(ElementKey, navigation);
            return navigation;
        }

        public static ScreenNavigation ReplaceAttached(Container parent, SkinV2Config previewConfig)
        {
            ScreenManager.RemoveElement(ElementKey);
            return EnsureAttached(parent, previewConfig);
        }

        public IReadOnlyList<SkinEditorTarget> GetSkinEditorTargets()
        {
            var targets = new List<SkinEditorTarget>
            {
                SkinEditorTarget.Group("navigation", "Navigation"),
                new SkinEditorTarget("navigation-top",
                LocalizationManager.Get("SkinEditor_Component_TopNavigation"),
                "Shared.Navigation.Bar", TopBar),
                new SkinEditorTarget("navigation-bottom",
                LocalizationManager.Get("SkinEditor_Component_BottomNavigation"),
                "Shared.Navigation.Footer", BottomBar),
                new SkinEditorTarget("navigation-buttons",
                LocalizationManager.Get("SkinEditor_Component_NavigationButtons"),
                "Shared.Navigation.Button", NavigationButtons.ToArray()),
                new SkinEditorTarget("navigation-stats",
                LocalizationManager.Get("SkinEditor_Component_NavigationStats"),
                "Shared.Navigation.Stats", HeaderControls.StatsContainer),
                new SkinEditorTarget("navigation-profile",
                LocalizationManager.Get("SkinEditor_Component_Profile"),
                "Shared.Navigation.Profile", ProfileButton)
            };

            if (ApplicationLogoUsesBundledAsset && ApplicationLogo != null)
            {
                targets.Add(new SkinEditorTarget("brand-logo-accent",
                    LocalizationManager.Get("SkinEditor_Component_LogoAccent"),
                    "Shared.Brand", ApplicationLogo));
            }

            if (HasMusicPlayer)
                targets.Add(new SkinEditorTarget("footer-music-player",
                    LocalizationManager.Get("Screen_Main_Menu_Jukebox"), "Shared.MusicPlayer",
                    new[]
                    {
                        "Shared.MusicPlayer.VolumeDialog",
                        "Shared.MusicPlayer.MusicQueueDialog",
                        "Shared.MusicPlayer.SelectionStats",
                        "Shared.MusicPlayer.SelectionStatsDisplay",
                        "Shared.MusicPlayer.SelectionStatsBackgroundColor",
                        "Shared.MusicPlayer.SelectionStatsColor"
                    }, MusicPlayer));

            foreach (var target in targets.Where(target => !target.IsGroup))
                target.ParentId = target.Id == "footer-music-player" ? "jukebox" : "navigation";

            if (HasMusicPlayer)
                targets.Add(SkinEditorTarget.Group("jukebox", "Jukebox"));

            return targets;
        }

        public override void Update(GameTime gameTime)
        {
            ResizeToWindow();
            EnsureOnlineHubSubscription();
            if (CurrentFooterLayout != FooterLayout.Download)
                MusicPlayback.Update(gameTime);
            HandleVolumeShortcut();
            if (AccountDropdownOpen && MouseManager.IsUniqueClick(MouseButton.Left) && !ProfileButton.IsHovered &&
                GameBase.Game is QuaverGame game &&
                game.CurrentScreen?.ActiveLoggedInUserDropdown?.IsHovered() != true)
                ToggleAccountDropdown();

            if (DialogManager.Dialogs.Count == 0 && KeyboardManager.IsUniqueKeyPress(Keys.F10))
                ToggleAccountDropdown();

            base.Update(gameTime);
            UpdateOutgoingApplicationLogo(gameTime);
            UpdateDelayedButtonReveals(gameTime);
        }

        public override void Destroy()
        {
            if (SubscribedOnlineHub != null)
                SubscribedOnlineHub.UnreadStateChanged -= OnHubUnreadStateChanged;

            ProfileButton.Clicked -= OnProfileClicked;
            SelectionBackAction = null!;
            SelectionEditAction = null!;
            SelectionPlayAction = null!;
            SelectionCreatePlaylistAction = null!;
            SelectionViewMapAction = null!;
            LobbyBackAction = null!;
            LobbyQuickMatchAction = null!;
            LobbyCreateGameAction = null!;
            DownloadBackAction = null!;

            foreach (var entry in ApplicationButtons.Values)
                entry.TooltipRegistration?.Dispose();
            ApplicationButtons.Clear();

            MusicPlayback.Destroy();

            base.Destroy();

            foreach (var texture in BundledLogoTextures.Values)
                texture.Dispose();
            BundledLogoTextures.Clear();
            DelayedButtonReveals.Clear();
            Skin.Dispose();
        }

        private NavigationBar CreateBar(Alignment alignment, SkinV2NavigationBarConfig config)
        {
            var bar = new NavigationBar(WindowManager.Width, Config.GetBarHeight(), Color.Transparent)
            {
                Parent = this,
                Alignment = alignment,
                EdgePadding = Config.EdgePadding,
                ItemSpacing = Config.ItemSpacing
            };
            SkinV2Background.Apply(bar, Skin, config.Background);
            return bar;
        }

        private RoundedButton AddIconButton(NavigationBar bar, NavigationBarRegion region,
            TextureRegion icon, string tooltip, Action action, TooltipAnchor tooltipAnchor,
            List<Drawable>? layoutItems = null)
        {
            var button = bar.AddRoundedButton(region, new NavigationBarButtonOptions
            {
                IconRegion = icon,
                IconSize = new Vector2(Config.Button.IconSize, Config.Button.IconSize),
                Width = Config.Button.Size,
                Height = Config.Button.Size,
                CornerRadius = Config.Button.CornerRadius,
                BackgroundColor = SkinV2Color.Parse(Config.Button.BackgroundColor),
                ForegroundColor = SkinV2Color.Parse(Config.Button.ForegroundColor),
                ClickAction = NavigationClick(action)
            });

            button.AddTooltip(new TooltipOptions(tooltip)
            {
                Anchor = tooltipAnchor,
                MaximumWidth = 240
            });

            NavigationButtons.Add(button);
            layoutItems?.Add(button);
            return button;
        }

        private void AddApplicationLogo(List<Drawable> layoutItems)
        {
            ApplicationLogoUsesBundledAsset = string.IsNullOrWhiteSpace(Config.Logo.Image);
            if (ApplicationLogoUsesBundledAsset)
            {
                var accentColor = SkinV2Color.Parse(BrandConfig.AccentColor);
                ApplicationLogo = accentColor == SkinV2Color.Parse(SkinV2BrandConfig.DefaultAccentColor)
                    ? new Sprite
                    {
                        Image = LoadBundledLogoTexture(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-colored.png")
                    }
                    : new TintableLogo(
                        LoadBundledLogoTexture(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo.png"),
                        LoadBundledLogoTexture(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-tail.png"),
                        Color.Lerp(Color.White, accentColor, 0.5f),
                        LoadBundledLogoTexture(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-accent.png"),
                        accentColor);
            }
            else
            {
                var fallback = TextureManager.Load(
                    "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-colored.png");
                var texture = Skin.LoadTexture(Config.Logo.Image, fallback);
                ApplicationLogo = texture == fallback
                    ? new Sprite
                    {
                        Image = LoadBundledLogoTexture(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-colored.png")
                    }
                    : new Sprite { Image = texture };
            }

            var aspectRatio = (float) ApplicationLogo.ImageWidth / ApplicationLogo.ImageHeight;
            var width = Config.Logo.Height * aspectRatio;
            ApplicationLogo.Size = new ScalableVector2(width, Config.Logo.Height);
            ApplicationLogo.Alignment = Alignment.MidLeft;

            ApplicationLogoSlot = new Container
            {
                Size = new ScalableVector2(width, Config.Logo.Height)
            };
            ApplicationLogo.Parent = ApplicationLogoSlot;

            TopBar.Add(NavigationBarRegion.Left, ApplicationLogoSlot);
            layoutItems.Add(ApplicationLogoSlot);
        }

        private Texture2D LoadBundledLogoTexture(string resource)
        {
            if (BundledLogoTextures.TryGetValue(resource, out var texture) && !texture.IsDisposed)
                return texture;

            texture = TextureRegionResizer.Create(TextureManager.Load(resource),
                BundledLogoSourceRectangle, BundledLogoTextureWidth, BundledLogoTextureHeight);
            BundledLogoTextures[resource] = texture;
            return texture;
        }

        private void AnimateApplicationLogoEntrance()
        {
            if (ApplicationLogo == null)
                return;

            ApplicationLogo.ClearAnimations();
            ApplicationLogo.X = -Config.EdgePadding - ApplicationLogo.Width;
            ApplicationLogo.MoveToX(0, Easing.OutCubic, LogoEnterAnimationDuration);
        }

        private void BeginApplicationLogoExit()
        {
            DestroyOutgoingApplicationLogo();

            if (ApplicationLogoSlot == null || ApplicationLogo == null)
                return;

            TopBar.Remove(ApplicationLogoSlot, destroy: false);
            TopLayoutButtons.Remove(ApplicationLogoSlot);

            ApplicationLogo.ClearAnimations();
            ApplicationLogo.MoveToX(-Config.EdgePadding - ApplicationLogo.Width, Easing.InCubic,
                LogoExitAnimationDuration);

            OutgoingApplicationLogoSlot = ApplicationLogoSlot;
            OutgoingApplicationLogoTimeRemaining = LogoExitAnimationDuration;
            ApplicationLogoSlot = null!;
            ApplicationLogo = null!;
            ApplicationLogoUsesBundledAsset = false;
        }

        private void AttachOutgoingApplicationLogo()
        {
            if (OutgoingApplicationLogoSlot != null)
                OutgoingApplicationLogoSlot.Parent = TopBar;
        }

        private void UpdateOutgoingApplicationLogo(GameTime gameTime)
        {
            if (OutgoingApplicationLogoSlot == null)
                return;

            OutgoingApplicationLogoTimeRemaining -= gameTime.ElapsedGameTime.TotalMilliseconds;
            if (OutgoingApplicationLogoTimeRemaining <= 0)
                DestroyOutgoingApplicationLogo();
        }

        private void DestroyOutgoingApplicationLogo()
        {
            if (OutgoingApplicationLogoSlot != null && !OutgoingApplicationLogoSlot.IsDisposed)
                OutgoingApplicationLogoSlot.Destroy();

            OutgoingApplicationLogoSlot = null!;
            OutgoingApplicationLogoTimeRemaining = 0;
        }

        private void AnimateNavigationButtonsEntrance(IEnumerable<RoundedButton> buttons, int delay)
        {
            foreach (var button in buttons)
            {
                button.ClearAnimations();
                button.Alpha = 0;
                button.Visible = false;
                button.IsInteractionEnabled = false;
                DelayedButtonReveals.Add(new DelayedButtonReveal
                {
                    Button = button,
                    TimeRemaining = delay
                });
            }
        }

        private void UpdateDelayedButtonReveals(GameTime gameTime)
        {
            for (var i = DelayedButtonReveals.Count - 1; i >= 0; i--)
            {
                var delayed = DelayedButtonReveals[i];
                if (delayed.Button.IsDisposed)
                {
                    DelayedButtonReveals.RemoveAt(i);
                    continue;
                }

                delayed.TimeRemaining -= gameTime.ElapsedGameTime.TotalMilliseconds;
                if (delayed.TimeRemaining > 0)
                    continue;

                if (!delayed.RevealStarted)
                {
                    delayed.Button.Visible = true;
                    delayed.Button.Alpha = 0;
                    delayed.Button.FadeTo(1, Easing.OutCubic, ButtonEnterAnimationDuration);
                    delayed.RevealStarted = true;
                    delayed.TimeRemaining = ButtonEnterAnimationDuration;
                    continue;
                }

                delayed.Button.IsInteractionEnabled = true;
                DelayedButtonReveals.RemoveAt(i);
            }
        }

        private RoundedButton AddApplicationButton(GlobalIcon icon, string localizationKey, Action action,
            bool active, List<Drawable> layoutItems, bool attachTooltip = true)
        {
            var label = LocalizationManager.Get(localizationKey);
            var button = TopBar.AddRoundedButton(NavigationBarRegion.Left,
                new NavigationBarButtonOptions
                {
                    IconRegion = GlobalIcons.Get(icon),
                    IconSize = new Vector2(Config.Button.IconSize, Config.Button.IconSize),
                    Text = label,
                    Font = FontManager.GetWobbleFont(Fonts.InterBold),
                    FontSize = SkinV2FontSizesConfig.TextBase,
                    Width = Config.Button.Size,
                    Height = Config.Button.Size,
                    AutoSizePadding = new Vector2(Config.EdgePadding, 0),
                    CornerRadius = Config.Button.CornerRadius,
                    BackgroundColor = SkinV2Color.Parse(Config.Button.BackgroundColor),
                    ForegroundColor = SkinV2Color.Parse(Config.Button.ForegroundColor),
                    CollapsibleLabel = true,
                    ExpandLabelOnHover = false,
                    AlwaysShowLabel = active,
                    ExpandedLabelRightPadding = Config.Button.ExpandedLabelRightPadding,
                    ClickAction = NavigationClick(action)
                });

            if (attachTooltip && !active)
                AttachApplicationButtonTooltip(button, label);

            NavigationButtons.Add(button);
            layoutItems.Add(button);
            return button;
        }

        private static IDisposable AttachApplicationButtonTooltip(RoundedButton button, string tooltip) =>
            button.AddTooltip(new TooltipOptions(tooltip)
            {
                Anchor = TooltipAnchor.BottomCenter,
                MaximumWidth = 240
            });

        private static void SetApplicationButtonActive(ApplicationButtonEntry entry, bool active)
        {
            entry.Button.AlwaysShowLabel = active;

            if (active)
            {
                entry.TooltipRegistration?.Dispose();
                entry.TooltipRegistration = null;
            }
            else if (entry.TooltipRegistration == null)
            {
                entry.TooltipRegistration = AttachApplicationButtonTooltip(entry.Button, entry.Tooltip);
            }
        }

        private RoundedButton AddBuiltInApplicationButton(ScreenNavigationLayout layout, GlobalIcon icon, string localizationKey, Action action, QuaverScreenType buttonScreen, QuaverScreenType activeScreen)
        {
            var active = IsApplicationButtonActive(buttonScreen, activeScreen);
            if (!ApplicationButtons.TryGetValue(localizationKey, out var entry))
            {
                var button = AddApplicationButton(icon, localizationKey, action, active, TopLayoutButtons, attachTooltip: false);
                entry = new ApplicationButtonEntry(buttonScreen, button, LocalizationManager.Get(localizationKey));
                SetApplicationButtonActive(entry, active);
                ApplicationButtons.Add(localizationKey, entry);
                return button;
            }

            SetApplicationButtonActive(entry, active);
            layout.Add(entry.Button, NavigationBarRegion.Left);
            NavigationButtons.Add(entry.Button);
            return entry.Button;
        }

        private static bool IsApplicationButtonActive(QuaverScreenType buttonScreen, QuaverScreenType activeScreen) =>
            buttonScreen != QuaverScreenType.None && 
            buttonScreen == (activeScreen == QuaverScreenType.Lobby ? QuaverScreenType.Multiplayer : activeScreen);

        private void AddSharedRightControls()
        {
            TopBar.Add(NavigationBarRegion.Right, HeaderControls);
            TopBar.Add(NavigationBarRegion.Right, DonateButton);
            TopBar.Add(NavigationBarRegion.Right, HubButton);
        }

        private static EventHandler NavigationClick(Action action) => (sender, args) =>
        {
            if (!SkinEditorController.PreviewActive)
                action();
        };

        private void OnProfileClicked(object? sender, EventArgs args)
        {
            if (SkinEditorController.PreviewActive)
                return;

            if (!OnlineManager.Connected || OnlineManager.Self?.OnlineUser == null)
            {
                ToggleAccountDropdown();
                return;
            }

            AccountDropdownOpen = false;
            if (GameBase.Game is QuaverGame game)
                game.CurrentScreen?.ActiveLoggedInUserDropdown?.Close();

            ProfileViewerDialog.Show(OnlineManager.Self, ProfileButton.ScreenRectangle);
        }

        private void ToggleAccountDropdown()
        {
            if (GameBase.Game is not QuaverGame game || game.CurrentScreen == null)
                return;

            AccountDropdownOpen = !AccountDropdownOpen;
            if (!AccountDropdownOpen)
            {
                game.CurrentScreen.ActiveLoggedInUserDropdown?.Close();
                return;
            }

            if (game.CurrentScreen.ActiveLoggedInUserDropdown == null)
            {
                game.CurrentScreen.ActivateLoggedInUserDropdown(
                    new LoggedInUserDropdown(closed: () => AccountDropdownOpen = false),
                    new ScalableVector2(
                        ProfileButton.AbsolutePosition.X + ProfileButton.AbsoluteSize.X - LoggedInUserDropdown.ContainerSize.X.Value,
                        ProfileButton.AbsolutePosition.Y + ProfileButton.AbsoluteSize.Y + Config.Profile.DropdownGap));
                return;
            }

            game.CurrentScreen.ActiveLoggedInUserDropdown.Open();
        }

        private void ClearTopLayout()
        {
            TopBar.Clear(destroy: false);
            DelayedButtonReveals.RemoveAll(reveal => TopLayoutButtons.Contains(reveal.Button));

            foreach (var button in TopLayoutButtons)
            {
                NavigationButtons.Remove(button);
                if (button is RoundedButton rounded && ApplicationButtons.Values.Any(entry => entry.Button == rounded))
                {
                    rounded.ClearAnimations();
                    rounded.Alpha = 1;
                    rounded.Visible = true;
                    rounded.IsInteractionEnabled = true;
                    rounded.Parent = InactiveControls;
                }
                else
                    button.Destroy();
            }

            TopLayoutButtons.Clear();
            ApplicationLogo = null!;
            ApplicationLogoSlot = null!;
            ApplicationLogoUsesBundledAsset = false;
        }

        private void ClearFooter()
        {
            SelectionBackAction = null!;
            SelectionEditAction = null!;
            SelectionPlayAction = null!;
            SelectionCreatePlaylistAction = null!;
            SelectionViewMapAction = null!;
            LobbyBackAction = null!;
            LobbyQuickMatchAction = null!;
            LobbyCreateGameAction = null!;
            DownloadBackAction = null!;
            MusicPlayer?.ResetInteractionState();
            MusicPlayer?.SetExpanded(false);
            MusicPlayer?.SetSelectionMode(false);
            MusicPlayer?.SetSelectionActions(null!, null!);
            MusicPlayer?.ClearExternalPlayback();
            foreach (var button in FooterButtons)
            {
                NavigationButtons.Remove(button);
                BottomBar.Remove(button);
                if (button == MusicPlayerHost || CachedFooters.Values.Any(items => items.Any(entry => entry.Item == button)))
                    button.Parent = InactiveControls;
                else
                    button.Destroy();
            }

            FooterButtons.Clear();
            BottomBar.Clear(destroy: true);
        }

        private void AddDefaultFooterButtons(ScreenNavigationLayout layout)
        {
            layout.AddIconButton(NavigationBarRegion.Left, GlobalIcons.Get(GlobalIcon.Website), LocalizationManager.Get("Screen_Main_Menu_Website"),
                () => BrowserHelper.OpenURL("https://quavergame.com"));
            layout.AddIconButton(NavigationBarRegion.Left, GlobalIcons.Get(GlobalIcon.Discord), LocalizationManager.Get("Screen_Main_Menu_Discord"),
                () => BrowserHelper.OpenURL("https://discord.gg/quaver", true));
            layout.AddIconButton(NavigationBarRegion.Left, GlobalIcons.Get(GlobalIcon.GitHub), LocalizationManager.Get("Screen_Main_Menu_GitHub"),
                () => BrowserHelper.OpenURL("https://github.com/Quaver"));

            layout.AddIconButton(NavigationBarRegion.Right, GlobalIcons.Get(GlobalIcon.Options), LocalizationManager.Get("Screen_Main_Options"),
                () => DialogManager.Show(new OptionsV2Dialog()));
            layout.AddIconButton(NavigationBarRegion.Right, GlobalIcons.Get(GlobalIcon.Quit), LocalizationManager.Get("Screen_Main_QuitGame"),
                () => DialogManager.Show(new QuitDialog()));
        }

        private void AddMusicPlayer(ScreenNavigationLayout layout, bool expanded, bool selection, FooterLayout footerLayout)
        {
            if (MusicPlayerHost == null)
            {
                var initialWidth = GetMusicPlayerLayout(selection, footerLayout).Width;
                MusicPlayerHost = new Container
                {
                    Size = new ScalableVector2(initialWidth, Config.Button.Size)
                };
                MusicPlayer = new FooterMusicPlayer(Skin, MusicPlayerConfig, MusicPlayback, expanded, ShowMusicQueue, ShowVolume)
                {
                    Parent = MusicPlayerHost,
                    Alignment = Alignment.BotLeft
                };
            }
            MusicPlayer.SetExpanded(expanded);
            MusicPlayer.SetSelectionMode(selection);
            var (width, showStats) = GetMusicPlayerLayout(selection, footerLayout);
            MusicPlayer.SetSelectionStatsAvailable(showStats);
            MusicPlayer.ApplyWidth(width);
            MusicPlayerHost.Width = width + (showStats ? GetSelectionStatsWidth(selection) : 0);
            layout.Add(MusicPlayerHost, NavigationBarRegion.Center);
            if (footerLayout != FooterLayout.Download)
                MusicPlayback.EnsureDefaultTrack();
        }

        private float GetSelectionStatsWidth(bool selection) => selection
            ? FooterMusicPlayer.GetSelectionStatsReservedWidth(MusicPlayerConfig)
            : 0;

        private float GetFooterSideReservedWidth(FooterLayout? footerLayout, NavigationBarRegion region)
        {
            if (!footerLayout.HasValue || !CachedFooters.TryGetValue(footerLayout.Value, out var items))
                return Config.EdgePadding + (Config.Button.Size + Config.ItemSpacing) * 3;

            var count = 0;
            var totalWidth = 0f;
            foreach (var entry in items)
            {
                if (entry.Region != region)
                    continue;

                totalWidth += entry.Item.Width;
                count++;
            }

            if (count == 0)
                return Config.EdgePadding;

            return Config.EdgePadding + totalWidth + Config.ItemSpacing * count;
        }

        private (float Width, bool ShowSelectionStats) GetMusicPlayerLayout(bool selection, FooterLayout? footerLayout)
        {
            const float responsiveMinimumWidth = 220f;
            const float statsMinimumPlayerWidth = 260f;

            var leftReserved = GetFooterSideReservedWidth(footerLayout, NavigationBarRegion.Left);
            var rightReserved = GetFooterSideReservedWidth(footerLayout, NavigationBarRegion.Right);
            var reservedSideWidth = Math.Max(leftReserved, rightReserved);
            var availableWidth = Math.Max(0, WindowManager.Width - reservedSideWidth * 2);
            var preferredWidth = MusicPlayerConfig.BannerWidth + MusicPlayerConfig.Padding * 2;
            var statsWidth = GetSelectionStatsWidth(selection);

            var showStats = selection && statsWidth > 0 && availableWidth - statsWidth >= statsMinimumPlayerWidth;
            var maxPlayerWidth = showStats ? availableWidth - statsWidth : availableWidth;
            var minPlayerWidth = Math.Min(MusicPlayerConfig.MinimumWidth, Math.Max(responsiveMinimumWidth, maxPlayerWidth));
            var width = Math.Min(preferredWidth, Math.Max(minPlayerWidth, maxPlayerWidth));

            return (width, showStats);
        }

        private void EnsureOnlineHubSubscription()
        {
            var onlineHub = (GameBase.Game as QuaverGame)?.OnlineHub;
            if (ReferenceEquals(SubscribedOnlineHub, onlineHub))
                return;

            if (SubscribedOnlineHub != null)
                SubscribedOnlineHub.UnreadStateChanged -= OnHubUnreadStateChanged;

            SubscribedOnlineHub = onlineHub!;
            if (SubscribedOnlineHub != null)
                SubscribedOnlineHub.UnreadStateChanged += OnHubUnreadStateChanged;

            UpdateHubIcon();
        }

        private void OnHubUnreadStateChanged(object? sender, EventArgs args) => UpdateHubIcon();

        private void UpdateHubIcon()
        {
            var icon = SubscribedOnlineHub?.HasUnreadSections == true ? HubListIcon : HubMenuIcon;
            var current = HubButton.Icon.Region;
            if (!current.HasValue || !ReferenceEquals(current.Value.Texture, icon.Texture) ||
                current.Value.SourceRectangle != icon.SourceRectangle)
                HubButton.Icon.Region = icon;
        }

        private void ResizeToWindow()
        {
            if (Math.Abs(Width - WindowManager.Width) > 0.001f ||
                Math.Abs(Height - WindowManager.Height) > 0.001f)
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);

            if (Math.Abs(TopBar.Width - WindowManager.Width) > 0.001f)
            {
                TopBar.Width = WindowManager.Width;
                BottomBar.Width = WindowManager.Width;
            }

            if (HasMusicPlayer)
            {
                var selection = CurrentFooterLayout is FooterLayout.Selection or FooterLayout.SelectionPlaylist;
                var (width, showStats) = GetMusicPlayerLayout(selection, CurrentFooterLayout);
                MusicPlayer.SetSelectionStatsAvailable(showStats);
                MusicPlayerHost.Width = width + (showStats ? GetSelectionStatsWidth(selection) : 0);
                MusicPlayer.ApplyWidth(width);
            }
        }

        private void ResetTransientState()
        {
            AccountDropdownOpen = false;
        }

        private static void NavigateHome()
        {
            if (IsSkinEditorOpen())
                return;

            if (GameBase.Game is QuaverGame game &&
                game.CurrentScreen?.Type != QuaverScreenType.Menu)
                game.CurrentScreen?.Exit(() => QuaverScreenFactory.CreateMainMenu());
        }

        private static void NavigateSinglePlayer()
        {
            if (IsSkinEditorOpen())
                return;

            if (GameBase.Game is QuaverGame game &&
                game.CurrentScreen?.Type != QuaverScreenType.Select)
                game.CurrentScreen?.Exit(() => QuaverScreenFactory.CreateSelection());
        }

        private static void NavigateMultiplayer()
        {
            if (IsSkinEditorOpen())
                return;

            if (!(GameBase.Game is QuaverGame game) ||
                game.CurrentScreen?.Type == QuaverScreenType.Lobby ||
                game.CurrentScreen?.Type == QuaverScreenType.Multiplayer)
                return;

            if (!OnlineManager.Connected)
            {
                NotificationManager.Show(NotificationLevel.Error,
                    LocalizationManager.Get("Screen_Main_MultiplayerLoginRequired"));
                return;
            }

            if (MapManager.Mapsets.Count == 0)
            {
                if (OnlineManager.Status.Value == ConnectionStatus.Connected)
                {
                    game.CurrentScreen?.Exit(() => QuaverScreenFactory.CreateDownloading());
                    return;
                }

                NotificationManager.Show(NotificationLevel.Error,
                    LocalizationManager.Get("Screen_Main_NoMapsLoaded"));
                return;
            }

            game.CurrentScreen?.Exit(() => QuaverScreenFactory.CreateMultiplayerLobby());
        }

        private static void NavigateDownload()
        {
            if (IsSkinEditorOpen())
                return;

            if (!(GameBase.Game is QuaverGame game) ||
                game.CurrentScreen?.Type == QuaverScreenType.Download)
                return;

            var previousScreen = game.CurrentScreen?.Type ?? QuaverScreenType.Menu;
            game.CurrentScreen?.Exit(() => QuaverScreenFactory.CreateDownloading(previousScreen));
        }

        private static bool IsSkinEditorOpen() =>
            GameBase.Game is QuaverGame game && game.CurrentScreen is SkinV2Screen screen && screen.HasOpenSkinEditor;

        private static void ToggleChat()
        {
            if (!(GameBase.Game is QuaverGame game))
                return;
            
            if(!ConfigManager.UseNewScreens.Value)
            {
                if (game.OnlineChat == null)
                    return;

                if (game.OnlineChat.IsOpen)
                    game.OnlineChat.Close();
                else
                    game.OnlineChat.Open();
            } 
            else
            {
                var chatDialog = DialogManager.Dialogs.OfType<ChatV2Dialog>().LastOrDefault();
                if(chatDialog == null)
                {
                    DialogManager.Show(new ChatV2Dialog());
                }
                else
                {
                    chatDialog.Close();
                }
            }
        }

        public static void SetHubOverlayState(bool opened, FlexContainer controlsHost = null!)
        {
            if (!ScreenManager.TryGetElement<ScreenNavigation>(ElementKey, out var navigation))
                return;

            navigation.ApplyHubOverlayState(opened, controlsHost);
        }

        private void ApplyHubOverlayState(bool opened, FlexContainer controlsHost)
        {
            if (opened)
            {
                if (controlsHost == null)
                    throw new ArgumentNullException(nameof(controlsHost));

                controlsHost.Position = new ScalableVector2(0, Config.EdgePadding);
                controlsHost.Size = new ScalableVector2(WindowManager.Width - Config.EdgePadding, Config.Button.Size);
                controlsHost.Direction = FlexDirection.Row;
                controlsHost.JustifyContent = FlexJustifyContent.FlexEnd;
                controlsHost.AlignItems = FlexAlignItems.Center;
                controlsHost.ColumnGap = Config.ItemSpacing;

                TopBar.Remove(HeaderControls, false);
                TopBar.Remove(DonateButton, false);
                TopBar.Remove(HubButton, false);

                AddHubControl(controlsHost, HeaderControls);
                AddHubControl(controlsHost, DonateButton);
                AddHubControl(controlsHost, HubButton);
                controlsHost.RefreshLayout();
                HeaderControls.RefreshLayout();
                return;
            }

            TopBar.Add(NavigationBarRegion.Right, HeaderControls);
            TopBar.Add(NavigationBarRegion.Right, DonateButton);
            TopBar.Add(NavigationBarRegion.Right, HubButton);
        }

        private static void AddHubControl(FlexContainer controlsHost, Drawable control)
        {
            control.Parent = controlsHost;
            controlsHost.SetItemOptions(control, new FlexItemOptions { Basis = control.Width, Shrink = 0 });
        }

        private static void ShowDonateMessage() => NotificationManager.Show(NotificationLevel.Info,
            "Donating is currently unavailable from in-game and can only be done on the website.\n\n" +
            "We are working on adding this back soon.");

        private void ShowMusicQueue(Drawable anchor)
        {
            if (anchor == null || anchor.IsDisposed ||
                MusicQueueDialog != null && !MusicQueueDialog.IsDisposed && !MusicQueueDialog.IsClosing)
                return;

            MusicQueueDialog = new MusicQueueDialog(anchor, MusicPlayerConfig, MusicPlayback);
            DialogManager.Show(MusicQueueDialog);
        }

        private void ShowVolume(Drawable anchor)
        {
            if (VolumeDialog != null && !VolumeDialog.IsDisposed && !VolumeDialog.IsClosing)
                return;

            VolumeDialog = new VolumeDialog(anchor, MusicPlayerConfig);
            DialogManager.Show(VolumeDialog);
        }

        private void HandleVolumeShortcut()
        {
            if (!KeyboardManager.IsAltDown())
                return;

            var increase = KeyboardManager.IsUniqueKeyPress(Keys.Up);
            var decrease = KeyboardManager.IsUniqueKeyPress(Keys.Down);
            var selectPrevious = KeyboardManager.IsUniqueKeyPress(Keys.Left);
            var selectNext = KeyboardManager.IsUniqueKeyPress(Keys.Right);
            var scrollUp = MouseManager.IsScrollingUp(ConfigManager.InvertScrolling.Value);
            var scrollDown = MouseManager.IsScrollingDown(ConfigManager.InvertScrolling.Value);
            if (!increase && !decrease && !selectPrevious && !selectNext && !scrollUp && !scrollDown)
                return;

            if (VolumeDialog != null && !VolumeDialog.IsDisposed && !VolumeDialog.IsClosing)
            {
                VolumeDialog.EnableKeyboardControl();
                if (scrollUp || scrollDown)
                    VolumeDialog.AdjustFocusedSlider(scrollUp ? 5 : -5);
                return;
            }

            VolumeDialog = new VolumeDialog(VolumeDialogAnchor, MusicPlayerConfig, true, Config);
            if (increase || decrease || scrollUp || scrollDown)
                VolumeDialog.AdjustFocusedSlider(increase || scrollUp ? 5 : -5);
            else
                VolumeDialog.SelectRelativeSlider(selectNext ? 1 : -1);
            DialogManager.Show(VolumeDialog);
        }

        private static void ToggleOnlineHub()
        {
            if (GameBase.Game is QuaverGame game)
                game.ToggleOnlineHub();
        }

        private static void ToggleSkinEditor()
        {
            if (GameBase.Game is QuaverGame { CurrentScreen: SkinV2Screen screen })
                screen.ToggleSkinEditor();
        }

        private enum FooterLayout
        {
            Main,
            Default,
            Selection,
            SelectionPlaylist,
            MultiplayerLobby,
            Download,
            Custom
        }

        private enum TopLayout
        {
            Main,
            Application,
            Custom
        }

        private sealed class ApplicationButtonEntry
        {
            public QuaverScreenType Screen { get; }

            public RoundedButton Button { get; }

            public string Tooltip { get; }

            public IDisposable? TooltipRegistration { get; set; }

            public ApplicationButtonEntry(QuaverScreenType screen, RoundedButton button, string tooltip)
            {
                Screen = screen;
                Button = button;
                Tooltip = tooltip;
            }
        }

        private sealed class DelayedButtonReveal
        {
            public RoundedButton Button { get; set; } = null!;

            public double TimeRemaining { get; set; }

            public bool RevealStarted { get; set; }
        }

        public sealed class ScreenNavigationLayout
        {
            private ScreenNavigation Navigation { get; }

            private NavigationBar Bar { get; }

            private List<Drawable> Items { get; }

            private TooltipAnchor TooltipAnchor { get; }

            private List<(Drawable Item, NavigationBarRegion Region)> CachedItems { get; }

            public ScreenNavigationLayout(ScreenNavigation navigation, NavigationBar bar,
                List<Drawable> items, TooltipAnchor tooltipAnchor, List<(Drawable Item, NavigationBarRegion Region)> cachedItems = null!)
            {
                Navigation = navigation;
                Bar = bar;
                Items = items;
                TooltipAnchor = tooltipAnchor;
                CachedItems = cachedItems;
            }

            public void Add(Drawable drawable, NavigationBarRegion region)
            {
                Bar.Add(region, drawable);
                Items.Add(drawable);
                CachedItems?.Add((drawable, region));
            }

            public RoundedButton AddRoundedButton(NavigationBarRegion region,
                NavigationBarButtonOptions options)
            {
                var button = Bar.AddRoundedButton(region, options);
                Navigation.NavigationButtons.Add(button);
                Items.Add(button);
                CachedItems?.Add((button, region));
                return button;
            }

            public RoundedButton AddIconButton(NavigationBarRegion region, TextureRegion icon,
                string tooltip, Action action)
            {
                var button = Navigation.AddIconButton(Bar, region, icon, tooltip, action, TooltipAnchor, Items);
                CachedItems?.Add((button, region));
                return button;
            }

            public void AddApplicationLogo()
            {
                if (Bar != Navigation.TopBar)
                    throw new InvalidOperationException("The application logo can only be added to the top bar.");

                Navigation.AddApplicationLogo(Items);
            }

            public RoundedButton AddApplicationButton(GlobalIcon icon, string localizationKey, Action action,
                bool active)
            {
                if (Bar != Navigation.TopBar)
                    throw new InvalidOperationException("Application buttons can only be added to the top bar.");

                return Navigation.AddApplicationButton(icon, localizationKey, action, active, Items);
            }

            public void AddSharedRightControls()
            {
                if (Bar != Navigation.TopBar)
                    throw new InvalidOperationException("Shared controls can only be added to the top bar.");

                Navigation.AddSharedRightControls();
            }
        }
    }
}
