using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Screens;
using Quaver.Shared.Screens.Downloading;
using Quaver.Shared.Screens.Main;
using Quaver.Shared.Screens.Multi;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.Music;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Screens.Theater;
using Quaver.Shared.Screens.V2;
using Wobble;
using Wobble.Window;

namespace Quaver.Shared.Window
{
    public static class QuaverWindowManager
    {
        public static AspectRatio Ratio
        {
            get
            {
                var graphics = GameBase.Game.Graphics;

                var ratio = (float)graphics.PreferredBackBufferWidth / graphics.PreferredBackBufferHeight;

                var widescreen = Math.Abs(ratio - 16 / 9f);
                var ultrawide = Math.Abs(ratio - 21 / 9f);
                var sixteenBy10 = Math.Abs(ratio - 16 / 10f);
                var standard = Math.Abs(ratio - 4 / 3f);

                var vals = new List<float>()
                {
                    widescreen,
                    ultrawide,
                    sixteenBy10,
                    standard
                };

                var closestRatio = vals.Min();

                // ReSharper disable twice CompareOfFloatsByEqualityOperator
                if (closestRatio == widescreen)
                    return AspectRatio.Widescreen;
                if (closestRatio == ultrawide)
                    return AspectRatio.Ultrawide;
                if (closestRatio == sixteenBy10)
                    return AspectRatio.SixteenByTen;
                if (closestRatio == standard)
                    return AspectRatio.Standard;

                return AspectRatio.Standard;
            }
        }

        public static bool CanChangeResolutionOnScene
        {
            get
            {
                var game = GameBase.Game as QuaverGame;

                if (game?.CurrentScreen == null)
                    return true;

                switch (game.CurrentScreen.Type)
                {
                    case QuaverScreenType.Menu:
                    case QuaverScreenType.Select:
                    case QuaverScreenType.Download:
                    case QuaverScreenType.Lobby:
                    case QuaverScreenType.Multiplayer:
                    case QuaverScreenType.Music:
                    case QuaverScreenType.Theatre:
                        return true;
                }

                return false;
            }
        }

        internal static bool UsesV2UiScale(QuaverScreen screen) => screen is SkinV2Screen;

        internal static Vector2 GetBaseVirtualScreenSize()
        {
            var width = ConfigManager.WindowWidth.Value;
            var height = ConfigManager.WindowHeight.Value;
            var ratio = height > 0 ? (float)width / height : 16 / 9f;

            return ratio >= 16 / 9f
                ? new Vector2(WindowManager.BaseResolution.Y * ratio, WindowManager.BaseResolution.Y)
                : new Vector2(WindowManager.BaseResolution.X, WindowManager.BaseResolution.X / ratio);
        }

        internal static float GetUiScaleForScreen(QuaverScreen screen) =>
            UsesV2UiScale(screen)
                ? MathHelper.Clamp(ConfigManager.V2UiScalePercentage.Value / 100f, 0.5f, 1.4f)
                : 1f;

        internal static void ApplyVirtualScreenSize(QuaverScreen screen, bool force = false)
        {
            var targetSize = GetBaseVirtualScreenSize() / GetUiScaleForScreen(screen);

            if (!force &&
                Math.Abs(WindowManager.VirtualScreen.X - targetSize.X) <= 0.01f &&
                Math.Abs(WindowManager.VirtualScreen.Y - targetSize.Y) <= 0.01f)
                return;

            WindowManager.ChangeVirtualScreenSize(targetSize);
            WindowManager.Update();
        }
    }
}