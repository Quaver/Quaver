using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Overlays.V2Chatting;
using Quaver.Shared.Graphics.Overlays.V2Hub;
using Quaver.Shared.Screens.V2.Main.UI;
using Quaver.Shared.Screens.V2.Options;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI.Buttons;
using Wobble.Graphics.UI.Navigation;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Main
{
    /// <summary>
    ///     View for the rewritten main menu.
    /// </summary>
    internal sealed class MainMenuScreenView : ScreenView, ISkinV2MultiSurfaceEditorHost,
        ISkinV2EditorTargetSelectionHost, ISkinV2CustomElementsHost
    {
        private const string MainEditorSurfaceId = "main";
        private const string HubEditorSurfaceId = "hub";
        private const string ChatEditorSurfaceId = "chat";
        private const string OptionsEditorSurfaceId = "options";
        private SkinStoreV2Lease Skin { get; }

        private SkinV2Config RootConfig { get; set; }

        private SkinV2MainConfig Config => RootConfig.Screens.Main;

        private SkinV2NavigationConfig NavigationConfig => RootConfig.Shared.Navigation;

        private Color BackgroundClearColor { get; set; }

        private NavigationBar Background { get; set; } = null!;

        private Sprite BackgroundEffect { get; set; } = null!;

        private Container SafeArea { get; set; } = null!;

        private Sprite Logo { get; set; } = null!;

        private bool UsesBundledLogo { get; set; }

        private FlexContainer ActionRow { get; set; } = null!;

        private List<FlexItemOptions> ActionOptions { get; } = new List<FlexItemOptions>();

        private List<MainActionButton> ActionButtons { get; } = new List<MainActionButton>();

        private int SelectedActionIndex { get; set; }

        private int ActionColumns { get; set; } = 4;

        private MainMenuNewsCard News { get; set; } = null!;

        private List<(SkinV2CustomImageConfig Config, Sprite Sprite)> CustomElements { get; set; } = new();

        private Dictionary<Sprite, (string AnchorId, RectangleF TargetRect, RectangleF SafeRect, Vector2 SpriteSize)> CustomPlacementState { get; } = new();

        private ScreenNavigation Navigation { get; set; } = null!;

        public Container CustomElementsContainer => ActiveEditorSurfaceId == MainEditorSurfaceId ? SafeArea : null!;

        public IList<SkinV2CustomImageConfig> GetCustomElements(SkinV2Config config) => config.Screens.Main.CustomElements;

        public IReadOnlyList<(string Id, string Label, Drawable Drawable)> GetCustomAnchorTargets()
        {
            var targets = new List<(string, string, Drawable)>();
            if (Logo != null)
                targets.Add(("main-logo", LocalizationManager.Get("SkinEditor_Component_Logo"), Logo));
            if (ActionRow != null)
                targets.Add(("main-actions", LocalizationManager.Get("SkinEditor_Component_Actions"), ActionRow));
            if (News != null)
                targets.Add(("main-news", LocalizationManager.Get("SkinEditor_Component_News"), News));
            if (Navigation?.TopBarAnchor != null)
                targets.Add(("nav-top-bar", "Top Bar", Navigation.TopBarAnchor));
            if (Navigation?.BottomBarAnchor != null)
                targets.Add(("nav-bottom-bar", "Bottom Bar", Navigation.BottomBarAnchor));
            if (Navigation?.MusicPlayerAnchor != null)
                targets.Add(("nav-jukebox", "Jukebox", Navigation.MusicPlayerAnchor));
            return targets;
        }

        private Dictionary<string, Drawable> GetCustomAnchorTargetMap() =>
            GetCustomAnchorTargets().ToDictionary(item => item.Id, item => item.Drawable, StringComparer.Ordinal);

        public void RefreshCustomElementPlacements()
        {
            var anchorTargets = GetCustomAnchorTargetMap();
            SkinV2CustomElements.ApplyPlacements(SafeArea, CustomElements, anchorTargets);
            SkinV2CustomElements.RecordPlacementState(SafeArea, CustomElements, anchorTargets, CustomPlacementState);
        }

        private void RefreshCustomElementPlacementsIfNeeded()
        {
            if (CustomElements.Count == 0)
                return;

            var anchorTargets = GetCustomAnchorTargetMap();
            if (!SkinV2CustomElements.ShouldRefreshPlacements(SafeArea, CustomElements, anchorTargets, CustomPlacementState))
                return;

            SkinV2CustomElements.ApplyPlacements(SafeArea, CustomElements, anchorTargets);
            SkinV2CustomElements.RecordPlacementState(SafeArea, CustomElements, anchorTargets, CustomPlacementState);
        }

        private Container ContentRoot { get; set; } = null!;

        private HubPanel HubPreview { get; set; } = null!;

        private FlexContainer HubNavigationHeaderLayout { get; set; } = null!;

        private ChatV2Dialog ChatPreview { get; set; } = null!;

        private OptionsV2Dialog OptionsPreview { get; set; } = null!;

        private VolumeDialog VolumePreview { get; set; } = null!;

        private MusicQueueDialog MusicQueuePreview { get; set; } = null!;

        public Container PreviewRoot { get; }

        public Container EditorRoot { get; }

        public string EditorGroupLabel => ActiveEditorSurfaceId switch
        {
            HubEditorSurfaceId => LocalizationManager.Get("SkinEditor_Group_Hub"),
            ChatEditorSurfaceId => LocalizationManager.Get("SkinEditor_Group_Chat"),
            OptionsEditorSurfaceId => LocalizationManager.Get("SkinEditor_Group_Options"),
            _ => LocalizationManager.Get("SkinEditor_Group_MainMenu")
        };

        public IReadOnlyList<SkinEditorTarget> EditorTargets => editorTargets;

        private List<SkinEditorTarget> editorTargets = new List<SkinEditorTarget>();

        public IReadOnlyList<SkinEditorSurface> EditorSurfaces => editorSurfaces;

        public string ActiveEditorSurfaceId { get; private set; } = MainEditorSurfaceId;

        private IReadOnlyList<SkinEditorSurface> editorSurfaces;

        private bool EditorLayoutActive { get; set; }

        private float LastWindowWidth { get; set; } = -1;

        private float LastWindowHeight { get; set; } = -1;

        private float NavigationBarHeight => NavigationConfig.Button.Size + NavigationConfig.EdgePadding * 2;

        public MainMenuScreenView(MainMenuScreen screen) : base(screen)
        {
            Skin = SkinManager.AcquireV2();
            RootConfig = Skin.Config;

            Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            PreviewRoot = new SkinEditorPreviewRoot
            {
                Parent = Container,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Pivot = Vector2.Zero
            };
            EditorRoot = new Container
            {
                Parent = Container,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height),
                Visible = false
            };

            editorSurfaces = new[]
            {
                new SkinEditorSurface(MainEditorSurfaceId, LocalizationManager.Get("SkinEditor_Group_MainMenu")),
                new SkinEditorSurface(HubEditorSurfaceId, LocalizationManager.Get("SkinEditor_Group_Hub")),
                new SkinEditorSurface(ChatEditorSurfaceId, LocalizationManager.Get("SkinEditor_Group_Chat")),
                new SkinEditorSurface(OptionsEditorSurfaceId, LocalizationManager.Get("SkinEditor_Group_Options"))
            };

            BuildContent();
        }

        private void BuildContent()
        {
            ContentRoot?.Destroy();
            Skin.ClearGradients();
            ContentRoot = new Container
            {
                Parent = PreviewRoot,
                Size = new ScalableVector2(WindowManager.Width, WindowManager.Height)
            };

            ActionOptions.Clear();
            ActionButtons.Clear();
            BackgroundClearColor = SkinV2Color.Parse(Config.Background.SolidColor);

            Background = new NavigationBar(WindowManager.Width, WindowManager.Height)
            {
                Parent = ContentRoot
            };
            SkinV2Background.Apply(Background, Skin, Config.Background,
                TextureManager.Load("Quaver.Resources/Textures/UI/Screens/Main/background.jpg"));

            BackgroundEffect = CreateBackgroundEffect(Config.BackgroundEffects.Effect);
            if (BackgroundEffect != null)
                BackgroundEffect.Parent = ContentRoot;

            SafeArea = new Container
            {
                Parent = ContentRoot,
                Position = new ScalableVector2(0, NavigationBarHeight),
                Size = new ScalableVector2(WindowManager.Width,
                    Math.Max(1, WindowManager.Height - NavigationBarHeight * 2))
            };

            UsesBundledLogo = string.IsNullOrWhiteSpace(Config.Logo.Image);
            if (UsesBundledLogo)
            {
                var accentColor = SkinV2Color.Parse(RootConfig.Shared.Brand.AccentColor);
                Logo = accentColor == SkinV2Color.Parse(SkinV2BrandConfig.DefaultAccentColor)
                    ? new Sprite
                    {
                        Image = TextureManager.Load(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-colored.png")
                    }
                    : new TintableLogo(
                        TextureManager.Load("Quaver.Resources/Textures/UI/Screens/Main/Logos/logo.png"),
                        TextureManager.Load(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-tail.png"),
                        Color.Lerp(Color.White, accentColor, 0.5f),
                        TextureManager.Load(
                            "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-accent.png"),
                        accentColor);
                Logo.Size = new ScalableVector2(Logo.ImageWidth, Logo.ImageHeight);
            }
            else
            {
                var logoSequence = Skin.LoadAnimatedTexture(Config.Logo.Image,
                    TextureManager.Load(
                        "Quaver.Resources/Textures/UI/Screens/Main/Logos/logo-colored.png"));
                Logo = logoSequence!.IsAnimated
                    ? new SkinV2AnimatedSprite(logoSequence, new SkinV2AnimationConfig())
                    {
                        Size = new ScalableVector2(logoSequence.FrameWidth, logoSequence.FrameHeight)
                    }
                    : new Sprite
                    {
                        Image = logoSequence.FirstAtlas,
                        Size = new ScalableVector2(logoSequence.FrameWidth, logoSequence.FrameHeight)
                    };
            }

            Logo.Parent = SafeArea;

            var vertical = Config.Actions.Layout == SkinV2MainActionsLayout.Vertical;
            ActionRow = new FlexContainer
            {
                Parent = SafeArea,
                Size = new ScalableVector2(SafeArea.Width, Config.Actions.SingleRowHeight),
                Direction = vertical ? FlexDirection.Column : FlexDirection.Row,
                Wrap = vertical ? FlexWrap.NoWrap : FlexWrap.Wrap,
                JustifyContent = FlexJustifyContent.Center,
                AlignItems = FlexAlignItems.Center,
                RowGap = Config.Actions.RowGap,
                ColumnGap = Config.Actions.Gap,
                Rotation = MathHelper.ToRadians(Config.Actions.RotationDegrees)
            };

            var screen = (MainMenuScreen) Screen;
            CreateAction(GlobalIcons.Get(GlobalIcon.SinglePlayer), "Screen_Main_SinglePlayer",
                screen.ExitToSinglePlayer);
            CreateAction(GlobalIcons.Get(GlobalIcon.Multiplayer), "Screen_Main_Multiplayer",
                screen.ExitToMultiplayer);
            CreateAction(GlobalIcons.Get(GlobalIcon.Edit), "Screen_Main_Editor", screen.ExitToEditor);
            CreateAction(GlobalIcons.Get(GlobalIcon.Download), "Screen_Main_DownloadSongs",
                screen.ExitToDownload);
            SelectAction(SelectedActionIndex, false);

            if (Math.Abs(Config.News.BottomOffset - SkinV2MainNewsConfig.DefaultBottomOffset) > 0.001f)
            {
                if (Config.News.Placement.Anchor == Alignment.BotCenter &&
                    Config.News.Placement.OffsetX == 0 &&
                    Math.Abs(Config.News.Placement.OffsetY - SkinV2MainNewsConfig.DefaultOffsetY) < 0.001f)
                {
                    Config.News.Placement.OffsetY = Config.News.BottomOffset + NavigationBarHeight;
                }

                Config.News.BottomOffset = SkinV2MainNewsConfig.DefaultBottomOffset;
            }

            var newsWidth = MathHelper.Clamp(Config.News.MaximumWidth,
                SkinV2MainNewsConfig.MinMaximumWidth, SkinV2MainNewsConfig.MaxMaximumWidth);
            News = new MainMenuNewsCard(newsWidth, Skin, Config.News)
            {
                Parent = SafeArea
            };
            News.SizeChanged += (sender, args) =>
            {
                if (SafeArea != null && !SafeArea.IsDisposed && !News.IsDisposed)
                    Config.News.Placement.ApplyClamped(News, new Vector2(SafeArea.Width, SafeArea.Height));
            };
            Config.News.Placement.ApplyClamped(News, new Vector2(SafeArea.Width, SafeArea.Height));

            CustomElements = SkinV2CustomElements.Build(Skin, SafeArea, Config.CustomElements);

            editorTargets = new List<SkinEditorTarget>
            {
                new("main-background", LocalizationManager.Get("SkinEditor_Component_Background"), "Screens.Main.Background", Background),
                new ("main-effects", LocalizationManager.Get("SkinEditor_Component_BackgroundEffects"), "Screens.Main.BackgroundEffects", BackgroundEffect ?? Background) { ParentId = "main-background" },
                new ("main-logo", LocalizationManager.Get("SkinEditor_Component_Logo"), "Screens.Main.Logo", Logo)
                {
                    PlacementPath = "Screens.Main.Logo.Placement",
                    AnchorContainer = SafeArea,
                    LockLayerToFront = true,
                    KeepWithinAnchorContainer = true,
                    PlacementBaseOffset = anchor => anchor == Alignment.MidCenter
                        ? new Vector2(0, -(Config.Layout.RowGap + Logo.Height) / 2f)
                        : Vector2.Zero,
                    Resize = new SkinEditorResizeBinding
                    {
                        PropertyPath = "Screens.Main.Logo.Scale",
                        Axis = SkinEditorResizeAxis.Scale,
                        MinValue = SkinV2MainLogoConfig.MinScale,
                        MaxValue = SkinV2MainLogoConfig.MaxScale
                    }
                },
                new ("main-actions", LocalizationManager.Get("SkinEditor_Component_Actions"), "Screens.Main.Actions", ActionButtons.ToArray())
                {
                    PlacementPath = "Screens.Main.Actions.Placement",
                    AnchorContainer = SafeArea,
                    SelectedSurface = () => ActionRow,
                    PlacementBaseOffset = anchor => anchor == Alignment.MidCenter
                        ? new Vector2(0, (Config.Layout.RowGap + ActionRow.Height) / 2f)
                        : Vector2.Zero
                },
                new ("main-news", LocalizationManager.Get("SkinEditor_Component_News"), "Screens.Main.News", News)
                {
                    PlacementPath = "Screens.Main.News.Placement",
                    AnchorContainer = SafeArea,
                    KeepWithinAnchorContainer = true,
                    Resize = new SkinEditorResizeBinding
                    {
                        PropertyPath = "Screens.Main.News.MaximumWidth",
                        Axis = SkinEditorResizeAxis.Width,
                        MinValue = SkinV2MainNewsConfig.MinMaximumWidth,
                        MaxValue = SkinV2MainNewsConfig.MaxMaximumWidth,
                        ApplyLive = (drawable, width) =>
                        {
                            if (drawable is MainMenuNewsCard card)
                                card.ApplyWidth(width);
                            else
                                drawable.Width = width;
                        }
                    }
                }
            };
            if (UsesBundledLogo)
            {
                editorTargets.Insert(3, new SkinEditorTarget("brand-logo-accent", LocalizationManager.Get("SkinEditor_Component_LogoAccent"), "Shared.Brand", Logo) { ParentId = "main-logo" });
            }
            RebuildCustomEditorTargets();

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);
        }

        private void RebuildCustomEditorTargets()
        {
            editorTargets.RemoveAll(target =>
                target.Id == SkinV2CustomElements.GroupId ||
                !string.IsNullOrWhiteSpace(target.CustomElementId));
            editorTargets.AddRange(SkinV2CustomElements.CreateEditorTargets(CustomElements, SafeArea, GetCustomAnchorTargetMap()));
        }

        public override void Update(GameTime gameTime)
        {
            UpdateResponsiveLayout();
            Container.Update(gameTime);
            RefreshCustomElementPlacementsIfNeeded();
        }

        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(BackgroundClearColor);
            Container.Draw(gameTime);
        }

        public override void Destroy()
        {
            DestroySurfacePreviews();
            Container.Destroy();
            Skin.Dispose();
        }

        public void EnsureNavigation()
        {
            var navigation = ScreenNavigation.EnsureAttached(PreviewRoot);
            Navigation = navigation;
            navigation.ShowMainTopBar();
            navigation.ShowMainFooter();
            AddNavigationTargets(navigation);
            RefreshCustomElementPlacements();
        }

        public void NavigateActionSelection(int deltaX, int deltaY)
        {
            if (ActionButtons.Count == 0)
                return;

            var columns = Math.Max(1, ActionColumns);
            var targetIndex = SelectedActionIndex;

            if (deltaX != 0)
            {
                var column = SelectedActionIndex % columns;
                var nextColumn = column + deltaX;
                if (nextColumn < 0 || nextColumn >= columns)
                    return;

                targetIndex = SelectedActionIndex + deltaX;
            }
            else if (deltaY != 0)
            {
                targetIndex = SelectedActionIndex + deltaY * columns;
            }

            if (targetIndex < 0 || targetIndex >= ActionButtons.Count || targetIndex == SelectedActionIndex)
                return;

            SelectAction(targetIndex, true);
        }

        public void ActivateSelectedAction()
        {
            if (!Button.IsGloballyClickable || ActionButtons.Count == 0)
                return;

            var index = Math.Clamp(SelectedActionIndex, 0, ActionButtons.Count - 1);
            ActionButtons[index].FireButtonClickEvent();
        }

        private void SelectAction(int index, bool playSound)
        {
            if (ActionButtons.Count == 0)
                return;

            index = Math.Clamp(index, 0, ActionButtons.Count - 1);
            var changed = index != SelectedActionIndex;
            SelectedActionIndex = index;

            for (var i = 0; i < ActionButtons.Count; i++)
                ActionButtons[i].IsSelected = i == SelectedActionIndex;

            if (changed && playSound)
                SkinManager.Skin?.SoundHover?.CreateChannel()?.Play();
        }

        public void ApplySkinEditorPreview(SkinV2Config config)
        {
            RootConfig = config;

            switch (ActiveEditorSurfaceId)
            {
                case HubEditorSurfaceId:
                    BuildHubPreview();
                    break;
                case ChatEditorSurfaceId:
                    BuildChatPreview();
                    break;
                case OptionsEditorSurfaceId:
                    BuildOptionsPreview();
                    break;
                default:
                    Navigation = null!;
                    BuildContent();
                    var navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
                    Navigation = navigation;
                    navigation.ShowMainFooter();
                    AddNavigationTargets(navigation);
                    RefreshCustomElementPlacements();
                    break;
            }

            UpdateEditorLayout();
        }

        public void SelectEditorSurface(string surfaceId, SkinV2Config config)
        {
            if (surfaceId != MainEditorSurfaceId && surfaceId != HubEditorSurfaceId &&
                surfaceId != ChatEditorSurfaceId && surfaceId != OptionsEditorSurfaceId)
                throw new ArgumentOutOfRangeException(nameof(surfaceId), surfaceId,
                    "Unknown skin editor surface.");

            RootConfig = config;
            ActiveEditorSurfaceId = surfaceId;

            switch (surfaceId)
            {
                case HubEditorSurfaceId:
                    BuildHubPreview();
                    break;
                case ChatEditorSurfaceId:
                    BuildChatPreview();
                    break;
                case OptionsEditorSurfaceId:
                    BuildOptionsPreview();
                    break;
                default:
                    DestroySurfacePreviews();
                    Navigation = null!;
                    BuildContent();
                    var navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
                    Navigation = navigation;
                    AddNavigationTargets(navigation);
                    RefreshCustomElementPlacements();
                    break;
            }

            UpdateEditorLayout();
        }

        public void SetSkinEditorLayout(bool active)
        {
            if (!active && ActiveEditorSurfaceId != MainEditorSurfaceId)
                SelectEditorSurface(MainEditorSurfaceId, RootConfig);

            EditorLayoutActive = active;
            EditorRoot.Visible = active;

            if (!active)
                DestroyMusicDialogPreviews();

            UpdateEditorLayout();
        }

        private void AddNavigationTargets(ScreenNavigation navigation)
        {
            editorTargets.AddRange(navigation.GetSkinEditorTargets()
                .Where(target => editorTargets.All(existing => existing.Id != target.Id)));
            
            var volume = VolumeDialog.CreateSkinEditorTarget(navigation.VolumeDialogAnchor);
            volume.ParentId = "jukebox";
            editorTargets.Add(volume);
            
            var queue = MusicQueueDialog.CreateSkinEditorTarget(navigation.QueueDialogAnchor);
            queue.ParentId = "jukebox";
            editorTargets.Add(queue);
            RebuildCustomEditorTargets();
        }

        public void OnSkinEditorTargetSelected(string? targetId)
        {
            if (!EditorLayoutActive || ActiveEditorSurfaceId != MainEditorSurfaceId ||
                !ScreenManager.TryGetElement<ScreenNavigation>(ScreenNavigation.ElementKey,
                    out var navigation))
            {
                DestroyMusicDialogPreviews();
                return;
            }

            switch (targetId)
            {
                case "volume-dialog":
                    DestroyMusicQueuePreview();
                    BuildVolumePreview(navigation);
                    break;
                case "music-queue-dialog":
                    DestroyVolumePreview();
                    BuildMusicQueuePreview(navigation);
                    break;
                default:
                    DestroyMusicDialogPreviews();
                    break;
            }

            UpdateEditorLayout();
        }

        private void BuildVolumePreview(ScreenNavigation navigation)
        {
            DestroyVolumePreview();
            VolumePreview = new VolumeDialog(Skin, RootConfig.Shared.MusicPlayer, navigation.VolumeDialogAnchor)
            {
                Parent = PreviewRoot,
                IsInteractionEnabled = false
            };
        }

        private void BuildMusicQueuePreview(ScreenNavigation navigation)
        {
            DestroyMusicQueuePreview();
            MusicQueuePreview = new MusicQueueDialog(RootConfig.Shared.MusicPlayer, navigation.MusicPlaybackController, navigation.QueueDialogAnchor)
            {
                Parent = PreviewRoot,
                IsInteractionEnabled = false
            };
        }

        private void DestroyVolumePreview()
        {
            VolumePreview?.Destroy();
            VolumePreview = null!;
        }

        private void DestroyMusicQueuePreview()
        {
            MusicQueuePreview?.Destroy();
            MusicQueuePreview = null!;
        }

        private void DestroyMusicDialogPreviews()
        {
            DestroyVolumePreview();
            DestroyMusicQueuePreview();
        }

        private void BuildHubPreview()
        {
            var selectedSection = HubPreview?.SelectedTab ?? HubPanel.HubSection.Users;
            DestroySurfacePreviews();

            HubPreview = new HubPanel(selectedSection, Skin, RootConfig, true)
            {
                Parent = PreviewRoot,
                Alignment = Alignment.TopRight
            };
            HubNavigationHeaderLayout = new FlexContainer
            {
                Parent = PreviewRoot
            };
            ScreenNavigation.SetHubOverlayState(true, HubNavigationHeaderLayout);

            editorTargets = new List<SkinEditorTarget>
            {
                new ("hub-layout", LocalizationManager.Get("SkinEditor_Component_HubLayout"), "Screens.Hub.Layout", HubPreview),
                new ("hub-panel", LocalizationManager.Get("SkinEditor_Component_HubPanel"), "Screens.Hub.Panel", 
                    HubPreview.NavigationHeader, HubPreview.SectionsHeader, HubPreview.ContentBackground) { ParentId = "hub-layout" },
                new ("hub-tabs", LocalizationManager.Get("SkinEditor_Component_HubTabs"), "Screens.Hub.Tabs", 
                    HubPreview.TabButtons[0], HubPreview.TabButtons[1], HubPreview.TabButtons[2]) { ParentId = "hub-panel" },
                new ("hub-sections", LocalizationManager.Get("SkinEditor_Component_HubSections"), "Screens.Hub.Sections", 
                    HubPreview.NotificationsSection.Header, HubPreview.UserSection.Header, HubPreview.SongRequestsSection.Header) { ParentId = "hub-panel" },
                new ("hub-users", LocalizationManager.Get("SkinEditor_Component_HubUsers"), "Screens.Hub.Users",
                    () => HubPreview?.SelectTab(HubPanel.HubSection.Users), HubPreview.UserSection.Header) { ParentId = "hub-sections" },
                new ("hub-notifications", LocalizationManager.Get("SkinEditor_Component_HubNotifications"), "Screens.Hub.Notifications",
                    () => HubPreview?.SelectTab(HubPanel.HubSection.Notifications), HubPreview.NotificationsSection.Header) { ParentId = "hub-sections" },
                new ("hub-song-requests", LocalizationManager.Get("SkinEditor_Component_HubSongRequests"), "Screens.Hub.SongRequests",
                    () => HubPreview?.SelectTab(HubPanel.HubSection.SongRequest), HubPreview.SongRequestsSection.Header) { ParentId = "hub-sections" }
            };

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);
        }

        private void BuildChatPreview()
        {
            DestroySurfacePreviews();
            ChatPreview = new ChatV2Dialog(Skin, RootConfig, true)
            {
                Parent = PreviewRoot,
                IsInteractionEnabled = false
            };
            editorTargets = new List<SkinEditorTarget>(ChatPreview.GetSkinEditorTargets());

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);
        }

        private void BuildOptionsPreview()
        {
            var categorySidebarExpanded = OptionsPreview?.IsCategorySidebarExpanded == true;
            DestroySurfacePreviews();
            OptionsPreview = new OptionsV2Dialog(Skin, RootConfig, true)
            {
                Parent = PreviewRoot,
                IsInteractionEnabled = false
            };
            OptionsPreview.RestoreCategorySidebarState(categorySidebarExpanded);
            editorTargets = new List<SkinEditorTarget>(OptionsPreview.GetSkinEditorTargets());

            LastWindowWidth = -1;
            LastWindowHeight = -1;
            UpdateResponsiveLayout(true);
        }

        private void DestroySurfacePreviews()
        {
            DestroyHubPreview();
            ChatPreview?.Destroy();
            ChatPreview = null!;
            OptionsPreview?.Destroy();
            OptionsPreview = null!;
            DestroyMusicDialogPreviews();
        }

        private void DestroyHubPreview()
        {
            if (HubNavigationHeaderLayout != null)
                ScreenNavigation.SetHubOverlayState(false);

            HubPreview?.Destroy();
            HubPreview = null!;
            HubNavigationHeaderLayout?.Destroy();
            HubNavigationHeaderLayout = null!;
        }

        private void UpdateEditorLayout()
        {
            Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            EditorRoot.Size = Container.Size;

            PreviewRoot.Position = new ScalableVector2(0, 0);
            PreviewRoot.Scale = Vector2.One;
            
            VolumePreview?.RefreshPreviewLayout();
            MusicQueuePreview?.RefreshPreviewLayout();
        }

        private void CreateAction(TextureRegion icon, string localizationKey, Action action)
        {
            var index = ActionButtons.Count;
            var button = new MainActionButton(() =>
            {
                if (!EditorLayoutActive)
                    action();
            }, Skin, Config.Actions)
            {
                Parent = ActionRow,
                Size = new ScalableVector2(Config.Actions.ButtonWidth, Config.Actions.ButtonHeight),
                CornerRadius = Config.Actions.CornerRadius,
                PerformHoverFade = false,
                AccentColor = SkinV2Color.Parse(Config.Actions.AccentColor)
            };
            button.SetIcon(icon, new Vector2(Config.Actions.IconSize, Config.Actions.IconSize));
            button.SetLabel(FontManager.GetWobbleFont(Config.Actions.Font), LocalizationManager.Get(localizationKey),
                Config.Actions.FontSize, SkinV2Color.Parse(Config.Actions.TextColor));
            button.Hovered += (sender, args) => SelectAction(index, false);

            var vertical = Config.Actions.Layout == SkinV2MainActionsLayout.Vertical;
            var options = new FlexItemOptions
            {
                Basis = vertical ? Config.Actions.ButtonHeight : Config.Actions.ButtonWidth,
                Grow = vertical ? 0 : 1,
                Shrink = 1
            };
            ActionOptions.Add(options);
            ActionButtons.Add(button);
            ActionRow.SetItemOptions(button, options);
        }

        private void UpdateResponsiveLayout(bool force = false)
        {
            var width = WindowManager.Width;
            var height = WindowManager.Height;

            if (!force && Math.Abs(width - LastWindowWidth) < 0.001f &&
                Math.Abs(height - LastWindowHeight) < 0.001f)
                return;

            LastWindowWidth = width;
            LastWindowHeight = height;

            // The root container captures the window size when it is constructed, so keep it
            // synchronized after resizes. Bottom-aligned children (such as the news card) are
            // recalculated when this changes.
            Container.Size = new ScalableVector2(width, height);
            PreviewRoot.Size = new ScalableVector2(width, height);
            ContentRoot.Size = new ScalableVector2(width, height);
            Background.Size = new ScalableVector2(width, height);
            if (BackgroundEffect != null)
                BackgroundEffect.Size = new ScalableVector2(width, height);

            if (HubPreview != null)
                HubPreview.ResizeHeight(height);

            ChatPreview?.RefreshPreviewLayout();
            OptionsPreview?.RefreshPreviewLayout();
            VolumePreview?.RefreshPreviewLayout();
            MusicQueuePreview?.RefreshPreviewLayout();
            if (HubNavigationHeaderLayout != null)
            {
                HubNavigationHeaderLayout.Position = new ScalableVector2(0, NavigationConfig.EdgePadding);
                HubNavigationHeaderLayout.Size = new ScalableVector2(
                    width - NavigationConfig.EdgePadding, NavigationConfig.Button.Size);
                HubNavigationHeaderLayout.RefreshLayout();
            }

            var contentWidth = Math.Max(Config.Layout.MinimumContentWidth,
                width - Config.Layout.HorizontalPadding * 2);
            var contentHeight = Math.Max(Config.Layout.MinimumContentHeight,
                height - NavigationBarHeight * 2);
            SafeArea.Position = new ScalableVector2(0, NavigationBarHeight);
            SafeArea.Size = new ScalableVector2(width, Math.Max(1, height - NavigationBarHeight * 2));

            var minLabelButtonWidth = ActionButtons.Count == 0
                ? SkinV2MainActionsConfig.MinButtonWidth
                : ActionButtons.Max(button => MathF.Ceiling(
                    (button.Icon?.Width ?? 0f) +
                    (button.Icon != null && button.Label != null ? MainActionButton.IconLabelSpacing : 0f) +
                    (button.Label?.Width ?? 0f) +
                    MainActionButton.HorizontalPadding * 2f));
            var minButtonWidth = Math.Max(SkinV2MainActionsConfig.MinButtonWidth, minLabelButtonWidth);
            var buttonWidth = Math.Min(contentWidth,
                MathHelper.Clamp(Config.Actions.ButtonWidth, minButtonWidth, SkinV2MainActionsConfig.MaxButtonWidth));
            var buttonHeight = MathHelper.Clamp(Config.Actions.ButtonHeight,
                SkinV2MainActionsConfig.MinButtonHeight, SkinV2MainActionsConfig.MaxButtonHeight);

            var vertical = Config.Actions.Layout == SkinV2MainActionsLayout.Vertical;
            int columns;
            if (vertical)
                columns = 1;
            else if (ActionButtons.Count * buttonWidth +
                     Math.Max(0, ActionButtons.Count - 1) * Config.Actions.Gap <= contentWidth)
                columns = ActionButtons.Count;
            else if (2 * buttonWidth + Config.Actions.Gap <= contentWidth)
                columns = 2;
            else
                columns = 1;
            ActionColumns = columns;

            var rows = Math.Max(1, (ActionButtons.Count + columns - 1) / columns);
            var actionWidth = vertical
                ? buttonWidth
                : Math.Min(contentWidth,
                    columns * buttonWidth + Math.Max(0, columns - 1) * Config.Actions.Gap + (columns > 1 ? 0.5f : 0f));
            var actionRowHeight = rows * buttonHeight + Math.Max(0, rows - 1) * Config.Actions.RowGap;

            ActionRow.Direction = vertical ? FlexDirection.Column : FlexDirection.Row;
            ActionRow.Wrap = !vertical && rows > 1 ? FlexWrap.Wrap : FlexWrap.NoWrap;
            ActionRow.Rotation = MathHelper.ToRadians(Config.Actions.RotationDegrees);
            ActionRow.Size = new ScalableVector2(actionWidth, actionRowHeight);
            foreach (var button in ActionButtons)
                button.Size = new ScalableVector2(buttonWidth, buttonHeight);
            foreach (var options in ActionOptions)
            {
                options.Basis = vertical ? buttonHeight : buttonWidth;
                options.Grow = 0;
                options.Shrink = vertical ? 0 : 1;
            }

            var logoTexture = Logo.Image;
            var logoScale = MathHelper.Clamp(Config.Logo.Scale, SkinV2MainLogoConfig.MinScale, SkinV2MainLogoConfig.MaxScale);
            var baseLogoWidth = Math.Min(logoTexture.Width,
                Math.Max(Config.Logo.MinimumWidth,
                    Math.Min(contentWidth - Config.Logo.HorizontalMargin, width * Config.Logo.ViewportWidthRatio)));
            var logoWidth = logoScale * baseLogoWidth;
            var logoHeight = logoWidth * logoTexture.Height / logoTexture.Width;
            var minLogoHeight = Math.Min(contentHeight,
                baseLogoWidth * SkinV2MainLogoConfig.MinScale * logoTexture.Height / logoTexture.Width);
            var maxLogoHeight = Math.Max(minLogoHeight, contentHeight - Config.Layout.RowGap - actionRowHeight);
            if (logoHeight > maxLogoHeight)
            {
                logoWidth *= maxLogoHeight / logoHeight;
                logoHeight = maxLogoHeight;
            }

            Logo.Size = new ScalableVector2(logoWidth, logoHeight);

            var logoBaseOffsetY = Config.Logo.Placement.Anchor == Alignment.MidCenter
                ? -(Config.Layout.RowGap + logoHeight) / 2f
                : 0;
            var actionBaseOffsetY = Config.Actions.Placement.Anchor == Alignment.MidCenter
                ? (Config.Layout.RowGap + actionRowHeight) / 2f
                : 0;
            var targetNewsWidth = MathHelper.Clamp(Config.News.MaximumWidth,
                SkinV2MainNewsConfig.MinMaximumWidth, SkinV2MainNewsConfig.MaxMaximumWidth);
            News.ApplyWidth(Math.Min(targetNewsWidth, contentWidth - Config.News.HorizontalMargin));
            Config.Logo.Placement.ApplyClamped(Logo, new Vector2(SafeArea.Width, SafeArea.Height), 0, logoBaseOffsetY);
            Config.Actions.Placement.Apply(ActionRow, 0, actionBaseOffsetY);
            Config.News.Placement.ApplyClamped(News, new Vector2(SafeArea.Width, SafeArea.Height));
            var layerItems = new List<(Drawable Drawable, SkinV2PlacementConfig Placement)>
            {
                (ActionRow, Config.Actions.Placement),
                (News, Config.News.Placement)
            };
            foreach (var (customConfig, customSprite) in CustomElements)
                layerItems.Add((customSprite, customConfig.Placement));
            SkinV2PlacementConfig.ApplyLayerOrder(SafeArea, layerItems.ToArray());

            if (Logo.Parent == SafeArea)
            {
                SafeArea.Children.Remove(Logo);
                SafeArea.Children.Add(Logo);
            }

            ActionRow.RefreshLayout();
            RefreshCustomElementPlacements();
            UpdateEditorLayout();
        }

        private Sprite CreateBackgroundEffect(SkinV2MainBackgroundEffect effect)
        {
            var primaryColor = SkinV2Color.Parse(Config.BackgroundEffects.PrimaryColor);
            var secondaryColor = SkinV2Color.Parse(Config.BackgroundEffects.SecondaryColor);

            switch (effect)
            {
                case SkinV2MainBackgroundEffect.Particles:
                    return new BackgroundParticleSystem(primaryColor, secondaryColor);
                case SkinV2MainBackgroundEffect.SoftPop:
                    return new BackgroundSoftPopParticleSystem(primaryColor, secondaryColor);
                case SkinV2MainBackgroundEffect.Matrix:
                    return new BackgroundMatrixIconSystem(LoadBackgroundEffectIcons(), primaryColor, secondaryColor);
                case SkinV2MainBackgroundEffect.RibbonTrail:
                    return new BackgroundRibbonTrailSystem(primaryColor, secondaryColor);
                case SkinV2MainBackgroundEffect.Snowfall:
                    return new BackgroundSnowfallIconSystem(LoadBackgroundEffectIcons(), primaryColor, secondaryColor);
                case SkinV2MainBackgroundEffect.StreakRain:
                    return new BackgroundStreakRainSystem(primaryColor, secondaryColor);
                default:
                    return null!;
            }
        }

        private Texture2D[] LoadBackgroundEffectIcons()
        {
            var icons = Config.BackgroundEffects.Icons;
            return new[]
            {
                Skin.LoadTexture(icons.Primary,
                    TextureManager.Load(
                        "Quaver.Resources/Textures/UI/Screens/Main/BackgroundShapes/shape-primary.png")),
                Skin.LoadTexture(icons.Secondary,
                    TextureManager.Load(
                        "Quaver.Resources/Textures/UI/Screens/Main/BackgroundShapes/shape-secondary.png")),
                Skin.LoadTexture(icons.Tertiary,
                    TextureManager.Load(
                        "Quaver.Resources/Textures/UI/Screens/Main/BackgroundShapes/shape-tertiary.png"))
            };
        }

        private sealed class MainActionButton : RoundedButton
        {
            public const float HorizontalPadding = 16f;
            public const float IconLabelSpacing = 8f;

            private RoundedButton Indicator { get; }

            private bool isSelected;

            public bool IsSelected
            {
                get => isSelected;
                set
                {
                    if (isSelected == value)
                        return;

                    isSelected = value;
                    UpdateVisualState();
                }
            }

            private SkinV2StateFill Fill { get; }
            private SkinV2Fill Normal { get; }
            private SkinV2Fill Hover { get; }

            public Color AccentColor
            {
                set => Indicator.Tint = value;
            }

            private SkinV2MainActionsConfig Config { get; }

            public MainActionButton(Action action, SkinStoreV2Lease skin, SkinV2MainActionsConfig config)
                : base((sender, args) => action())
            {
                Config = config;
                Normal = SkinV2FillRenderer.Resolve(skin, config.Background);
                Hover = SkinV2FillRenderer.Resolve(skin, config.HoverBackground);
                Fill = new SkinV2StateFill(this);
                Fill.Apply(Normal);
                var vertical = config.Layout == SkinV2MainActionsLayout.Vertical;
                Indicator = new RoundedButton
                {
                    Parent = this,
                    Alignment = vertical ? Alignment.MidLeft : Alignment.BotCenter,
                    Position = vertical
                        ? new ScalableVector2(-(Config.IndicatorHeight + Config.IndicatorSpacing), 0)
                        : new ScalableVector2(0, Config.IndicatorHeight + Config.IndicatorSpacing),
                    Size = vertical
                        ? new ScalableVector2(Config.IndicatorHeight, Math.Min(Config.IndicatorWidth, Config.ButtonHeight))
                        : new ScalableVector2(Config.IndicatorWidth, Config.IndicatorHeight),
                    Tint = Color.White,
                    Alpha = Config.IndicatorIdleOpacity,
                    PerformHoverFade = false,
                    IsClickable = false,
                    IsInteractionEnabled = false
                };
            }

            public override void Update(GameTime gameTime)
            {
                base.Update(gameTime);
                ApplyTextAlignment();
            }

            protected override bool IsMouseInClickArea() =>
                SkinEditorOverlay.ContainsScreenPoint(this, MouseManager.CurrentState.Position);

            private void ApplyTextAlignment()
            {
                if (Icon == null || Label == null)
                    return;

                var totalWidth = Icon.Width + IconLabelSpacing + Label.Width;
                var maxOffset = Math.Max(0f, (Width - totalWidth) / 2f - HorizontalPadding);
                var groupCenterX = Config.TextAlignment switch
                {
                    SkinV2MainActionsTextAlignment.Left => -maxOffset,
                    SkinV2MainActionsTextAlignment.Right => maxOffset,
                    _ => 0f
                };

                var iconX = groupCenterX - totalWidth / 2f + Icon.Width / 2f;
                var labelX = iconX + Icon.Width / 2f + IconLabelSpacing + Label.Width / 2f;
                if (Math.Abs(Icon.X - iconX) > 0.001f)
                    Icon.X = iconX;
                if (Math.Abs(Label.X - labelX) > 0.001f)
                    Label.X = labelX;
            }

            private void UpdateVisualState()
            {
                Fill.Apply(IsSelected ? Hover : Normal);
                Indicator.Alpha = IsSelected ? 1 : Config.IndicatorIdleOpacity;
            }
        }
    }
}
