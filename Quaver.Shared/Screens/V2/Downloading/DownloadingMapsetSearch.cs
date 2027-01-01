using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.Downloading.UI.Search;
using Wobble.Bindables;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal enum DownloadingMapsetSearchStatus
    {
        Loading,
        Ready,
        Empty,
        Error
    }

    /// <summary>
    ///     Fetches the online mapset pages requested by the filter controls
    /// </summary>
    internal sealed class DownloadingMapsetSearch : IDisposable
    {
        private const int PageSize = 50;
        private const int MinimumVisibleResults = 15;
        private const double SearchDelayMilliseconds = 250;

        private DownloadingSearchState Filters { get; }
        private ConcurrentQueue<PageResult> CompletedPages { get; } = new();
        private HashSet<int> SeenMapsetIds { get; } = new();
        private HashSet<int> DownloadedMapsetIds { get; } = new();
        private CancellationTokenSource Cancellation { get; set; } = null!;
        private int Generation { get; set; }
        private int NextPage { get; set; }
        private int CurrentBatchVisibleCount { get; set; }
        private bool HasMore { get; set; } = true;
        private bool IsFetching { get; set; }
        private bool IsDisposed { get; set; }
        private double SearchDelay { get; set; }

        internal List<DownloadableMapset> Mapsets { get; } = new();
        internal long TotalResults { get; private set; }
        internal DownloadingMapsetSearchStatus Status { get; private set; } = DownloadingMapsetSearchStatus.Loading;
        internal int Revision { get; private set; }
        internal bool PreserveScroll { get; private set; }

        internal DownloadingMapsetSearch(DownloadingSearchState filters)
        {
            Filters = filters;
            filters.MapsetQuery.ValueChanged += OnFilterChanged;
            filters.ShowOwnedMapsets.ValueChanged += OnFilterChanged;
            filters.ShowExplicitMapsets.ValueChanged += OnFilterChanged;
            filters.Keymode.ValueChanged += OnFilterChanged;
            filters.MapsetRankedStatuses.ValueChanged += OnFilterChanged;
            filters.Length.ValueChanged += OnFilterChanged;
            filters.Combo.ValueChanged += OnFilterChanged;
            filters.MapCount.ValueChanged += OnFilterChanged;
            filters.SortBy.ValueChanged += OnFilterChanged;
            filters.SortDescending.ValueChanged += OnFilterChanged;
            filters.MinimumDifficulty.ValueChanged += OnFilterChanged;
            filters.MaximumDifficulty.ValueChanged += OnFilterChanged;
        }

        internal void Start() => Refresh(0);

        internal void MarkDownloaded(int mapsetId)
        {
            if (IsDisposed || !DownloadedMapsetIds.Add(mapsetId))
                return;

            var changed = false;
            for (var index = Mapsets.Count - 1; index >= 0; index--)
            {
                if (Mapsets[index].Id != mapsetId)
                    continue;

                Mapsets[index].IsOwned = true;
                if (!Filters.ShowOwnedMapsets.Value)
                    Mapsets.RemoveAt(index);
                changed = true;
            }

            if (!changed)
                return;

            PreserveScroll = true;
            Revision++;
            Status = Mapsets.Count > 0 ? DownloadingMapsetSearchStatus.Ready : HasMore ? DownloadingMapsetSearchStatus.Loading : DownloadingMapsetSearchStatus.Empty;
            if (!Filters.ShowOwnedMapsets.Value && Mapsets.Count < MinimumVisibleResults && HasMore && !IsFetching && Filters.ActiveTab.Value == DownloadSearchTab.Mapsets)
            {
                CurrentBatchVisibleCount = 0;
                FetchPage();
            }
        }

        internal void RequestNextPage()
        {
            if (!IsDisposed && !IsFetching && SearchDelay <= 0 && HasMore &&
                Filters.ActiveTab.Value == DownloadSearchTab.Mapsets)
            {
                CurrentBatchVisibleCount = 0;
                FetchPage();
            }
        }

        internal void Update(GameTime gameTime)
        {
            if (IsDisposed)
                return;

            while (CompletedPages.TryDequeue(out var page))
                ApplyPage(page);

            if (SearchDelay <= 0 || Filters.ActiveTab.Value != DownloadSearchTab.Mapsets)
                return;

            SearchDelay -= gameTime.ElapsedGameTime.TotalMilliseconds;
            if (SearchDelay <= 0)
                FetchPage();
        }

        private void Refresh(double delay)
        {
            if (IsDisposed)
                return;

            Generation++;
            Cancellation?.Cancel();
            Cancellation?.Dispose();
            Cancellation = new CancellationTokenSource();
            NextPage = 0;
            CurrentBatchVisibleCount = 0;
            HasMore = true;
            IsFetching = false;
            SearchDelay = delay;
            Mapsets.Clear();
            TotalResults = 0;
            SeenMapsetIds.Clear();
            PreserveScroll = false;
            Status = DownloadingMapsetSearchStatus.Loading;
            Revision++;

            if (delay <= 0 && Filters.ActiveTab.Value == DownloadSearchTab.Mapsets)
                FetchPage();
        }

        private void FetchPage()
        {
            if (IsDisposed || IsFetching || !HasMore)
                return;

            var generation = Generation;
            var page = NextPage;
            var request = CreateRequest(page);
            var token = Cancellation.Token;
            IsFetching = true;
            if (Mapsets.Count == 0)
                Status = DownloadingMapsetSearchStatus.Loading;

            _ = Task.Run(() =>
            {
                if (token.IsCancellationRequested)
                    return;

                try
                {
                    var response = request.ExecuteRequest();
                    if (!token.IsCancellationRequested)
                        CompletedPages.Enqueue(new PageResult(generation, page, response));
                }
                catch
                {
                    if (!token.IsCancellationRequested)
                        CompletedPages.Enqueue(new PageResult(generation, page,
                            new APIResponseMapsetSearch { RequestFailed = true }));
                }
            }, token);
        }

        private void ApplyPage(PageResult page)
        {
            if (page.Generation != Generation || IsDisposed)
                return;

            IsFetching = false;
            if (page.Response?.RequestFailed == true || page.Response?.Mapsets == null)
            {
                HasMore = false;
                Status = DownloadingMapsetSearchStatus.Error;
                return;
            }

            var received = page.Response.Mapsets;
            TotalResults = Math.Max(0, page.Response.Total);
            HasMore = received.Count >= PageSize;
            NextPage = page.Number + 1;
            var newMapsets = 0;
            var addedMapsets = new List<DownloadableMapset>();
            foreach (var mapset in received)
            {
                if (mapset == null || !SeenMapsetIds.Add(mapset.Id))
                    continue;

                newMapsets++;

                mapset.IsOwned = DownloadedMapsetIds.Contains(mapset.Id) || MapDatabaseCache.FindSet(mapset.Id) != null;
                if ((!Filters.ShowOwnedMapsets.Value && mapset.IsOwned) || !MatchesLocalFilters(mapset))
                    continue;

                mapset.Maps = mapset.Maps.Where(map =>
                    map.DifficultyRating >= Filters.MinimumDifficulty.Value &&
                    map.DifficultyRating <= Filters.MaximumDifficulty.Value).ToList();
                if (mapset.Maps.Count == 0)
                    continue;

                addedMapsets.Add(mapset);
            }

            Mapsets.AddRange(addedMapsets);
            CurrentBatchVisibleCount += addedMapsets.Count;

            if (page.Number > 0 && newMapsets == 0)
                HasMore = false;

            PreserveScroll = page.Number > 0;
            Revision++;
            Status = Mapsets.Count > 0 ? DownloadingMapsetSearchStatus.Ready :
                HasMore ? DownloadingMapsetSearchStatus.Loading : DownloadingMapsetSearchStatus.Empty;

            if (!Filters.ShowOwnedMapsets.Value && CurrentBatchVisibleCount < MinimumVisibleResults && HasMore)
                FetchPage();
        }

        private bool MatchesLocalFilters(DownloadableMapset mapset)
        {
            var count = mapset.Maps?.Count ?? 0;
            if (count == 0)
                return false;

            if (Filters.MapCount.Value switch
                {
                    DownloadSearchMapCountFilter.One => count != 1,
                    DownloadSearchMapCountFilter.TwoToFive => count < 2 || count > 5,
                    DownloadSearchMapCountFilter.MoreThanFive => count <= 5,
                    _ => false
                })
                return false;

            return true;
        }

        private APIRequestMapsetSearch CreateRequest(int page)
        {
            var (minimumLength, maximumLength) = Filters.Length.Value switch
            {
                DownloadSearchLengthFilter.UnderThirtySeconds => (0, 29999),
                DownloadSearchLengthFilter.ThirtyToNinetySeconds => (30000, 90000),
                DownloadSearchLengthFilter.NinetyToThreeHundredSeconds => (90001, 300000),
                DownloadSearchLengthFilter.OverThreeHundredSeconds => (300001, int.MaxValue),
                _ => (0, int.MaxValue)
            };
            var (minimumCombo, maximumCombo) = Filters.Combo.Value switch
            {
                DownloadSearchComboFilter.UnderFiveHundred => (0, 499),
                DownloadSearchComboFilter.FiveHundredToOneThousand => (500, 1000),
                DownloadSearchComboFilter.OneThousandToTwoThousand => (1001, 2000),
                DownloadSearchComboFilter.OverTwoThousand => (2001, int.MaxValue),
                _ => (0, int.MaxValue)
            };
            var selectedStatuses = Filters.MapsetRankedStatuses.Value;
            var clanRankedOnly = (selectedStatuses & DownloadSearchRankedStatuses.ClanRanked) != 0;
            var requestStatuses = new List<RankedStatus>();
            if (!clanRankedOnly)
            {
                if ((selectedStatuses & DownloadSearchRankedStatuses.Ranked) != 0)
                    requestStatuses.Add(RankedStatus.Ranked);
                if ((selectedStatuses & DownloadSearchRankedStatuses.Unranked) != 0)
                    requestStatuses.Add(RankedStatus.Unranked);

                // No selected buttons means no status restriction.
                if (selectedStatuses == DownloadSearchRankedStatuses.None)
                {
                    requestStatuses.Add(RankedStatus.Ranked);
                    requestStatuses.Add(RankedStatus.Unranked);
                }
            }

            var sort = Filters.SortBy.Value switch
            {
                DownloadSearchSortBy.DateSubmitted => DownloadSortBy.DateSubmitted,
                DownloadSearchSortBy.Length => DownloadSortBy.Length,
                DownloadSearchSortBy.Difficulty => DownloadSortBy.DifficultyRating,
                DownloadSearchSortBy.MaxCombo => DownloadSortBy.MaxCombo,
                DownloadSearchSortBy.Bpm => DownloadSortBy.Bpm,
                DownloadSearchSortBy.LongNotePercentage => DownloadSortBy.LongNotePercentage,
                DownloadSearchSortBy.PlayCount => DownloadSortBy.PlayCount,
                _ => DownloadSortBy.DateLastUpdated
            };
            var reverseSort = Filters.SortDescending.Value ^
                (sort is DownloadSortBy.DateSubmitted or DownloadSortBy.DateLastUpdated);

            return new APIRequestMapsetSearch(Filters.MapsetQuery.Value ?? string.Empty,
                (GameMode) Filters.Keymode.Value, DownloadFilterRankedStatus.All,
                Filters.MinimumDifficulty.Value, Filters.MaximumDifficulty.Value,
                0, int.MaxValue,
                minimumLength, maximumLength,
                0, int.MaxValue,
                0, int.MaxValue, "01-01-1970", "12-31-9999",
                "01-01-1970", "12-31-9999", minimumCombo, maximumCombo,
                reverseSort, sort, page, Filters.ShowExplicitMapsets.Value, useAdvancedSearch: true,
                selectedStatuses: requestStatuses, clanRankedOnly: clanRankedOnly);
        }

        private void OnFilterChanged<T>(object? sender, BindableValueChangedEventArgs<T> args) =>
            Refresh(SearchDelayMilliseconds);

        public void Dispose()
        {
            if (IsDisposed)
                return;

            IsDisposed = true;
            Filters.MapsetQuery.ValueChanged -= OnFilterChanged;
            Filters.ShowOwnedMapsets.ValueChanged -= OnFilterChanged;
            Filters.ShowExplicitMapsets.ValueChanged -= OnFilterChanged;
            Filters.Keymode.ValueChanged -= OnFilterChanged;
            Filters.MapsetRankedStatuses.ValueChanged -= OnFilterChanged;
            Filters.Length.ValueChanged -= OnFilterChanged;
            Filters.Combo.ValueChanged -= OnFilterChanged;
            Filters.MapCount.ValueChanged -= OnFilterChanged;
            Filters.SortBy.ValueChanged -= OnFilterChanged;
            Filters.SortDescending.ValueChanged -= OnFilterChanged;
            Filters.MinimumDifficulty.ValueChanged -= OnFilterChanged;
            Filters.MaximumDifficulty.ValueChanged -= OnFilterChanged;
            Cancellation?.Cancel();
            Cancellation?.Dispose();
            while (CompletedPages.TryDequeue(out _)) { }
        }

        private sealed record PageResult(int Generation, int Number, APIResponseMapsetSearch Response);
    }
}
