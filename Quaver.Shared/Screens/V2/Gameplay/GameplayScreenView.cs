using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Gameplay;

internal sealed class GameplayScreenView : ScreenView, ISkinV2MultiSurfaceEditorHost,
    ISkinV2EditorTargetSelectionHost
{
    private SkinStoreV2Lease Skin { get; }

    private SkinV2Config RootConfig { get; set; }

    private SkinV2GameplayConfig Config => RootConfig.Screens.Gameplay;

    private readonly List<SkinEditorTarget> editorTargets = [];

    private readonly List<SkinEditorSurface> editorSurfaces;

    private const string GameplayEditorSurfaceId = "gameplay";

    /// <inheritdoc />
    public string EditorGroupLabel => "?";

    /// <inheritdoc />
    public Container PreviewRoot { get; }

    /// <inheritdoc />
    public Container EditorRoot { get; }

    public Container ContentRoot { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<SkinEditorTarget> EditorTargets => editorTargets;

    /// <inheritdoc />
    public IReadOnlyList<SkinEditorSurface> EditorSurfaces => editorSurfaces;

    /// <inheritdoc />
    public string ActiveEditorSurfaceId => GameplayEditorSurfaceId;

    /// <inheritdoc />
    public GameplayScreenView(Screen screen) : base(screen)
    {
        Skin = SkinManager.AcquireV2();
        RootConfig = Skin.Config;

        Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
        PreviewRoot = new Container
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

        editorSurfaces =
        [
            new SkinEditorSurface(GameplayEditorSurfaceId,
                LocalizationManager.Get("SkinEditor_Group_Gameplay")),
        ];

        BuildContent();
    }


    private void BuildContent()
    {
        ContentRoot?.Destroy();
        ContentRoot = new Container
        {
            Parent = PreviewRoot,
            Size = new ScalableVector2(WindowManager.Width, WindowManager.Height)
        };
    }

    /// <inheritdoc />
    public override void Update(GameTime gameTime)
    {
        Container.Update(gameTime);
    }

    /// <inheritdoc />
    public override void Draw(GameTime gameTime)
    {
        GameBase.Game.GraphicsDevice.Clear(Color.Black);
        Container.Draw(gameTime);
    }

    /// <inheritdoc />
    public override void Destroy()
    {
        Container.Destroy();
        Skin.Dispose();
    }

    private void UpdateEditorLayout()
    {
        throw new System.NotImplementedException();
    }

    /// <inheritdoc />
    public void SetSkinEditorLayout(bool active, float leftPanelWidth = 0,
        float rightPanelWidth = 0,
        float assetPanelHeight = 0)
    {
        if (!active && ActiveEditorSurfaceId != GameplayEditorSurfaceId)
            SelectEditorSurface(GameplayEditorSurfaceId, RootConfig);

        EditorRoot.Visible = active;

        UpdateEditorLayout();
    }

    /// <inheritdoc />
    public void ApplySkinEditorPreview(SkinV2Config config)
    {
        RootConfig = config;

        BuildContent();
        var navigation = ScreenNavigation.ReplaceAttached(PreviewRoot, RootConfig);
        navigation.ShowMainFooter();
        AddNavigationTargets(navigation);

        UpdateEditorLayout();
    }

    private void AddNavigationTargets(ScreenNavigation navigation)
    {
        throw new System.NotImplementedException();
    }

    /// <inheritdoc />
    public void EnsureNavigation()
    {
        throw new InvalidOperationException("Navigation is disabled");
    }

    /// <inheritdoc />
    public void SelectEditorSurface(string surfaceId, SkinV2Config config)
    {
        throw new System.NotImplementedException();
    }

    /// <inheritdoc />
    public void OnSkinEditorTargetSelected(string? targetId)
    {
        throw new System.NotImplementedException();
    }
}