using System.Collections.Generic;
using System.Linq;
using Quaver.API.Enums;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.V2.Downloading.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal sealed partial class DownloadingScreenView
    {
        internal static List<DownloadableMapset> PreviewMapsets { get; } = new()
        {
            new DownloadableMapset
            {
                Id = -1, Title = "Preview", Artist = "Artist", CreatorUsername = "Creator",
                Maps = new List<DownloadableMap>
                {
                    new() { Id = -1, GameMode = GameMode.Keys4, DifficultyName = "Normal", DifficultyRating = 8, Bpm = 160, Length = 120000 },
                    new() { Id = -2, GameMode = GameMode.Keys4, DifficultyName = "Hard", DifficultyRating = 16, Bpm = 160, Length = 120000 }
                }
            }
        };

        public void OnSkinEditorTargetSelected(string? targetId)
        {
            MapsetList.PreviewStatus(targetId == "download-status");
        }

        private IEnumerable<SkinEditorTarget> GetListTargets()
        {
            const string list = "Screens.Downloading.MapsetList.";
            const string row = "Screens.Downloading.MapsetRow.";
            var rows = new SkinEditorRows<DownloadingMapsetRow>("download-mapsets",
                () => (MapsetList.IsHovered() ? MapsetList.Pool.OfType<DownloadingMapsetRow>()
                    .FirstOrDefault(item => item.Visible && item.IsHovered()) : null)!,
                () => MapsetList.Pool.OfType<DownloadingMapsetRow>().FirstOrDefault(item =>
                    item.Visible && item.ScreenRectangle.Intersects(MapsetList.ScreenRectangle))!);

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("download-mapsets", LocalizationManager.Get("Screen_Download_Mapsets")),
                new("download-scrollbar", "Scrollbar", new[] { list + "ScrollbarColor", list + "ScrollbarTrackColor" },
                    MapsetList.Scrollbar, MapsetList.ScrollbarBackground) { ParentId = "download-mapsets" },
                new("download-status", "Search status", new[] { list + "StatusTextColor", list + "DisabledButtonColor" },
                    MapsetList.StatusButton) { ParentId = "download-mapsets" },
                rows.Part("download-row", "Mapset row", item => item,
                    row + "Background", row + "NormalGradient", row + "HoveredGradient", row + "SelectedGradient",
                    row + "LeftBorderColor", row + "SelectedLeftBorderColor", list + "OwnedOverlayColor", list + "ProgressColor"),
                rows.Part("download-title", "Title", item => item.Title, row + "TextColor"),
                rows.Part("download-artist", "Artist", item => item.Artist, row + "SecondaryTextColor"),
                rows.Part("download-creator", "Creator", item => item.Creator, row + "CreatorTextColor"),
                rows.Part("download-pill-mode", "Mode pill", item => item.ModePill,
                    row + "FourKeysPill", row + "SevenKeysPill", row + "MixedKeysPill", row + "PillTextColor"),
                rows.Part("download-pill-status", "Ranked status pill", item => item.StatusPill,
                    row + "RankedPill", row + "UnrankedPill", row + "UnsubmittedPill", row + "PillTextColor"),
                rows.Part("download-pill-count", "Map count pill", item => item.CountPill,
                    row + "CountPill", row + "PillTextColor", row + "DifficultyStatColor"),
                rows.Part("download-pill-difficulty", "Difficulty range pill", item => item.DifficultyPill,
                    row + "DifficultyPill", row + "PillTextColor", row + "DifficultyStatColor"),
                rows.Part("download-pill-longnote", "Long notes pill", item => item.LongNotePill,
                    row + "LongNotePill", row + "PillTextColor", row + "DifficultyStatColor"),
                rows.Part("download-pill-duration", "Length pill", item => item.DurationPill,
                    row + "LengthPill", row + "PillTextColor", row + "DifficultyStatColor"),
                rows.Part("download-pill-bpm", "BPM pill", item => item.BpmPill,
                    row + "BpmPill", row + "PillTextColor", row + "DifficultyStatColor")
            };
        }
    }
}
