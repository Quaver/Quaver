using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.MultiplayerLobby.UI.Dialogs;
using Quaver.Shared.Screens.V2.UI;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Form;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     V2 modal dialog prompting for a lobby password before joining or spectating.
    /// </summary>
    internal sealed class JoinPasswordGameV2Dialog : ModalDialog
    {
        private MultiplayerGame Game { get; }
        private bool IsSpectating { get; }
        private Textbox PasswordTextbox { get; }

        internal JoinPasswordGameV2Dialog(MultiplayerGame game, bool spectating = false, string initialText = "")
            : base(MultiplayerLobbyLocalization.Get("EnterGamePasswordTitle"),
                MultiplayerLobbyLocalization.Get("EnterGamePasswordMessage"))
        {
            Game = game;
            IsSpectating = spectating;

            PasswordTextbox = AddTextInput(
                MultiplayerLobbyLocalization.Get("Password"),
                initialText,
                MultiplayerLobbyLocalization.Get("EnterPasswordPlaceholder"),
                50,
                initiallyFocused: true,
                onSubmit: SubmitPassword);

            AddButton(MultiplayerLobbyLocalization.Get("JoinGame"), V2ModalButtonStyle.Confirm,
                modal => SubmitPassword(PasswordTextbox.RawText));
            AddButton(MultiplayerLobbyLocalization.Get("Cancel"), V2ModalButtonStyle.Cancel,
                modal => modal.Close());

            UseCurrentMapBanner();
        }

        private void SubmitPassword(string password)
        {
            Close();
            DialogManager.Show(new JoinGameDialog(Game, password ?? string.Empty, false, IsSpectating));
        }
    }
}
