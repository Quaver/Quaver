using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Online;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.MultiplayerLobby;
using Quaver.Shared.Screens.MultiplayerLobby.UI.Dialogs;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Form;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Platform;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    /// <summary>
    ///     V2 modal dialog for creating a new custom multiplayer lobby.
    /// </summary>
    internal sealed class CreateMultiplayerGameDialog : ModalDialog
    {
        private Textbox NameTextbox { get; }
        private Textbox PasswordTextbox { get; }
        private Bindable<MultiplayerGameRuleset> SelectedRuleset { get; } =
            new Bindable<MultiplayerGameRuleset>(MultiplayerGameRuleset.Free_For_All);
        private Bindable<int> SelectedMaxPlayers { get; } = new Bindable<int>(16);
        private V2Dropdown<MultiplayerGameRuleset> RulesetDropdown { get; }
        private V2Dropdown<int> MaxPlayersDropdown { get; }
        private Container DropdownOverlay { get; }
        private bool WasDropdownActive { get; set; }
        private bool SuppressEnterThisFrame { get; set; }

        internal CreateMultiplayerGameDialog()
            : base(MultiplayerLobbyLocalization.Get("CreateMultiplayerGameTitle"),
                MultiplayerLobbyLocalization.Get("CreateMultiplayerGameMessage"))
        {
            using var skin = SkinManager.AcquireV2();
            var modalConfig = skin.Config.Shared.Modal;
            var dropdownConfig = CreateDropdownConfig(skin.Config.Shared.Dropdown, modalConfig);
            var font = FontManager.GetWobbleFont(modalConfig.Font);

            DropdownOverlay = new Container
            {
                Parent = Container,
                Size = Container.Size,
                DrawOrder = 1000
            };

            NameTextbox = AddTextInput(
                MultiplayerLobbyLocalization.Get("GameName"),
                string.Empty,
                MultiplayerLobbyLocalization.Get("ChooseGameNamePlaceholder"),
                50,
                initiallyFocused: true);

            PasswordTextbox = AddTextInput(
                MultiplayerLobbyLocalization.Get("Password"),
                string.Empty,
                MultiplayerLobbyLocalization.Get("EnterPasswordPlaceholder"),
                50);

            const float columnGap = 16;
            const float labelGap = 8;
            var columnWidth = (FormWidth - columnGap) / 2f;
            var rowHeight = modalConfig.FieldLabelHeight + labelGap + modalConfig.InputHeight;

            var optionsRow = new FlexContainer
            {
                Size = new ScalableVector2(FormWidth, rowHeight),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.FlexStart,
                ColumnGap = columnGap
            };

            var rulesetEntries = new List<DropdownEntry<MultiplayerGameRuleset>>
            {
                new DropdownOption<MultiplayerGameRuleset>(
                    MultiplayerGameRuleset.Free_For_All,
                    MultiplayerLobbyLocalization.Get("FreeForAll"))
            };
            RulesetDropdown = new V2Dropdown<MultiplayerGameRuleset>(
                columnWidth, SelectedRuleset, rulesetEntries, font, dropdownConfig, DropdownOverlay)
            {
                MaxVisibleItems = rulesetEntries.Count
            };

            var maxPlayerEntries = Enumerable.Range(1, 8)
                .Select(i => (DropdownEntry<int>) new DropdownOption<int>(i * 2, (i * 2).ToString()))
                .ToList();
            MaxPlayersDropdown = new V2Dropdown<int>(
                columnWidth, SelectedMaxPlayers, maxPlayerEntries, font, dropdownConfig, DropdownOverlay)
            {
                MaxVisibleItems = maxPlayerEntries.Count
            };

            var rulesetColumn = CreateOptionColumn(
                MultiplayerLobbyLocalization.Get("Ruleset"), RulesetDropdown, columnWidth, rowHeight, labelGap, modalConfig, font);
            var playersColumn = CreateOptionColumn(
                MultiplayerLobbyLocalization.Get("MaxPlayers"), MaxPlayersDropdown, columnWidth, rowHeight, labelGap, modalConfig, font);

            rulesetColumn.Parent = optionsRow;
            optionsRow.SetItemOptions(rulesetColumn, new FlexItemOptions { Basis = columnWidth, Shrink = 0 });
            playersColumn.Parent = optionsRow;
            optionsRow.SetItemOptions(playersColumn, new FlexItemOptions { Basis = columnWidth, Shrink = 0 });
            optionsRow.RefreshLayout();

            AddContent(optionsRow, rowHeight);

            AddButton(MultiplayerLobbyLocalization.Get("Create"), V2ModalButtonStyle.Confirm, _ => TryCreateGame());
            AddButton(MultiplayerLobbyLocalization.Get("Cancel"), V2ModalButtonStyle.Cancel, modal => modal.Close());

            UseCurrentMapBanner();
        }

        public override void Update(GameTime gameTime)
        {
            SuppressEnterThisFrame = TextInputManager.IsTextCompositionActive ||
                                     TextInputManager.ConsumeTextCompositionCommitPending();

            base.Update(gameTime);
            WasDropdownActive = V2DropdownRegistry.HasActiveDropdown;
            if (DropdownOverlay != null && (DropdownOverlay.Width != Container.Width || DropdownOverlay.Height != Container.Height))
                DropdownOverlay.Size = Container.Size;
        }

        public override void HandleInput(GameTime gameTime)
        {
            if (V2DropdownRegistry.HasActiveDropdown || WasDropdownActive)
                return;

            if (!SuppressEnterThisFrame && KeyboardManager.IsUniqueKeyPress(Keys.Enter))
            {
                TryCreateGame();
                return;
            }

            if (KeyboardManager.IsUniqueKeyPress(Keys.Tab))
            {
                var focusPassword = NameTextbox.Focused && !KeyboardManager.IsShiftDown();
                NameTextbox.Focused = !focusPassword;
                PasswordTextbox.Focused = focusPassword;
                (focusPassword ? PasswordTextbox : NameTextbox).ReadjustCursor();
                return;
            }

            base.HandleInput(gameTime);
        }

        public override void Destroy()
        {
            RulesetDropdown?.CloseImmediatelyFromRegistry();
            MaxPlayersDropdown?.CloseImmediatelyFromRegistry();
            SelectedRuleset.Dispose();
            SelectedMaxPlayers.Dispose();
            base.Destroy();
        }

        private void TryCreateGame()
        {
            if (IsClosing)
                return;

            var name = NameTextbox.RawText?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                NameTextbox.Focused = true;
                PasswordTextbox.Focused = false;
                NameTextbox.ReadjustCursor();
                NotificationManager.Show(NotificationLevel.Warning,
                    MultiplayerLobbyLocalization.Get("PasswordRequired"));
                return;
            }

            var selectedMap = MapManager.Selected.Value;
            if (selectedMap == null)
            {
                NotificationManager.Show(NotificationLevel.Warning,
                    MultiplayerLobbyLocalization.Get("CannotCreateGameWithoutMap"));
                return;
            }

            var password = PasswordTextbox.RawText ?? string.Empty;
            var maxPlayers = SelectedMaxPlayers.Value;
            var ruleset = SelectedRuleset.Value;

            Close();
            DialogManager.Show(new JoinGameDialog(null!, null!, true));

            ThreadScheduler.Run(() =>
            {
                var map = selectedMap.ToString();
                var mapId = selectedMap.MapId;
                var mapsetId = selectedMap.MapSetId;
                var mode = (byte) selectedMap.Mode;
                var difficultyRating = selectedMap.DifficultyFromMods(ModManager.Mods);
                var md5 = selectedMap.Md5Checksum;
                var difficultyRatings = selectedMap.GetDifficultyRatings();
                var judgementCount = selectedMap.GetJudgementCount();
                var alternativeMd5 = selectedMap.GetAlternativeMd5();

                var game = MultiplayerGame.CreateCustom(MultiplayerGameType.Friendly, name, password, maxPlayers, map,
                    mapId, mapsetId, ruleset, false, true, mode, difficultyRating, md5, difficultyRatings,
                    judgementCount, alternativeMd5);

                OnlineManager.Client?.CreateMultiplayerGame(game);
            });
        }

        private static FlexContainer CreateOptionColumn(string label, Drawable control, float width, float height,
            float gap, SkinV2ModalConfig modalConfig, WobbleFontStore font)
        {
            var column = new FlexContainer
            {
                Size = new ScalableVector2(width, height),
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.FlexStart,
                RowGap = gap
            };

            var labelText = new SpriteTextPlus(font, label, modalConfig.ControlFontSize)
            {
                Alignment = Alignment.MidCenter,
                Tint = SkinV2Color.Parse(modalConfig.TextColor)
            };
            var labelWidth = labelText.Width + modalConfig.FieldLabelHorizontalPadding;
            var labelBackground = new Sprite
            {
                Parent = column,
                Size = new ScalableVector2(labelWidth, modalConfig.FieldLabelHeight),
                Image = RoundedRectTextureCache.Get(labelWidth, modalConfig.FieldLabelHeight, modalConfig.CornerRadius),
                Tint = SkinV2Color.Parse(modalConfig.TitleColor)
            };
            labelText.Parent = labelBackground;
            column.SetItemOptions(labelBackground, new FlexItemOptions { Basis = modalConfig.FieldLabelHeight, Shrink = 0 });

            control.Parent = column;
            column.SetItemOptions(control, new FlexItemOptions { Basis = modalConfig.InputHeight, Shrink = 0 });
            column.RefreshLayout();
            return column;
        }

        private static SkinV2DropdownConfig CreateDropdownConfig(SkinV2DropdownConfig shared, SkinV2ModalConfig modal) =>
            new SkinV2DropdownConfig
            {
                Height = modal.InputHeight,
                ItemHeight = modal.InputHeight,
                HorizontalPadding = 12,
                MenuGap = shared.MenuGap,
                ItemSpacing = shared.ItemSpacing,
                CornerRadius = shared.CornerRadius,
                IconSize = shared.IconSize,
                ChevronWidth = shared.ChevronWidth,
                ChevronHeight = shared.ChevronHeight,
                DividerInset = shared.DividerInset,
                DividerThickness = shared.DividerThickness,
                DefaultMaxVisibleItems = shared.DefaultMaxVisibleItems,
                ScrollbarWidth = shared.ScrollbarWidth,
                AnimationDurationMilliseconds = shared.AnimationDurationMilliseconds,
                Font = modal.Font,
                FontSize = modal.ControlFontSize,
                TriggerColor = modal.InputColor,
                ItemColor = SkinV2DropdownConfig.DefaultItemColor,
                HoverColor = shared.HoverColor,
                SelectedItemColor = shared.SelectedItemColor,
                TextColor = modal.TextColor,
                SelectedTextColor = modal.TextColor,
                IconColor = modal.TextColor,
                DividerColor = shared.DividerColor,
                ScrollbarColor = shared.ScrollbarColor,
                ScrollbarTrackColor = shared.ScrollbarTrackColor
            };
    }
}
