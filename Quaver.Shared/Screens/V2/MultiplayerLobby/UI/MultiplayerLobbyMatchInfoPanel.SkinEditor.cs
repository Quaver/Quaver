using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.MultiplayerLobby.UI
{
    internal sealed partial class MultiplayerLobbyMatchInfoPanel
    {
        internal IEnumerable<SkinEditorTarget> GetSkinEditorTargets()
        {
            const string info = "Screens.MultiplayerLobby.MatchInfo.";
            var rows = new SkinEditorRows<DetailRow>("lobby-match-content",
                () => (DetailsScroll.IsHovered()
                    ? DetailRows.FirstOrDefault(row => row.Visible && row.IsHovered())
                    : null)!,
                () => DetailRows.FirstOrDefault(row =>
                    row.Visible && row.ScreenRectangle.Intersects(DetailsScroll.ScreenRectangle))!);

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("lobby-match-info", LocalizationManager.Get("SkinEditor_Component_MatchInfo")),
                new("lobby-match-header", "Panel header", new[] { info + "Header", info + "TextColor" }, Header)
                {
                    ParentId = "lobby-match-info"
                },
                new("lobby-match-actions", "Action bar", info + "Footer", Footer)
                {
                    ParentId = "lobby-match-info"
                },
                new("lobby-match-join", "Join button", new[] { info + "JoinButton", info + "TextColor" }, JoinButton)
                {
                    ParentId = "lobby-match-actions"
                },
                new("lobby-match-spectate", "Spectate button", new[] { info + "SpectateButton", info + "TextColor" }, SpectateButton)
                {
                    ParentId = "lobby-match-actions"
                },
                new("lobby-match-history", "History button", info + "HistoryButton", HistoryButton)
                {
                    ParentId = "lobby-match-actions"
                },
                new("lobby-match-content", "Panel content", info + "Content", Content)
                {
                    ParentId = "lobby-match-info"
                },
                rows.Part("lobby-match-rows", "Detail rows", row => row,
                    info + "RowBackground", info + "AlternateRowBackground",
                    info + "LabelColor", info + "TextColor", info + "EnabledValueColor"),
                new("lobby-match-scrollbar", "Scrollbar", new[]
                {
                    info + "ScrollbarColor", info + "ScrollbarTrackColor"
                }, DetailsScroll.Scrollbar, DetailsScroll.ScrollbarBackground)
                {
                    ParentId = "lobby-match-content"
                },
                new("lobby-match-empty", "Empty state", info + "LabelColor", EmptyText)
                {
                    ParentId = "lobby-match-content"
                }
            };
        }
    }
}
