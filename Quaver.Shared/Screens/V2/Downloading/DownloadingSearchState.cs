using System;
using Quaver.Shared.Config;
using Wobble.Bindables;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal enum DownloadSearchTab
    {
        Mapsets,
        Playlists
    }

    internal enum DownloadSearchRankedStatus
    {
        All,
        Unranked,
        Ranked,
        ClanRanked
    }

    [Flags]
    internal enum DownloadSearchRankedStatuses
    {
        None = 0,
        Unranked = 1,
        Ranked = 2,
        ClanRanked = 4
    }

    internal enum DownloadSearchLengthFilter
    {
        Any,
        UnderThirtySeconds,
        ThirtyToNinetySeconds,
        NinetyToThreeHundredSeconds,
        OverThreeHundredSeconds
    }

    internal enum DownloadSearchComboFilter
    {
        Any,
        UnderFiveHundred,
        FiveHundredToOneThousand,
        OneThousandToTwoThousand,
        OverTwoThousand
    }

    internal enum DownloadSearchMapCountFilter
    {
        Any,
        One,
        TwoToFive,
        MoreThanFive
    }

    internal enum DownloadSearchSortBy
    {
        Newest,
        DateSubmitted,
        Length,
        Difficulty,
        MaxCombo,
        Bpm,
        LongNotePercentage,
        PlayCount
    }

    /// <summary>
    ///     Local-only state for the first V2 Download search-header slice.
    /// </summary>
    internal sealed class DownloadingSearchState : IDisposable
    {
        public Bindable<DownloadSearchTab> ActiveTab { get; } =
            new Bindable<DownloadSearchTab>(DownloadSearchTab.Mapsets);

        public Bindable<string> MapsetQuery { get; } = new Bindable<string>(string.Empty);

        public Bindable<string> PlaylistQuery { get; } = new Bindable<string>(string.Empty);

        public Bindable<bool> ShowOwnedMapsets { get; } = new Bindable<bool>(false);

        public Bindable<bool> ShowOwnedPlaylists { get; } = new Bindable<bool>(false);

        private Bindable<bool> FallbackShowExplicitMapsets { get; } = new Bindable<bool>(true);

        public Bindable<bool> ShowExplicitMapsets => ConfigManager.DownloadDisplayExplicitMapsets ?? FallbackShowExplicitMapsets;

        /// <summary>
        ///     Zero represents all keymodes; positive values use the underlying GameMode value.
        /// </summary>
        public Bindable<int> Keymode { get; } = new Bindable<int>(0);

        public Bindable<DownloadSearchRankedStatus> RankedStatus { get; } =
            new Bindable<DownloadSearchRankedStatus>(DownloadSearchRankedStatus.Ranked);

        public Bindable<DownloadSearchRankedStatuses> MapsetRankedStatuses { get; } =
            new Bindable<DownloadSearchRankedStatuses>(DownloadSearchRankedStatuses.Ranked);

        public Bindable<DownloadSearchLengthFilter> Length { get; } =
            new Bindable<DownloadSearchLengthFilter>(DownloadSearchLengthFilter.Any);

        public Bindable<DownloadSearchComboFilter> Combo { get; } =
            new Bindable<DownloadSearchComboFilter>(DownloadSearchComboFilter.Any);

        public Bindable<DownloadSearchMapCountFilter> MapCount { get; } =
            new Bindable<DownloadSearchMapCountFilter>(DownloadSearchMapCountFilter.Any);

        public Bindable<DownloadSearchSortBy> SortBy { get; } =
            new Bindable<DownloadSearchSortBy>(DownloadSearchSortBy.Newest);

        public Bindable<bool> SortDescending { get; } = new Bindable<bool>(true);

        public BindableFloat MinimumDifficulty { get; } = new BindableFloat(0, 0, 99.99f);

        public BindableFloat MaximumDifficulty { get; } = new BindableFloat(99.99f, 0, 99.99f);

        public void Dispose()
        {
            ActiveTab.Dispose();
            MapsetQuery.Dispose();
            PlaylistQuery.Dispose();
            ShowOwnedMapsets.Dispose();
            ShowOwnedPlaylists.Dispose();
            FallbackShowExplicitMapsets.Dispose();
            Keymode.Dispose();
            RankedStatus.Dispose();
            MapsetRankedStatuses.Dispose();
            Length.Dispose();
            Combo.Dispose();
            MapCount.Dispose();
            SortBy.Dispose();
            SortDescending.Dispose();
            MinimumDifficulty.Dispose();
            MaximumDifficulty.Dispose();
        }
    }
}
