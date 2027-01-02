/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Transitions;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.V2;
using Quaver.Shared.Window;
using Wobble;
using Wobble.Graphics.UI.Buttons;
using Wobble.Logging;
using Wobble.Scheduling;
using Wobble.Screens;
using Wobble.Window;

namespace Quaver.Shared.Screens
{
    public static class QuaverScreenManager
    {
        private const int TransitionWaitTimeout = 5000;

        /// <summary>
        ///     The previous screen that the user was on.
        /// </summary>
        public static QuaverScreenType LastScreen { get; private set; } = QuaverScreenType.None;

        /// <summary>
        ///     Task that's ran when fetching for leaderboard scores
        /// </summary>
        private static TaskHandler<ScreenChangeRequest, QuaverScreen> ScreenLoadTask { get; set; } = null!;

        /// <summary>
        ///     Incremented on every requested screen change. If a screen finishes loading with an
        ///     outdated version it's been replaced by a newer request and gets destroyed instead of shown.
        /// </summary>
        private static long ScreenChangeVersion;

        public static void Initialize()
        {
            ScreenLoadTask = new TaskHandler<ScreenChangeRequest, QuaverScreen>(LoadScreen);
            ScreenLoadTask.OnCompleted += OnCompleted;
        }

        /// <summary>
        ///     Schedules a new screen to be loaded.
        /// </summary>
        /// <param name="newScreen"></param>
        /// <param name="switchImmediately"></param>
        /// <param name="delay"></param>
        /// <param name="transitionMode"></param>
        public static void ScheduleScreenChange(Func<QuaverScreen> newScreen, bool switchImmediately = false, int delay = 0, ScreenTransitionMode transitionMode = ScreenTransitionMode.Auto)
        {
            var game = (QuaverGame)GameBase.Game;

            if (game.CurrentScreen != null)
                LastScreen = game.CurrentScreen.Type;

            // This request replaces any screen load that's still in progress
            var version = Interlocked.Increment(ref ScreenChangeVersion);

            Logger.Important($"Scheduled Screen Change", LogType.Runtime);

            if (LastScreen == QuaverScreenType.None || switchImmediately)
            {
                var screen = CreateScreen(newScreen);
                var retainedElements = GetRetainedElements(game.CurrentScreen!, screen);
                Transitioner.SetForegroundElements(GetTransitionForegroundElements(transitionMode, retainedElements));
                ChangeScreen(screen, retainedElements, true);
                return;
            }

            var currentKeys = game.CurrentScreen is IPersistentScreen persistent ? persistent.PersistentElementKeys : Array.Empty<string>();
            var initialForegroundKeys = GetTransitionForegroundElements(transitionMode, currentKeys);
            var deferFadeIn = transitionMode == ScreenTransitionMode.CapturedBackdrop ||
                              QuaverScreenFactory.ShouldDeferFadeInForPendingImport();

            ScreenLoadTask.Run(new ScreenChangeRequest(newScreen, transitionMode, version, initialForegroundKeys, deferFadeIn), delay);
        }

        // Views cache dimensions in their constructors. Start with the legacy layout for direct
        // constructors (including EditScreen) and fallbacks. The factory opts V2 screens in.
        private static QuaverScreen CreateScreen(Func<QuaverScreen> factory) =>
            WindowManager.WithVirtualScreenSize(QuaverWindowManager.GetBaseVirtualScreenSize(), factory);

        /// <summary>
        ///     Loads the new screen in a task.
        /// </summary>
        /// <param name="request"></param>
        /// <param name="token"></param>
        /// <returns></returns>
        private static QuaverScreen LoadScreen(ScreenChangeRequest request, CancellationToken token)
        {
            var fadeStarted = false;
            var waitStarted = 0L;

            if (!request.DeferFadeIn)
            {
                Transitioner.FadeIn(request.ForegroundKeys);
                waitStarted = Environment.TickCount64;
                fadeStarted = true;
            }

            // Build the next screen while the current one fades out instead of waiting at a fully
            // black screen before starting the potentially expensive screen construction.
            var screen = CreateScreen(request.NewScreen);

            if (token.IsCancellationRequested)
            {
                // A newer screen change came in while this was still loading. Destroy the screen we
                // just built so it doesn't leak input scopes or event subscriptions.
                Logger.Important(
                    $"Screen `{screen.Type}` (version: {request.Version}) was cancelled mid-load, destroying it.",
                    LogType.Runtime);
                var game = (QuaverGame)GameBase.Game;
                game.ScheduleRenderTargetDraw(() => screen.Destroy());
                token.ThrowIfCancellationRequested();
            }

            var skipFadeIn = screen is ICapturedBackdropScreen { SkipFadeInTransition: true };

            // The screen can only be swapped once the transitioner fully covers the current screen,
            // unless the incoming screen renders directly over a captured backdrop of the outgoing screen.
            if (!skipFadeIn)
            {
                if (!fadeStarted)
                {
                    var game = (QuaverGame)GameBase.Game;
                    var retainedElements = GetRetainedElements(game.CurrentScreen!, screen);
                    var foregroundElements = GetTransitionForegroundElements(request.TransitionMode, retainedElements);
                    Transitioner.FadeIn(foregroundElements);
                    waitStarted = Environment.TickCount64;
                }

                while (Transitioner.IsAnimating &&
                       Environment.TickCount64 - waitStarted < TransitionWaitTimeout)
                    Thread.Sleep(16);

                if (Transitioner.IsAnimating)
                    Logger.Warning("Screen transition fade-in timed out; forcing the screen switch and recovery fade.",
                        LogType.Runtime);

                if (token.IsCancellationRequested)
                {
                    Logger.Important(
                        $"Screen `{screen.Type}` (version: {request.Version}) was cancelled during fade-in, destroying it.",
                        LogType.Runtime);
                    var game = (QuaverGame)GameBase.Game;
                    game.ScheduleRenderTargetDraw(() => screen.Destroy());
                    token.ThrowIfCancellationRequested();
                }
            }
            else if (fadeStarted)
            {
                Transitioner.Clear();
            }

            Logger.Important($"Screen `{screen.Type}` (version: {request.Version}) has been loaded proceeding to switch.", LogType.Runtime);
            return screen;
        }

        /// <summary>
        ///     Called when the screen has finished loading.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="screen"></param>
        private static void OnCompleted(object? sender, TaskCompleteEventArgs<ScreenChangeRequest, QuaverScreen> e)
        {
            var game = (QuaverGame)GameBase.Game;

            // A newer screen change came in while this one was still loading. Throw this screen away instead of showing it
            if (Interlocked.Read(ref ScreenChangeVersion) != e.Input.Version)
            {
                Logger.Important(
                    $"Discarding loaded screen `{e.Result.Type}` (version: {e.Input.Version}) - superseded by version {Interlocked.Read(ref ScreenChangeVersion)} before fade.",
                    LogType.Runtime);
                game.ScheduleRenderTargetDraw(() => e.Result.Destroy());
                return;
            }

            var retainedElements = GetRetainedElements(game.CurrentScreen, e.Result);
            var skipFadeIn = e.Result is ICapturedBackdropScreen { SkipFadeInTransition: true };
            if (!skipFadeIn)
            {
                var foregroundElements = GetTransitionForegroundElements(e.Input.TransitionMode, retainedElements);

                // Replace elements
                Transitioner.SetForegroundElements(foregroundElements);
            }

            // Run this on the next game loop on the main thread.
            game.ScheduleRenderTargetDraw(() =>
            {
                if (Interlocked.Read(ref ScreenChangeVersion) != e.Input.Version)
                {
                    Logger.Important(
                        $"Discarding faded-in screen `{e.Result.Type}` (version: {e.Input.Version}) - superseded by version {Interlocked.Read(ref ScreenChangeVersion)} after fade.",
                        LogType.Runtime);
                    e.Result.Destroy();
                    return;
                }

                ChangeScreen(e.Result, retainedElements, false);
            });
        }

        private static IReadOnlyCollection<string> GetRetainedElements(QuaverScreen currentScreen,
            QuaverScreen nextScreen)
        {
            if (currentScreen is IPersistentScreen currentPersistent &&
                nextScreen is IPersistentScreen nextPersistent)
                return currentPersistent.PersistentElementKeys
                    .Intersect(nextPersistent.PersistentElementKeys, StringComparer.Ordinal)
                    .ToArray();

            return Array.Empty<string>();
        }

        private static IReadOnlyCollection<string> GetTransitionForegroundElements(
            ScreenTransitionMode transitionMode, IReadOnlyCollection<string> retainedElements) =>
            transitionMode == ScreenTransitionMode.FullScreen
                ? Array.Empty<string>()
                : retainedElements;

        private static void ChangeScreen(QuaverScreen screen, IReadOnlyCollection<string> retainedElements,
            bool switchImmediately)
        {
            var game = (QuaverGame)GameBase.Game;
            var skipFadeIn = screen is ICapturedBackdropScreen { SkipFadeInTransition: true };
            try
            {
                if (screen is ICapturedBackdropScreen backdropScreen)
                {
                    var backdrop = CaptureScreenBackdrop(game, game.CurrentScreen);
                    if (backdrop != null)
                        backdropScreen.SetCapturedBackdrop(backdrop);
                }

                ScreenManager.ChangeScreen(screen, retainedElements, switchImmediately);
                game.CurrentScreen = screen;
                game.RefreshFpsCounterVisibility();

                // Update client status on the server.
                var status = screen.GetClientStatus();

                if (status != null)
                    OnlineManager.Client?.UpdateClientStatus(status);

                OtherGameMapDatabaseCache.RunThread();

                Logger.Important($"Screen has been switched to type: `{screen.Type}`", LogType.Runtime);
            }
            finally
            {
                // The screen is fully covered at this point, so starting the fade immediately
                // still preserves the black transition frame. Keeping this in the finally block
                // prevents an exception or a lost follow-up draw callback from orphaning blackness.
                if (skipFadeIn)
                    Transitioner.Clear();
                else
                    Transitioner.FadeOut();

                Button.IsGloballyClickable = true;
            }
        }

        private static RenderTarget2D CaptureScreenBackdrop(QuaverGame game, QuaverScreen outgoingScreen)
        {
            if (outgoingScreen?.View == null ||
                outgoingScreen.Type == QuaverScreenType.None ||
                outgoingScreen.Type == QuaverScreenType.Initialization ||
                outgoingScreen.Type == QuaverScreenType.Importing)
                return null!;

            var device = game.GraphicsDevice;
            if (device == null || device.IsDisposed)
                return null!;

            var width = Math.Max(1, device.PresentationParameters.BackBufferWidth);
            var height = Math.Max(1, device.PresentationParameters.BackBufferHeight);

            var previousTargets = device.GetRenderTargets();
            var previousViewport = device.Viewport;
            var previousScissor = device.ScissorRectangle;
            RenderTarget2D target = null!;

            try
            {
                if (outgoingScreen is V2.Selection.SelectionScreen selectionScreen)
                    selectionScreen.PrepareForBackdropCapture();

                target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color,
                    DepthFormat.Depth24Stencil8);

                game.TryEndBatch();
                device.SetRenderTarget(target);
                device.Viewport = new Viewport(0, 0, width, height);
                device.ScissorRectangle = new Rectangle(0, 0, width, height);

                outgoingScreen.Draw(new GameTime());
                game.TryEndBatch();
                return target;
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to capture previous screen backdrop: {e.Message}", LogType.Runtime);
                target?.Dispose();
                return null!;
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
                device.Viewport = previousViewport;
                device.ScissorRectangle = previousScissor;
            }
        }

        private sealed class ScreenChangeRequest
        {
            public Func<QuaverScreen> NewScreen { get; }

            public ScreenTransitionMode TransitionMode { get; }

            public long Version { get; }

            public IReadOnlyCollection<string> ForegroundKeys { get; }

            public bool DeferFadeIn { get; }

            public ScreenChangeRequest(Func<QuaverScreen> newScreen, ScreenTransitionMode transitionMode, long version,
                IReadOnlyCollection<string> foregroundKeys, bool deferFadeIn)
            {
                NewScreen = newScreen;
                TransitionMode = transitionMode;
                Version = version;
                ForegroundKeys = foregroundKeys;
                DeferFadeIn = deferFadeIn;
            }
        }
    }
}
