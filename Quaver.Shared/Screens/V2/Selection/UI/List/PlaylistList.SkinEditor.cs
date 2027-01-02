using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    internal sealed partial class PlaylistList
    {
        internal void PreviewEmptyState(bool empty)
        {
            ContentContainer.Visible = !empty;
            EmptyState.Visible = empty || AvailableItems.Count == 0;
        }

        internal PlaylistCard GetEditorCardAtPointer() => (IsActive && IsHovered()
            ? Pool?.OfType<PlaylistRow>().FirstOrDefault(row => row.Visible && row.IsHovered())?.EditorCard
            : null)!;

        internal PlaylistCard GetRepresentativeEditorCard() => (IsActive
            ? Pool?.OfType<PlaylistRow>().FirstOrDefault(row => row.Visible &&
                row.ScreenRectangle.Bottom > ScreenRectangle.Top && row.ScreenRectangle.Top < ScreenRectangle.Bottom)?.EditorCard
            : null)!;

        internal IReadOnlyList<SkinEditorTarget> GetSkinEditorTargets(PlaylistCard header, Action revealPlaylists)
        {
            var cards = new SkinEditorRows<PlaylistCard>("Playlist List/Playlist Row",
                () => header.Visible && header.IsHovered() ? header : GetEditorCardAtPointer(),
                () => header.Visible ? header : GetRepresentativeEditorCard());

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("Playlist List", "Playlist List", reveal: revealPlaylists),
                SkinEditorTarget.Group("Playlist List/Playlist Row", "Playlist Row", "Playlist List"),
                cards.Part("selection-playlists", "Playlist Row", row => row.BackgroundEditorSurface,
                    "Screens.Selection.Playlist.Background",
                    "Screens.Selection.Playlist.SelectedBackgroundColor"),
                new("selection-playlist-scrollbar", "Playlist Scrollbar", new[]
                {
                    "Screens.Selection.Playlist.ScrollbarColor",
                    "Screens.Selection.Playlist.ScrollbarTrackColor"
                }, Scrollbar, ScrollbarBackground) { ParentId = "Playlist List" },
                new("selection-playlist-empty", "Playlist Empty State", "Screens.Selection.Playlist.EmptyTextColor", EmptyState) { ParentId = "Playlist List" },
                cards.Part("selection-playlist-title", "Playlist Title", row => row.TitleEditorSurface,
                    "Screens.Selection.Playlist.TitleColor"),
                cards.Part("selection-playlist-description", "Playlist Description", row => row.DescriptionEditorSurface,
                    "Screens.Selection.Playlist.DescriptionColor"),
                cards.Part("selection-playlist-creator", "Playlist Creator", row => row.CreatorEditorSurface,
                    "Screens.Selection.Playlist.CreatorColor"),
                cards.Part("selection-playlist-map-count", "Map Count", row => row.MapCountEditorSurface,
                    "Screens.Selection.Playlist.MapCountPill",
                    "Screens.Selection.Playlist.PillTextColor"),
                cards.Part("selection-playlist-difficulty-range", "Difficulty Range", row => row.DifficultyEditorSurface,
                    "Screens.Selection.Playlist.DifficultyPill",
                    "Screens.Selection.Playlist.PillTextColor"),
                cards.Part("selection-playlist-mode", "Playlist Mode", row => row.ModeEditorSurface,
                    "Screens.Selection.Playlist.ModePillColor",
                    "Screens.Selection.Playlist.PillTextColor"),
                cards.Part("selection-playlist-status", "Playlist Status", row => row.StatusEditorSurface,
                    "Screens.Selection.Playlist.RankedStatusPillColor",
                    "Screens.Selection.Playlist.UnrankedStatusPillColor",
                    "Screens.Selection.Playlist.OtherStatusPillColor",
                    "Screens.Selection.Playlist.PillTextColor"),
            };
        }
    }
}
