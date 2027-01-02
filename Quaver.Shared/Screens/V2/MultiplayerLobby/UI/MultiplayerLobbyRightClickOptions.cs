using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     V2 context menu for multiplayer lobby rows (Join, View Match History, Spectate).
    /// </summary>
    internal sealed class MultiplayerLobbyRightClickOptions
    {
        private Container OverlayHost { get; }
        private SkinV2DropdownConfig Style { get; }
        private V2DropdownBase CurrentMenu { get; set; } = null!;

        internal MultiplayerLobbyRightClickOptions(Container overlayHost, SkinV2DropdownConfig sharedDropdownConfig)
        {
            OverlayHost = overlayHost;
            Style = new SkinV2DropdownConfig
            {
                Height = 40,
                ItemHeight = 40,
                HorizontalPadding = 12,
                CornerRadius = sharedDropdownConfig.CornerRadius,
                IconSize = sharedDropdownConfig.IconSize,
                Font = SkinV2FontWeightsConfig.Bold,
                FontSize = SkinV2FontSizesConfig.TextBase,
                TriggerColor = "#161D26FF",
                ItemColor = SkinV2DropdownConfig.DefaultItemColor,
                HoverColor = sharedDropdownConfig.HoverColor,
                SelectedItemColor = sharedDropdownConfig.SelectedItemColor,
                TextColor = sharedDropdownConfig.TextColor,
                SelectedTextColor = sharedDropdownConfig.SelectedTextColor,
                IconColor = sharedDropdownConfig.IconColor
            };
        }

        internal void ShowGame(MultiplayerGame game)
        {
            if (game == null || SkinEditorController.PreviewActive)
                return;

            var options = new List<DropdownEntry<LobbyGameAction>>
            {
                new DropdownOption<LobbyGameAction>(
                    LobbyGameAction.Join,
                    MultiplayerLobbyLocalization.Get("JoinGame"),
                    Color.White),
                new DropdownOption<LobbyGameAction>(
                    LobbyGameAction.ViewMatchHistory,
                    MultiplayerLobbyLocalization.Get("ViewMatchHistory"),
                    ColorHelper.HexToColor("#FFE76B")),
                new DropdownOption<LobbyGameAction>(
                    LobbyGameAction.Spectate,
                    MultiplayerLobbyLocalization.Get("SpectateGame"),
                    ColorHelper.HexToColor("#9B51E0"))
            };

            Dismiss();
            var menu = new ActionMenu(options, Style, OverlayHost, action => PerformAction(game, action))
            {
                Parent = OverlayHost,
                Position = new ScalableVector2(
                    MouseManager.CurrentState.X - OverlayHost.AbsolutePosition.X,
                    MouseManager.CurrentState.Y - OverlayHost.AbsolutePosition.Y),
                MaxVisibleItems = options.Count
            };
            CurrentMenu = menu;
            menu.Open();
        }

        internal void Dismiss()
        {
            CurrentMenu?.Destroy();
            CurrentMenu = null!;
        }

        internal void Dispose() => Dismiss();

        private static void PerformAction(MultiplayerGame game, LobbyGameAction action)
        {
            switch (action)
            {
                case LobbyGameAction.Join:
                    MultiplayerLobbyState.JoinGame(game);
                    break;
                case LobbyGameAction.ViewMatchHistory:
                    MultiplayerLobbyState.ViewMatchHistory(game);
                    break;
                case LobbyGameAction.Spectate:
                    MultiplayerLobbyState.JoinGame(game, spectating: true);
                    break;
            }
        }

        private sealed class ActionMenu : V2Dropdown<LobbyGameAction>
        {
            private Action<LobbyGameAction> Selected { get; }

            internal ActionMenu(IReadOnlyList<DropdownEntry<LobbyGameAction>> options,
                SkinV2DropdownConfig style, Container overlayHost, Action<LobbyGameAction> selected)
                : base(220, options, FontManager.GetWobbleFont(style.Font), style, overlayHost)
            {
                Selected = selected;
                OptionSelected += OnOptionSelected;
            }

            private void OnOptionSelected(object? sender, DropdownOptionEventArgs<LobbyGameAction> args) =>
                Selected(args.Option.Value);

            public override void Destroy()
            {
                OptionSelected -= OnOptionSelected;
                base.Destroy();
            }
        }

        private enum LobbyGameAction
        {
            Join,
            ViewMatchHistory,
            Spectate
        }
    }
}
