using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Helpers;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Discord;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning;
using Wobble;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby
{
    internal sealed class MultiplayerLobbyScreen : SkinV2Screen
    {
        public override QuaverScreenType Type { get; } = QuaverScreenType.Lobby;

        internal MultiplayerLobbyState State { get; } = new MultiplayerLobbyState();

        protected override ISkinV2EditorHost SkinEditorHost => (MultiplayerLobbyScreenView) View;

        public MultiplayerLobbyScreen()
        {
            if (MapManager.Selected.Value == null && MapManager.Mapsets.Count != 0)
                MapManager.SelectMapFromMapset(MapManager.Mapsets.First());

            SetRichPresence();
            View = new MultiplayerLobbyScreenView(this);
        }

        public override void OnFirstUpdate()
        {
            GameBase.Game.GlobalUserInterface.Cursor.Show(1);
            GameBase.Game.GlobalUserInterface.Cursor.Alpha = 1;
            SkinManager.StartWatching();
            ScreenExiting += OnScreenExiting;
            State.Start();
            base.OnFirstUpdate();
        }

        public override void Update(GameTime gameTime)
        {
            if (!Exiting && !IsSkinEditorActive && DialogManager.Dialogs.Count == 0 &&
                !V2DropdownRegistry.HasActiveDropdown && KeyboardManager.IsUniqueKeyPress(Keys.Escape))
                ExitToMainMenu();

            State.Update();
            base.Update(gameTime);
        }

        public override void Destroy()
        {
            ScreenExiting -= OnScreenExiting;
            base.Destroy();
            State.Dispose();
        }

        public override UserClientStatus GetClientStatus() =>
            new UserClientStatus(ClientStatus.InLobby, -1, "", 1, "", 0);

        internal void ExitToMainMenu()
        {
            if (!Exiting && !IsSkinEditorActive)
                Exit(() => QuaverScreenFactory.CreateMainMenu());
        }

        private static void SetRichPresence()
        {
            DiscordHelper.Presence.LargeImageText =
                OnlineManager.GetRichPresenceLargeKeyText(ConfigManager.SelectedGameMode.Value);
            DiscordHelper.Presence.SmallImageKey =
                ModeHelper.ToShortHand(ConfigManager.SelectedGameMode.Value).ToLower();
            DiscordHelper.Presence.SmallImageText =
                ModeHelper.ToLongHand(ConfigManager.SelectedGameMode.Value);

            RichPresenceHelper.UpdateRichPresence("In the menus", "Multiplayer Lobby");
        }

        private void OnScreenExiting(object? sender, ScreenExitingEventArgs args)
        {
            OnlineManager.Client?.LeaveLobby();
            SkinManager.StopWatching();
        }
    }
}
