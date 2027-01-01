using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Playfields.Layout;
using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.Tests.Playfield;

public sealed class GameplayPlayfieldTestScreen : QuaverScreen
{
    public GameplayPlayfieldTestScreen() => View = new PlayfieldTestView(this);

    public override QuaverScreenType Type => QuaverScreenType.Menu;

    public override UserClientStatus GetClientStatus() =>
        new(ClientStatus.InMenus, -1, "", (byte)ConfigManager.SelectedGameMode.Value, "", 0);

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (!Exiting && KeyboardManager.IsUniqueKeyPress(Keys.Escape))
            Exit(QuaverScreenFactory.CreateMainMenu);
    }
}

internal sealed class PlayfieldTestView : ScreenView
{
    private readonly GameplayMap map = PlayfieldTestScene.CreateMap();
    private readonly PlayfieldVisibilityIndex visibility;
    private readonly Dictionary<string, Texture2D> textures = new();
    private readonly Container stage;
    private readonly SpriteTextPlus status;
    private SkinStoreV2Lease? skin;
    private GameplayPlayfield field = null!;
    private Container guides = null!;
    private PlayfieldTestMode mode;
    private ScrollDirection direction = ScrollDirection.Down;
    private bool paused;
    private bool showGuides = true;
    private double time = 500;

    public PlayfieldTestView(Screen screen) : base(screen)
    {
        visibility = new PlayfieldVisibilityIndex(map);
        Container.Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
        stage = new Container { Parent = Container, Size = Container.Size };
        Label("PLAYFIELD   /   4K", 32, 24, Color.White);
        status = Label("", 78, 17, new Color(123, 222, 241));
        Label("1    Baseline\n2    Nested uniform\n3    Nested non-uniform\n4    Current V2 skin", 202, 18, Color.White);
        Label("Space    Pause / resume\nLeft / Right    Step 50 ms\nU    Scroll direction\nG    Affine guides\nR    Restart\nEsc    Menu",
            340, 16, new Color(174, 190, 209));
        Label("Blue    Lane center\nGold    Receptor axis", 520, 16, new Color(153, 192, 215));
        Rebuild();

        SpriteTextPlus Label(string text, float y, int size, Color color) =>
            new(FontManager.GetWobbleFont(Fonts.InterSemiBold), text, size, cache: false)
            {
                Parent = Container, X = 32, Y = y, Tint = color
            };
    }

    private void Rebuild()
    {
        field?.Destroy();
        guides?.Destroy();
        var scroll = new GameplayScrollSettings(map, speed: 95);
        if (mode == PlayfieldTestMode.ActiveSkin)
        {
            skin ??= SkinManager.AcquireV2();
            field = new GameplayPlayfield(map, visibility, skin, scroll, direction);
        }
        else
        {
            var config = PlayfieldTestScene.CreateConfig(mode, direction);
            field = new GameplayPlayfield(map, visibility, config, LoadTexture, scroll, direction);
        }

        field.Parent = stage;
        field.X = (WindowManager.Width - field.Layout.Width * field.Scale.X) / 2;
        guides = new Container
        {
            Parent = stage, Size = field.Size, X = field.X, Pivot = Vector2.Zero,
            Scale = field.Scale, Visible = showGuides, DrawIfOffScreen = true
        };
        foreach (var lane in field.Layout.Lanes)
        {
            var x = lane.Width / 2;
            var y = lane.HitPositionY;
            Line(lane, new Vector2(x, 0), new Vector2(x, GameplayPlayfieldLayout.Height),
                new Color(157, 205, 234) * 0.45f);
            Line(lane, new Vector2(0, y), new Vector2(lane.Width, y), new Color(255, 190, 78));
        }
        UpdateStatus();
    }

    private void Line(GameplayLaneLayout lane, Vector2 start, Vector2 end, Color color)
    {
        var a = PlayfieldTestScene.Project(field.Layout, lane, start);
        var delta = PlayfieldTestScene.Project(field.Layout, lane, end) - a;
        _ = new Sprite
        {
            Parent = guides, Pivot = Vector2.Zero, X = a.X, Y = a.Y, Width = delta.Length(),
            Height = 2, Rotation = MathF.Atan2(delta.Y, delta.X), Tint = color, DrawIfOffScreen = true
        };
    }

    // Use asymmetric caps to expose vertical flips even without a configured gameplay skin.
    private TextureRegion LoadTexture(string name)
    {
        if (textures.TryGetValue(name, out var cached))
            return cached;

        var color = name switch
        {
            "idle" => new Color(65, 87, 115),
            "pressed" => new Color(255, 205, 104),
            "body" => new Color(33, 134, 164),
            "tail" => new Color(163, 135, 255),
            _ => new Color(82, 223, 233)
        };
        const int width = 96;
        const int height = 24;
        var pixels = new Color[width * height];
        Array.Fill(pixels, color);
        if (name != "body")
            Array.Fill(pixels, Color.White, 0, width * 4);
        var texture = new Texture2D(GameBase.Game.GraphicsDevice, width, height);
        texture.SetData(pixels);
        textures.Add(name, texture);
        return texture;
    }

    public override void Update(GameTime gameTime)
    {
        var previous = mode;
        if (KeyboardManager.IsUniqueKeyPress(Keys.D1)) mode = PlayfieldTestMode.Baseline;
        if (KeyboardManager.IsUniqueKeyPress(Keys.D2)) mode = PlayfieldTestMode.Uniform;
        if (KeyboardManager.IsUniqueKeyPress(Keys.D3)) mode = PlayfieldTestMode.NonUniform;
        if (KeyboardManager.IsUniqueKeyPress(Keys.D4)) mode = PlayfieldTestMode.ActiveSkin;
        var flip = KeyboardManager.IsUniqueKeyPress(Keys.U);
        if (flip)
            direction = direction == ScrollDirection.Down ? ScrollDirection.Up : ScrollDirection.Down;
        if (mode != previous || flip)
            Rebuild();

        if (KeyboardManager.IsUniqueKeyPress(Keys.G))
            guides.Visible = showGuides = !showGuides;
        var wasPaused = paused;
        if (KeyboardManager.IsUniqueKeyPress(Keys.Space))
            paused = !paused;
        var step = (KeyboardManager.IsUniqueKeyPress(Keys.Right) ? 1 : 0)
            - (KeyboardManager.IsUniqueKeyPress(Keys.Left) ? 1 : 0);
        if (step != 0)
            paused = true;
        var before = time;
        time += paused ? step * 50 : gameTime.ElapsedGameTime.TotalMilliseconds;
        time = (time + PlayfieldTestScene.Duration) % PlayfieldTestScene.Duration;
        if (KeyboardManager.IsUniqueKeyPress(Keys.R))
            time = 0;
        if (wasPaused != paused || (int)(before / 100) != (int)(time / 100) || (paused && before != time))
            UpdateStatus();

        PlayfieldTestScene.ShowFrame(field, time);
        Container.Update(gameTime);
    }

    private void UpdateStatus()
    {
        var transform = field.Layout.Transform;
        var lane = field.Layout.Lanes[0].Transform;
        var name = mode switch
        {
            PlayfieldTestMode.NonUniform => "Non-uniform",
            PlayfieldTestMode.ActiveSkin => "Current skin",
            _ => mode.ToString()
        };
        status.Text = $"{name}   /   {direction}\n" +
            $"Field    {MathHelper.ToDegrees(transform.Rotation):0.#} deg    {transform.Scale.X:0.##} x {transform.Scale.Y:0.##}\n" +
            $"Lane 1    {MathHelper.ToDegrees(lane.Rotation):0.#} deg    {lane.Scale.X:0.##} x {lane.Scale.Y:0.##}\n" +
            $"{(paused ? "Paused" : "Playing")}   {time / 1000:0.000} s";
    }

    public override void Draw(GameTime gameTime)
    {
        GameBase.Game.GraphicsDevice.Clear(new Color(14, 21, 33));
        Container.Draw(gameTime);
    }

    public override void Destroy()
    {
        Container.Destroy();
        foreach (var texture in textures.Values)
            texture.Dispose();
        skin?.Dispose();
    }
}
