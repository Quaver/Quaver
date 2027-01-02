using System;
using System.Collections.Generic;
using ImGuiNET;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.API.Maps;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Graphs;
using Quaver.Shared.Graphics.Menu.Border;
using Quaver.Shared.Helpers;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Edit.Plugins;
using Quaver.Shared.Screens.Edit.UI.AutoMods;
using Quaver.Shared.Screens.Edit.UI.Footer;
using Quaver.Shared.Screens.Edit.UI.Menu;
using Quaver.Shared.Screens.Edit.UI.Panels;
using Quaver.Shared.Screens.Edit.UI.Panels.Layers;
using Quaver.Shared.Screens.Edit.UI.Playfield;
using Quaver.Shared.Screens.Edit.UI.Playfield.Selection;
using Quaver.Shared.Screens.Edit.UI.Preview;
using Quaver.Shared.Screens.Selection.UI;
using Quaver.Shared.Screens.Selection.UI.Modifiers;
using Quaver.Shared.Screens.Selection.UI.Preview;
using TagLib.Matroska;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.ImGUI;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.UI;
using Wobble.Graphics.UI.Buttons;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens.Edit
{
    public class EditScreenView : ScreenView
    {
        /// <summary>
        /// </summary>
        private EditScreen EditScreen => (EditScreen)Screen;

        /// <summary>
        /// </summary>
        private BackgroundImage Background { get; set; } = null!;

        /// <summary>
        /// </summary>
        public EditorPlayfield Playfield { get; set; } = null!;

        /// <summary>
        /// </summary>
        private EditorPlayfield UnEditablePlayfield { get; set; } = null!;

        /// <summary>
        /// </summary>
        private EditorFooter Footer { get; set; }

        /// <summary>
        /// </summary>
        internal EditorPanelDetails Details { get; set; } = null!;

        /// <summary>
        /// </summary>
        internal EditorPanelCompositionTools CompositionTools { get; set; } = null!;

        /// <summary>
        /// </summary>
        internal EditorPanelHitsounds Hitsounds { get; set; } = null!;

        /// <summary>
        /// </summary>
        public EditorPanelLayers Layers { get; private set; } = null!;

        /// <summary>
        /// </summary>
        private EditorFileMenuBar MenuBar { get; }

        /// <summary>
        /// </summary>
        private EditorRectangleSelector Selector { get; set; } = null!;

        /// <summary>
        /// </summary>
        internal EditorMapPreview MapPreview { get; set; } = null!;

        /// <summary>
        /// </summary>
        public EditorAutoModPanelContainer AutoMod { get; private set; } = null!;

        /// <summary>
        /// </summary>
        public Container PanelContainer { get; private set; }

        /// <summary>
        /// </summary>
        public bool IsImGuiHovered => IsImGuiMouseCaptured || IsImGuiKeyboardCaptured;

        /// <summary>
        ///     Whether an ImGui context currently owns or requests mouse input.
        /// </summary>
        public bool IsImGuiMouseCaptured { get; private set; }

        /// <summary>
        ///     Whether an ImGui context currently owns or requests keyboard input.
        /// </summary>
        public bool IsImGuiKeyboardCaptured { get; private set; }

        /// <summary>
        ///     The back-to-front draw order of editor plugins.
        /// </summary>
        private List<IEditorPlugin> PluginDrawOrder { get; }

        /// <summary>
        ///     Saves the layout of current windows when the screen is exited
        /// </summary>
        public bool SaveWindowLayoutOnExit { get; set; } = true;

        /// <summary>
        ///     Maximum allowed custom FPS in editor
        /// </summary>
        private const int MaximumCustomFps = 500;

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="screen"></param>
        public EditScreenView(Screen screen) : base(screen)
        {
            PluginDrawOrder = new List<IEditorPlugin>(EditScreen.Plugins);

            if (ConfigManager.FpsLimiterType.Value == FpsLimitType.Custom &&
                ConfigManager.CustomFpsLimit.Value > MaximumCustomFps)
            {
                Container.ScheduleUpdate(() =>
                    ((QuaverGame)GameBase.Game).SetFps(FpsLimitType.Unlimited, MaximumCustomFps)
                );
            }

            CreateBackground();
            CreatePlayfield();
            CreateFooter();
            CreateSelector();
            PanelContainer = new Container { Parent = Container };
            CreateDetailsPanel();
            CreateCompositionTools();
            CreateHitsoundsPanel();
            CreateLayersPanel();
            CreateAutoMod();

            if (EditScreen.DisplayGameplayPreview.Value)
                CreateGameplayPreview();

            MenuBar = new EditorFileMenuBar(EditScreen);

            EditScreen.DisplayGameplayPreview.ValueChanged += OnDisplayGameplayPreviewChanged;
            EditScreen.UneditableMap.ValueChanged += OnUneditableMapChanged;
            EditScreen.BackgroundBrightness.ValueChanged += OnBackgroundBrightnessChanged;
            BackgroundHelper.Loaded += OnBackgroundLoaded;
            Footer!.Parent = Container;

            ThreadScheduler.Run(() =>
            {
                if (MapManager.GetBackgroundPath(BackgroundHelper.Map) != MapManager.GetBackgroundPath(EditScreen.Map))
                    BackgroundHelper.Load(EditScreen.Map);
            });
            StructuredConfigManager.WindowStates.Value.ApplyState(this);
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        public override void Update(GameTime gameTime)
        {
            Container?.Update(gameTime);
        }

        /// <inheritdoc />
        ///  <summary>
        ///  </summary>
        ///  <param name="gameTime"></param>
        public override void Draw(GameTime gameTime)
        {
            GameBase.Game.GraphicsDevice.Clear(Color.Black);
            Container?.Draw(gameTime);

            IsImGuiMouseCaptured = false;
            IsImGuiKeyboardCaptured = false;

            if (MenuBar != null && !EditScreen.Exiting)
            {
                if (DialogManager.Dialogs.Count == 0)
                    DrawPlugins(gameTime);

                MenuBar?.Draw(gameTime);
                GameBase.Game.TryEndBatch();

                if (ImGui.IsAnyItemHovered() || ImGui.IsAnyItemActive() || ImGui.IsAnyItemFocused())
                {
                    IsImGuiMouseCaptured = true;
                    IsImGuiKeyboardCaptured = true;
                }
            }

            Button.IsGloballyClickable = !IsImGuiMouseCaptured;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            if (SaveWindowLayoutOnExit)
                SaveWindowStates();

            if (ConfigManager.FpsLimiterType.Value == FpsLimitType.Custom)
                ((QuaverGame)GameBase.Game).SetFps(FpsLimitType.Custom, ConfigManager.CustomFpsLimit.Value);

            Container?.Destroy();

            // ReSharper disable twice DelegateSubtraction
            EditScreen.UneditableMap.ValueChanged -= OnUneditableMapChanged;
            EditScreen.BackgroundBrightness.ValueChanged -= OnBackgroundBrightnessChanged;
            EditScreen.DisplayGameplayPreview.ValueChanged -= OnDisplayGameplayPreviewChanged;

            BackgroundHelper.Loaded -= OnBackgroundLoaded;
        }

        private void SaveWindowStates()
        {
            StructuredConfigManager.WindowStates.Value.RetrieveState(this);
            StructuredConfigManager.WindowStates.TriggerChange();
        }

        /// <summary>
        /// </summary>
        private void CreateBackground()
        {
            var tex = EditScreen.BackgroundStore?.Texture ?? BackgroundHelper.RawTexture ?? UserInterface.Triangles;
            var dim = tex == UserInterface.Triangles ? 0 : 100 - EditScreen.BackgroundBrightness.Value;

            Background = new BackgroundImage(tex, dim, false)
            {
                Parent = Container
            };
        }

        /// <summary>
        /// </summary>
        private void CreatePlayfield() => Playfield = new EditorPlayfield(EditScreen.WorkingMap, EditScreen.ActionManager, EditScreen.EditorSkin,
            EditScreen.Track, EditScreen.BeatSnap, EditScreen.PlayfieldScrollSpeed, EditScreen.AnchorHitObjectsAtMidpoint,
            EditScreen.ScaleScrollSpeedWithRate, EditScreen.BeatSnapColor, EditScreen.ObjectColoring, EditScreen.CompositionTool,
            EditScreen.LongNoteOpacity, EditScreen.SelectedHitObjects, EditScreen.SelectedLayer, EditScreen.DefaultLayer,
            EditScreen.PlaceObjectsOnNearestTick, EditScreen.ShowWaveform, EditScreen.ShowSpectrogram,
            EditScreen.ShowBookmarks, EditScreen.AudioDirection, EditScreen.WaveformFilter, EditScreen.SpectrogramFftSize)
        { Parent = Container };

        /// <summary>
        /// </summary>
        private void CreateDetailsPanel() => Details = new EditorPanelDetails(EditScreen.WorkingMap, EditScreen.BeatSnap,
            EditScreen.Track, EditScreen.ActionManager)
        {
            Parent = PanelContainer,
            Alignment = Alignment.MidLeft,
            Y = -200
        };

        /// <summary>
        /// </summary>
        private void CreateCompositionTools() => CompositionTools = new EditorPanelCompositionTools(EditScreen.CompositionTool)
        {
            Parent = PanelContainer,
            Alignment = Alignment.MidLeft,
            Y = 200
        };

        /// <summary>
        /// </summary>
        private void CreateHitsoundsPanel() => Hitsounds = new EditorPanelHitsounds(EditScreen.SelectedHitObjects, EditScreen.ActionManager)
        {
            Parent = PanelContainer,
            Alignment = Alignment.MidRight,
            Y = 200
        };

        private void CreateLayersPanel() => Layers = new EditorPanelLayers(EditScreen.ActionManager, EditScreen.WorkingMap,
            EditScreen.SelectedLayer, EditScreen.DefaultLayer, EditScreen.SelectedHitObjects, EditScreen.ObjectColoring)
        {
            Parent = PanelContainer,
            Alignment = Alignment.MidRight,
            Y = -200
        };

        /// <summary>
        /// </summary>
        private void CreateFooter() => Footer = new EditorFooter(EditScreen, EditScreen.Track)
        {
            Parent = Container,
            Alignment = Alignment.BotLeft,
        };

        /// <summary>
        /// </summary>
        private void CreateSelector()
        {
            Selector = new EditorRectangleSelector(EditScreen.WorkingMap, EditScreen.CompositionTool, Playfield, Footer,
                EditScreen.Track, EditScreen.SelectedHitObjects)
            {
                Parent = Container
            };
        }

        /// <summary>
        /// </summary>
        private void CreateOtherDifficultyPlayfield()
        {
            if (EditScreen.UneditableMap.Value == null)
                return;

            UnEditablePlayfield = new EditorPlayfield(EditScreen.UneditableMap.Value, EditScreen.ActionManager,
                EditScreen.EditorSkin,
                EditScreen.Track, EditScreen.BeatSnap, EditScreen.PlayfieldScrollSpeed,
                EditScreen.AnchorHitObjectsAtMidpoint, EditScreen.ScaleScrollSpeedWithRate,
                EditScreen.BeatSnapColor, EditScreen.ObjectColoring, EditScreen.CompositionTool, EditScreen.LongNoteOpacity,
                EditScreen.SelectedHitObjects, EditScreen.SelectedLayer, EditScreen.DefaultLayer, EditScreen.PlaceObjectsOnNearestTick,
                EditScreen.ShowWaveform, EditScreen.ShowSpectrogram, EditScreen.ShowBookmarks, EditScreen.AudioDirection,
                EditScreen.WaveformFilter, EditScreen.SpectrogramFftSize, true)
            {
                Parent = Container,
                Alignment = Alignment.TopCenter
            };

            // Reset the parent of the footer, so it draws over this playfield.
            Footer!.Parent = Container;
        }

        /// <summary>
        /// </summary>
        private void PositionPlayfields()
        {
            if (UnEditablePlayfield == null)
                return;

            var keyCount = ModeHelper.ToKeyCount(EditScreen.WorkingMap.Mode);
            var spacing = 120 * 4 / keyCount;

            Playfield.X = -Playfield.Width / 2 - spacing;
            UnEditablePlayfield.X = Playfield.Width / 2 + spacing;

            Playfield.ResetObjectPositions();
            UnEditablePlayfield.ResetObjectPositions();

            // Makes it so that the playfield bookmark tooltips appear above reference difficulty
            Playfield.Parent = Container;

            // Keep the selection rectangle above both playfields and their hit objects.
            Selector.Parent = Container;
        }

        /// <summary>
        ///     Called when the user wants to view an uneditable map
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnUneditableMapChanged(object? sender, BindableValueChangedEventArgs<Qua> e)
        {
            Container.AddScheduledUpdate(() =>
            {
                if (e.Value != EditScreen.UneditableMap.Value)
                    return;

                if (e.Value != null)
                {
                    if (MapPreview != null)
                    {
                        MapPreview.Destroy();
                        MapPreview = null!;
                    }

                    EditScreen.DisplayGameplayPreview.Value = false;
                }

                UnEditablePlayfield?.Destroy();
                UnEditablePlayfield = null!;

                if (e.Value == null)
                {
                    Playfield.X = 0;
                    return;
                }

                CreateOtherDifficultyPlayfield();
                PositionPlayfields();
                ResetPanelParents();
            });
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnBackgroundBrightnessChanged(object? sender, BindableValueChangedEventArgs<int> e)
        {
            if (Background.Image == UserInterface.Triangles)
            {
                Background.Dim = 0;
                return;
            }

            Background.Dim = 100 - e.Value;
        }

        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        private void DrawPlugins(GameTime gameTime)
        {
            IEditorPlugin activatedPlugin = null!;

            for (var i = 0; i < PluginDrawOrder.Count; i++)
            {
                var plugin = PluginDrawOrder[i];

                if (!plugin.IsActive)
                    continue;

                plugin.Draw(gameTime);

                if (plugin is SpriteImGui { WasActivatedByMouse: true })
                    activatedPlugin = plugin;

                if (ImGui.IsAnyItemHovered() || plugin.IsWindowHovered)
                {
                    IsImGuiMouseCaptured = true;
                    IsImGuiKeyboardCaptured = true;
                }

                if (plugin is not SpriteImGui imgui)
                    continue;

                if (imgui.IsMouseHovered || imgui.IsMouseInputOwner || imgui.WantsMouseInput)
                    IsImGuiMouseCaptured = true;

                if (imgui.IsMouseHovered || imgui.IsMouseInputOwner || imgui.WantsKeyboardInput)
                    IsImGuiKeyboardCaptured = true;
            }

            if (activatedPlugin == null || PluginDrawOrder[^1] == activatedPlugin)
                return;

            PluginDrawOrder.Remove(activatedPlugin);
            PluginDrawOrder.Add(activatedPlugin);
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnBackgroundLoaded(object? sender, BackgroundLoadedEventArgs e)
        {
            Background.BrightnessSprite.ClearAnimations();

            Container.AddScheduledUpdate(() =>
            {
                Background.BrightnessSprite.Alpha = 1;
                Background.Image = e.Texture;
                Background.BrightnessSprite.FadeTo(Background.Dim / 100f, Easing.Linear, 250);
            });
        }

        /// <summary>
        /// </summary>
        private void CreateGameplayPreview()
        {
            if (MapPreview != null)
                return;

            MapPreview = new EditorMapPreview(EditScreen.ActionManager, new Bindable<bool>(false), EditScreen.ActiveLeftPanel,
                (int)WindowManager.Height - MenuBorder.HEIGHT - 34, EditScreen.Track, EditScreen.WorkingMap)
            {
                Parent = Container,
                Alignment = Alignment.TopCenter,
                Y = 34,
            };

            var keyCount = ModeHelper.ToKeyCount(EditScreen.WorkingMap.Mode);
            var spacing = 120 * 4 / keyCount;

            Playfield.X = -Playfield.Width / 2 - spacing;
            MapPreview.X = Playfield.Width / 2 + spacing;

            // Makes it so that the playfield bookmark tooltips appear above preview.
            Playfield.Parent = Container;

            // Makes it so the selector goes above editor after enabling preview.
            Selector.Parent = Container;

            ResetPanelParents();
        }

        /// <summary>
        /// </summary>
        private void CreateAutoMod() => AutoMod = new EditorAutoModPanelContainer(EditScreen)
        {
            Parent = Container
        };

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnDisplayGameplayPreviewChanged(object? sender, BindableValueChangedEventArgs<bool> e)
        {
            if (e.Value)
            {
                UnEditablePlayfield?.Destroy();
                UnEditablePlayfield = null!;

                if (MapPreview == null)
                    CreateGameplayPreview();

                return;
            }

            MapPreview?.Destroy();
            MapPreview = null!;
            Playfield.X = 0;
        }

        /// <summary>
        ///     To make sure that the panels are always displayed on top
        /// </summary>
        private void ResetPanelParents()
        {
            PanelContainer.Parent = Container;
            AutoMod.Parent = Container;
            Footer!.Parent = Container;
        }
    }
}
