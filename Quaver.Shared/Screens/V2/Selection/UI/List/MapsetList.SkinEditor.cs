using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    internal sealed partial class MapsetList
    {
        internal IReadOnlyList<SkinEditorTarget> GetSkinEditorTargets(Action revealMapsets, Action<bool> useSingleRows)
        {
            void Reveal(bool single, bool difficulty)
            {
                useSingleRows(single);
                if (UsesSingleDifficultyRows == single)
                    RevealEditorRow(difficulty);
            }

            var mapsets = new SkinEditorRows<MapsetRow>("Mapset List/Mapset Row",
                () => UsesSingleDifficultyRows ? null! : GetEditorRow<MapsetRow>(true),
                () => UsesSingleDifficultyRows ? null! : GetEditorRow<MapsetRow>(false),
                () => Reveal(false, false));
            var difficulties = new SkinEditorRows<DifficultyRow>("Mapset List/Difficulty Row",
                () => GetEditorRow<DifficultyRow>(true), () => GetEditorRow<DifficultyRow>(false),
                () => Reveal(false, true));
            var singles = new SkinEditorRows<MapsetRow>("Mapset List/Single Difficulty Row",
                () => UsesSingleDifficultyRows ? GetEditorRow<MapsetRow>(true) : null!,
                () => UsesSingleDifficultyRows ? GetEditorRow<MapsetRow>(false) : null!,
                () => Reveal(true, false));

            return new SkinEditorTarget[]
            {
                SkinEditorTarget.Group("Mapset List", "Mapset List", reveal: revealMapsets),
                SkinEditorTarget.Group("Mapset List/Mapset Row", "Mapset Row", "Mapset List"),
                SkinEditorTarget.Group("Mapset List/Difficulty Row", "Difficulty Row", "Mapset List"),
                SkinEditorTarget.Group("Mapset List/Single Difficulty Row", "Single Difficulty Row", "Mapset List"),
                new("selection-mapset-list", "Mapset List", "Screens.Selection.List.ShowBanners", this) { ParentId = "Mapset List" },
                new("selection-mapset-scrollbar", "Mapset Scrollbar", new[]
                {
                    "Screens.Selection.List.ScrollbarColor",
                    "Screens.Selection.List.ScrollbarTrackColor"
                }, Scrollbar, ScrollbarBackground) { ParentId = "Mapset List" },
                mapsets.Part("selection-mapsets", "Mapset Row", row => row,
                    "Screens.Selection.Mapset.Background",
                    "Screens.Selection.Mapset.HoveredBackgroundColor",
                    "Screens.Selection.Mapset.SelectedBackgroundColor",
                    "Screens.Selection.Mapset.DisplayStyle",
                    "Screens.Selection.Mapset.LeftBorderColor",
                    "Screens.Selection.Mapset.SelectedLeftBorderColor",
                    "Screens.Selection.Mapset.NormalGradient",
                    "Screens.Selection.Mapset.HoveredGradient",
                    "Screens.Selection.Mapset.SelectedGradient"),
                mapsets.Part("selection-mapset-title", "Mapset Title", row => row.TitleEditorSurface,
                    "Screens.Selection.Mapset.TextColor"),
                mapsets.Part("selection-mapset-artist", "Mapset Artist", row => row.ArtistEditorSurface,
                    "Screens.Selection.Mapset.SecondaryTextColor"),
                mapsets.Part("selection-mapset-creator", "Mapset Creator", row => row.CreatorEditorSurface,
                    "Screens.Selection.Mapset.CreatorTextColor"),
                mapsets.Part("selection-mapset-mode", "Mapset Mode", row => row.ModePillEditorSurface,
                    "Screens.Selection.Mapset.FourKeysPill",
                    "Screens.Selection.Mapset.SevenKeysPill",
                    "Screens.Selection.Mapset.MixedKeysPill",
                    "Screens.Selection.Mapset.FourSevenKeysPill",
                    "Screens.Selection.Mapset.PillTextColor"),
                mapsets.Part("selection-mapset-status", "Mapset Status", row => row.StatusPillEditorSurface,
                    "Screens.Selection.Mapset.RankedPill",
                    "Screens.Selection.Mapset.UnrankedPill",
                    "Screens.Selection.Mapset.UnsubmittedPill",
                    "Screens.Selection.Mapset.VariousPill",
                    "Screens.Selection.Mapset.OsuPill",
                    "Screens.Selection.Mapset.EtternaPill",
                    "Screens.Selection.Mapset.PillTextColor"),
                mapsets.Part("selection-mapset-length", "Length Pill", row => row.BannerDurationEditorSurface,
                    "Screens.Selection.Mapset.LengthPill",
                    "Screens.Selection.Mapset.DifficultyStatColor"),
                mapsets.Part("selection-mapset-bpm", "BPM Pill", row => row.BannerBpmEditorSurface,
                    "Screens.Selection.Mapset.BpmPill",
                    "Screens.Selection.Mapset.DifficultyStatColor"),
                mapsets.Part("selection-mapset-banner", "Mapset Banner", row => row.PartialBannerEditorSurface,
                    "Screens.Selection.List.ShowBanners",
                    "Screens.Selection.Mapset.DisplayStyle"),
                difficulties.Part("selection-difficulty", "Difficulty Row", row => row,
                    "Screens.Selection.Difficulty.Background",
                    "Screens.Selection.Difficulty.HoveredBackgroundColor",
                    "Screens.Selection.Difficulty.SelectedBackgroundColor",
                    "Screens.Selection.List.ExpandedMapsetBackgroundColor"),
                difficulties.Part("selection-difficulty-title", "Difficulty Title", row => row.TitleEditorSurface,
                    "Screens.Selection.Difficulty.TextColor"),
                difficulties.Part("selection-difficulty-pill", "Difficulty Pill", row => row.DifficultyPillEditorSurface,
                    "Screens.Selection.Difficulty.DifficultyPill"),
                difficulties.Part("selection-difficulty-stats", "Difficulty Stats", row => row.StatsEditorSurface,
                    "Screens.Selection.Difficulty.DifficultyStatColor"),
                singles.Part("selection-single-difficulty", "Map Row", row => row,
                    "Screens.Selection.SingleDifficulty.Background",
                    "Screens.Selection.SingleDifficulty.LeftBorderColor",
                    "Screens.Selection.SingleDifficulty.SelectedLeftBorderColor",
                    "Screens.Selection.SingleDifficulty.NormalGradient",
                    "Screens.Selection.SingleDifficulty.HoveredGradient",
                    "Screens.Selection.SingleDifficulty.SelectedGradient"),
                singles.Part("selection-single-title", "Map Title", row => row.TitleEditorSurface,
                    "Screens.Selection.SingleDifficulty.TextColor"),
                singles.Part("selection-single-creator", "Map Creator", row => row.CreatorEditorSurface,
                    "Screens.Selection.SingleDifficulty.CreatorTextColor"),
                singles.Part("selection-single-mode", "Map Mode", row => row.ModePillEditorSurface,
                    "Screens.Selection.Mapset.FourKeysPill",
                    "Screens.Selection.Mapset.SevenKeysPill",
                    "Screens.Selection.Mapset.MixedKeysPill",
                    "Screens.Selection.Mapset.FourSevenKeysPill",
                    "Screens.Selection.SingleDifficulty.PillTextColor"),
                singles.Part("selection-single-status", "Map Status", row => row.StatusPillEditorSurface,
                    "Screens.Selection.Mapset.RankedPill",
                    "Screens.Selection.Mapset.UnrankedPill",
                    "Screens.Selection.Mapset.UnsubmittedPill",
                    "Screens.Selection.Mapset.VariousPill",
                    "Screens.Selection.Mapset.OsuPill",
                    "Screens.Selection.Mapset.EtternaPill",
                    "Screens.Selection.SingleDifficulty.PillTextColor"),
                singles.Part("selection-single-content", "Map Difficulty Background", row => row.SingleDifficultyBackgroundEditorSurface,
                    "Screens.Selection.SingleDifficulty.DifficultyBackground"),
                singles.Part("selection-single-pill", "Map Difficulty Pill", row => row.SingleDifficultyPillEditorSurface,
                    "Screens.Selection.SingleDifficulty.DifficultyPill"),
                singles.Part("selection-single-stats", "Map Difficulty Stats", row => row.SingleDifficultyStatsEditorSurface,
                    "Screens.Selection.SingleDifficulty.DifficultyStatColor",
                    "Screens.Selection.SingleDifficulty.ShowLengthStat",
                    "Screens.Selection.SingleDifficulty.ShowBpmStat",
                    "Screens.Selection.SingleDifficulty.ShowLongNoteStat"),
            };
        }

        private void RevealEditorRow(bool difficulty)
        {
            if (!IsInitialized || Mapsets.Count == 0)
                return;

            if (SelectedMapset == null)
            {
                var first = Mapsets.FirstOrDefault(mapset => mapset.Maps.Count > 0);
                if (first == null)
                    return;
                SetSelectedMap(first.Maps[0], false);
            }

            if (difficulty)
                TryExpandSelectedMapset();

            var index = FindMapsetIndex(SelectedMapset!);
            if (index < 0)
                return;

            var position = difficulty ? GetSelectedScrollPosition() :
                MathHelper.Clamp(Height / 2f - GetItemOffset(index) - MapsetRowHeight / 2f, Math.Min(0, Height - ContentContainer.Height), 0);
            if (Math.Abs(ContentContainer.Y - position) < 1)
                return;
            
            SetScrollImmediately(position);
            RefreshVisibleRows();
        }

        private T GetEditorRow<T>(bool hovered) where T : SelectionListRow
        {
            if (hovered && !IsHovered())
                return null!;

            T first = null!;
            foreach (var row in ActiveRows.OfType<T>())
            {
                if (!row.Visible || row.ScreenRectangle.Bottom <= ScreenRectangle.Top ||
                    row.ScreenRectangle.Top >= ScreenRectangle.Bottom)
                    continue;

                if (hovered ? ((Drawable)row).IsHovered() : IsSelected(row.Item))
                    return row;
                
                first ??= row;
            }
            return hovered ? null! : first;
        }
    }
}
