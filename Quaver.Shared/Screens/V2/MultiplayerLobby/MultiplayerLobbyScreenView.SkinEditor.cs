using System.Collections.Generic;
using System.Linq;
using Quaver.API.Enums;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Screens.V2.MultiplayerLobby.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby
{
    internal sealed partial class MultiplayerLobbyScreenView
    {
        internal static List<MultiplayerGame> PreviewGames { get; } = new()
        {
            new MultiplayerGame
            {
                Id = "__preview-1",
                GameId = -1,
                Name = "Preview Lobby",
                Map = "Artist - Title [Hard]",
                GameMode = (byte) GameMode.Keys4,
                Ruleset = MultiplayerGameRuleset.Free_For_All,
                DifficultyRating = 15.42,
                MaxPlayers = 16,
                PlayerIds = new List<int> { 1, 2, 3, 4 },
                InProgress = true,
                HasPassword = true,
                FreeModType = MultiplayerFreeModType.Regular | MultiplayerFreeModType.Rate,
                HostRotation = true,
                EnablePreview = true,
                MaximumSongLength = 300,
                MinimumDifficultyRating = 0,
                MaximumDifficultyRating = 9999,
                MinimumLongNotePercentage = 0,
                MaximumLongNotePercentage = 100
            },
            new MultiplayerGame
            {
                Id = "__preview-2",
                GameId = -2,
                Name = "7K Chill Room",
                Map = "Artist - Another Song [Insane]",
                GameMode = (byte) GameMode.Keys7,
                Ruleset = MultiplayerGameRuleset.Team,
                DifficultyRating = 22.10,
                MaxPlayers = 8,
                PlayerIds = new List<int> { 1, 2 },
                InProgress = false,
                HasPassword = false,
                IsAutoHost = true,
                MaximumSongLength = 999999999,
                MinimumDifficultyRating = 0,
                MaximumDifficultyRating = 9999,
                MinimumLongNotePercentage = 0,
                MaximumLongNotePercentage = 100
            }
        };

        public void OnSkinEditorTargetSelected(string? targetId)
        {
            SelectedEditorTargetId = targetId!;
            ApplyEditorTargetPreviewState();
        }

        private void ApplyEditorTargetPreviewState()
        {
            GameList?.PreviewEmptyState(SelectedEditorTargetId == "lobby-list-status");
            MatchInfoPanel?.PreviewEmptyState(SelectedEditorTargetId == "lobby-match-empty");
            RefreshCustomElementPlacements();
        }

        private IEnumerable<SkinEditorTarget> GetListTargets()
        {
            const string list = "Screens.MultiplayerLobby.GameList.";
            const string row = "Screens.MultiplayerLobby.GameRow.";

            MultiplayerGameRow HoveredRow() => (GameList.IsHovered()
                ? GameList.Pool.OfType<MultiplayerGameRow>().FirstOrDefault(item => item.Visible && item.IsHovered())
                : null)!;

            MultiplayerGameRow VisibleRow() => GameList.Pool.OfType<MultiplayerGameRow>()
                .FirstOrDefault(item => item.Visible && item.ScreenRectangle.Intersects(GameList.ScreenRectangle))!;

            var rows = new SkinEditorRows<MultiplayerGameRow>("lobby-games", HoveredRow, VisibleRow);

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("lobby-games", LocalizationManager.Get("SkinEditor_Component_GameList")),
                new("lobby-list-scrollbar", "Scrollbar",
                    new[] { list + "ScrollbarColor", list + "ScrollbarTrackColor" },
                    GameList.Scrollbar, GameList.ScrollbarBackground)
                {
                    ParentId = "lobby-games"
                },
                new("lobby-list-status", "Empty list text", list + "StatusTextColor", GameList.EmptyText)
                {
                    ParentId = "lobby-games"
                },
                rows.Part("lobby-row", "Game row", item => item,
                    row + "Background", row + "NormalGradient", row + "HoveredGradient", row + "SelectedGradient",
                    row + "LeftBorderColor", row + "SelectedLeftBorderColor"),
                rows.Part("lobby-row-title", "Room name", item => item.Title, row + "TextColor"),
                rows.Part("lobby-row-map", "Map name", item => item.MapName, row + "SecondaryTextColor"),
                new("lobby-row-inprogress", "In progress pill", new[] { row + "InProgressPill", row + "PillTextColor" })
                {
                    ParentId = "lobby-games",
                    PreviewHitTest = () => (HoveredRow() is MultiplayerGameRow hovered && hovered.HasInProgressPill ? hovered.InProgressPill : null)!,
                    SelectedSurface = () => (GameList.Pool.OfType<MultiplayerGameRow>()
                        .FirstOrDefault(item => item.Visible && item.HasInProgressPill && item.ScreenRectangle.Intersects(GameList.ScreenRectangle))?.InProgressPill
                        ?? VisibleRow()?.InProgressPill)!
                },
                rows.Part("lobby-row-mode", "Mode pill", item => item.ModePill,
                    row + "FourKeysPill", row + "SevenKeysPill", row + "MixedKeysPill", row + "PillTextColor"),
                rows.Part("lobby-row-ruleset", "Ruleset pill", item => item.RulesetPill,
                    row + "RulesetPill", row + "PillTextColor"),
                new("lobby-row-lock", "Locked pill", new[] { row + "LockPill", row + "PillTextColor" })
                {
                    ParentId = "lobby-games",
                    PreviewHitTest = () => (HoveredRow() is MultiplayerGameRow hovered && hovered.HasLockPill ? hovered.LockPill : null)!,
                    SelectedSurface = () => (GameList.Pool.OfType<MultiplayerGameRow>()
                        .FirstOrDefault(item => item.Visible && item.HasLockPill && item.ScreenRectangle.Intersects(GameList.ScreenRectangle))?.LockPill
                        ?? VisibleRow()?.LockPill)!
                },
                rows.Part("lobby-row-difficulty", "Difficulty pill", item => item.DifficultyPill,
                    row + "DifficultyPill"),
                rows.Part("lobby-row-players", "Players pill", item => item.PlayersPill,
                    row + "PlayersPill", row + "PillTextColor", row + "DifficultyStatColor")
            };
        }
    }
}
