using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Server.Client.Events.Download;
using Quaver.Server.Client.Helpers;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.Download;
using Quaver.Shared.Screens.V2.Selection;
using Quaver.Shared.Screens.V2.Selection.UI.List;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Screens.V2.SkinEditor;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Bindables;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     A bounded pool of online mapset rows below the Download V2 filters.
    /// </summary>
    internal sealed class DownloadingMapsetList : PoolableScrollContainer<DownloadableMapset>
    {
        private SkinStoreV2Lease Skin { get; }
        private SkinV2DownloadingMapsetListConfig Config { get; }
        internal SkinV2SelectionMapsetRowConfig RowConfig { get; }
        internal MapsetRowSurfaceCache SurfaceCache { get; private set; }
        private int SurfaceCacheWidth { get; set; }
        internal RoundedTextureCache PartialBannerCache { get; }
        private Action RequestMore { get; }
        private Action Retry { get; }
        private Action<int> MarkDownloaded { get; }
        private Action<DownloadableMapset> PreviewMapset { get; }
        private Func<bool> CanHandleInput { get; }
        private Dictionary<int, TrackedDownload> Downloads { get; } = new();
        private ConcurrentQueue<MapsetDownload> AddedDownloads { get; } = new();
        private ConcurrentQueue<int> CompletedDownloads { get; } = new();
        private ConcurrentQueue<int> RemovedDownloads { get; } = new();
        private bool ShowingPreviewStatus { get; set; }
        internal RoundedButton StatusButton { get; }
        private bool IsActive { get; set; } = true;
        private int SelectedId { get; set; }
        private int LastClickedId { get; set; }
        private long LastClickTime { get; set; }
        private Vector2 LastClickPosition { get; set; }
        private float LastClickScrollY { get; set; }
        private DownloadingMapsetSearchStatus Status { get; set; } = DownloadingMapsetSearchStatus.Loading;

        internal bool CanInteractWithPointer => IsActive && !ShowingPreviewStatus && CanHandleInput() && IsHovered();
        internal float ContentWidth => V2Scrollbar.GetContentWidth(this);
        internal int RowGap => Config.Gap;
        internal MapsetPillFills Pills { get; }
        internal SkinV2Fill CountPill { get; }
        internal SkinV2Fill LongNotePill { get; }
        internal SkinV2Fill DifficultyPill { get; }
        internal Color DisabledButtonColor => SkinV2Color.Parse(Config.DisabledButtonColor);
        internal Color OwnedOverlayColor => SkinV2Color.Parse(Config.OwnedOverlayColor);
        internal Color ProgressColor => SkinV2Color.Parse(Config.ProgressColor);
        internal DownloadableMapset SelectedMapset => AvailableItems.FirstOrDefault(mapset => mapset.Id == SelectedId)!;

        internal DownloadingMapsetList(SkinStoreV2Lease skin, SkinV2DownloadingMapsetListConfig config,
            SkinV2DownloadingMapsetRowConfig rowConfig, Action requestMore, Action retry,
            Action<int> markDownloaded, Action<DownloadableMapset> previewMapset, Func<bool> canHandleInput)
            : base(new List<DownloadableMapset>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            Skin = skin;
            Config = config;
            RowConfig = rowConfig;
            Pills = new MapsetPillFills(skin, rowConfig);
            CountPill = SkinV2FillRenderer.Resolve(skin, rowConfig.CountPill);
            LongNotePill = SkinV2FillRenderer.Resolve(skin, rowConfig.LongNotePill);
            DifficultyPill = SkinV2FillRenderer.Resolve(skin, rowConfig.DifficultyPill);
            RequestMore = requestMore;
            Retry = retry;
            MarkDownloaded = markDownloaded;
            PreviewMapset = previewMapset;
            CanHandleInput = canHandleInput;
            SurfaceCacheWidth = rowConfig.Width;
            SurfaceCache = CreateSurfaceCache(SurfaceCacheWidth);
            PartialBannerCache = new RoundedTextureCache(rowConfig.PartialBannerWidth, rowConfig.PartialBannerHeight, rowConfig.PartialBannerCornerRadius, true);

            CapturesMouseWheelInput = true;
            ScrollSpeed = config.ScrollSpeed;
            TimeToCompleteScroll = config.ScrollMilliseconds;
            EasingType = Easing.OutQuint;
            Tint = Color.Transparent;
            V2Scrollbar.Apply(this, config.ScrollbarWidth, SkinV2Color.Parse(config.ScrollbarColor),
                SkinV2Color.Parse(config.ScrollbarTrackColor), config.ScrollbarWidth / 2f);

            StatusButton = new RoundedButton((sender, args) => Retry())
            {
                Parent = this,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(config.StatusButtonWidth, config.StatusButtonHeight),
                CornerRadius = rowConfig.CornerRadius,
                Tint = Color.Transparent,
                IsClickable = false,
                IsInteractionEnabled = false,
                PerformHoverFade = false
            };
            UpdateStatusText();

            MapsetDownloadManager.DownloadAdded += OnDownloadAdded;
            foreach (var download in MapsetDownloadManager.ManipulateCurrentDownloads(downloads => downloads.ToArray()))
                TrackDownload(download);
        }

        internal void SetMapsets(IReadOnlyList<DownloadableMapset> mapsets, bool preserveScroll,
            bool rebuildPool = false)
        {
            if (!preserveScroll)
                LastClickedId = 0;

            if (preserveScroll && !rebuildPool && Pool != null && PoolSize > 0 &&
                mapsets.Count >= AvailableItems.Count && IsSamePrefix(mapsets))
            {
                for (var index = AvailableItems.Count; index < mapsets.Count; index++)
                    AvailableItems.Add(mapsets[index]);

                while (Pool.Count < PoolSize && PoolStartingIndex + Pool.Count < AvailableItems.Count)
                    AddContainedDrawable(AddObject(PoolStartingIndex + Pool.Count));

                RecalculateContainerHeight();
                SelectFirstIfNeeded();
                UpdateStatusText();
                return;
            }

            var previousY = preserveScroll ? ContentContainer.Y : 0;
            if (Pool != null)
                DestroyPool();

            AvailableItems = mapsets.ToList();
            PoolStartingIndex = 0;
            PoolSize = Math.Max(1, (int) Math.Ceiling(Height / (RowConfig.Height + Config.Gap)) +
                                    Config.OverscanRows + 2);
            ContentContainer.Width = ContentWidth;
            ContentContainer.Animations.Clear();
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = 0;
            CreatePool();

            SelectFirstIfNeeded();

            var restoredY = MathHelper.Clamp(previousY,
                Math.Min(0, Height - ContentContainer.Height), 0);
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = restoredY;
            HandlePoolShifting();
            UpdateStatusText();
        }

        internal void SetStatus(DownloadingMapsetSearchStatus status)
        {
            if (Status == status)
                return;

            Status = status;
            UpdateStatusText();
        }

        internal void SetActive(bool active)
        {
            if (IsActive == active)
                return;

            IsActive = active;
            LastClickedId = 0;
            Visible = active;
            UpdateWhenInvisible = active;
            InputEnabled = active;
            if (!active)
            {
                StatusButton.IsInteractionEnabled = false;
                StatusButton.ResetInteractionState();
            }
            if (Pool == null)
                return;

            foreach (var row in Pool.OfType<DownloadingMapsetRow>())
                row.SetInputEnabled(active);
        }

        internal void Resize(ScalableVector2 size)
        {
            var widthChanged = Math.Abs(Width - size.X.Value) >= 0.5f;
            if (!widthChanged &&
                Math.Abs(Height - size.Y.Value) < 0.5f)
                return;

            var previousY = ContentContainer.Y;
            Size = size;
            MapsetRowSurfaceCache previousSurfaceCache = null!;
            var contentWidth = Math.Max(1, (int) Math.Round(ContentWidth));
            if (contentWidth != SurfaceCacheWidth)
            {
                previousSurfaceCache = SurfaceCache;
                SurfaceCacheWidth = contentWidth;
                SurfaceCache = CreateSurfaceCache(contentWidth);
            }
            var poolSize = Math.Max(1, (int) Math.Ceiling(Height / (RowConfig.Height + Config.Gap)) + Config.OverscanRows + 2);
            if (Pool == null || widthChanged || PoolSize != poolSize || previousSurfaceCache != null)
            {
                SetMapsets(AvailableItems, true, rebuildPool: true);
                previousSurfaceCache?.Dispose();
                return;
            }

            previousSurfaceCache?.Dispose();
            RecalculateContainerHeight();
            var restoredY = MathHelper.Clamp(previousY,
                Math.Min(0, Height - ContentContainer.Height), 0);
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = restoredY;
        }

        internal bool IsSelected(DownloadableMapset? mapset) => mapset?.Id == SelectedId;

        internal void Select(DownloadableMapset mapset)
        {
            var id = mapset?.Id ?? 0;
            if (SelectedId == id)
                return;

            SelectedId = id;
            PreviewMapset(mapset!);
        }

        internal void MoveSelection(int direction)
        {
            if (AvailableItems.Count == 0)
                return;

            var selectedIndex = AvailableItems.FindIndex(mapset => mapset.Id == SelectedId);
            var nextIndex = Math.Clamp(selectedIndex + direction, 0, AvailableItems.Count - 1);
            Select(AvailableItems[nextIndex]);

            var stride = RowConfig.Height + Config.Gap;
            var rowTop = nextIndex * stride;
            var rowBottom = rowTop + RowConfig.Height;
            var viewportTop = -TargetY;
            if (rowTop < viewportTop)
                ScrollTo(-rowTop, 200);
            else if (rowBottom > viewportTop + Height)
                ScrollTo(Height - rowBottom, 200);
        }

        internal void HandleRowClick(DownloadableMapset mapset)
        {
            if (mapset == null)
                return;

            const long doubleClickMilliseconds = 400;
            const float maximumClickDistanceSquared = 16 * 16;
            var now = Environment.TickCount64;
            var position = MouseManager.CurrentState.Position;
            var doubleClick = LastClickedId == mapset.Id && now - LastClickTime <= doubleClickMilliseconds &&
                              Vector2.DistanceSquared(position, LastClickPosition) <= maximumClickDistanceSquared &&
                              Math.Abs(ContentContainer.Y - LastClickScrollY) <= 2;

            LastClickedId = doubleClick ? 0 : mapset.Id;
            LastClickTime = now;
            LastClickPosition = position;
            LastClickScrollY = ContentContainer.Y;
            Select(mapset);
            if (doubleClick && !SkinEditorController.PreviewActive)
                Download(mapset);
        }

        internal void Download(DownloadableMapset mapset)
        {
            if (mapset == null || mapset.Id <= 0 || mapset.IsOwned ||
                Downloads.ContainsKey(mapset.Id) || MapsetDownloadManager.IsMapsetInQueue(mapset.Id))
                return;

            Select(mapset);
            var download = MapsetDownloadManager.Download(mapset.Id, mapset.Artist, mapset.Title);
            if (download != null)
                TrackDownload(download);
        }

        internal bool TryGetDownloadProgress(int mapsetId, out float progress)
        {
            if (Downloads.TryGetValue(mapsetId, out var download))
            {
                progress = download.Progress;
                return true;
            }

            progress = 0;
            return false;
        }

        public override void Update(GameTime gameTime)
        {
            while (AddedDownloads.TryDequeue(out var added))
                TrackDownload(added);
            while (CompletedDownloads.TryDequeue(out var completedId))
            {
                if (SelectedId == completedId && AvailableItems.Count > 1)
                {
                    var index = AvailableItems.FindIndex(mapset => mapset.Id == completedId);
                    if (index >= 0)
                        MoveSelection(index + 1 < AvailableItems.Count ? 1 : -1);
                }
                MarkDownloaded(completedId);
            }
            while (RemovedDownloads.TryDequeue(out var removedId))
            {
                if (!Downloads.Remove(removedId, out var removed))
                    continue;
                removed.Dispose();
            }

            if (!IsActive)
                return;

            InputEnabled = !ShowingPreviewStatus && CanHandleInput() && !KeyboardManager.IsAltDown();
            StatusButton.IsInteractionEnabled = StatusButton.Visible && StatusButton.IsClickable && CanHandleInput();
            
            base.Update(gameTime);
            
            if (!ShowingPreviewStatus && Status == DownloadingMapsetSearchStatus.Ready && ContentContainer.Height - Math.Abs(ContentContainer.Y) - Height < Config.LoadMoreThreshold)
                RequestMore();
        }

        protected override PoolableSprite<DownloadableMapset> CreateObject(DownloadableMapset item, int index) =>
            new DownloadingMapsetRow(this, item, index);

        internal void PreviewStatus(bool visible)
        {
            if (ShowingPreviewStatus == visible)
                return;

            ShowingPreviewStatus = visible;
            ContentContainer.Visible = !visible;
            UpdateStatusText();
        }

        private void UpdateStatusText()
        {
            var status = ShowingPreviewStatus ? DownloadingMapsetSearchStatus.Error : Status;
            StatusButton.Visible = ShowingPreviewStatus || AvailableItems.Count == 0 && status != DownloadingMapsetSearchStatus.Ready;
            if (!StatusButton.Visible)
                return;

            StatusButton.IsClickable = !ShowingPreviewStatus && status == DownloadingMapsetSearchStatus.Error;
            StatusButton.Tint = status == DownloadingMapsetSearchStatus.Error ? DisabledButtonColor : Color.Transparent;
            StatusButton.SetLabel(FontManager.GetWobbleFont(RowConfig.Font), LocalizationManager.Get(status switch
            {
                DownloadingMapsetSearchStatus.Error => "Screen_Download_MapsetSearchFailed",
                DownloadingMapsetSearchStatus.Empty => "Screen_Download_NoMapsetsFound",
                _ => "Screen_Download_LoadingMapsets"
            }), Config.StatusFontSize, SkinV2Color.Parse(Config.StatusTextColor));
        }

        public override void Destroy()
        {
            MapsetDownloadManager.DownloadAdded -= OnDownloadAdded;
            foreach (var download in Downloads.Values)
                download.Dispose();
            
            Downloads.Clear();
            base.Destroy();
            SurfaceCache.Dispose();
            PartialBannerCache.Dispose();
        }

        private void OnDownloadAdded(object? sender, MapsetDownloadAddedEventArgs args) =>
            AddedDownloads.Enqueue(args.Download);

        private void TrackDownload(MapsetDownload download)
        {
            if (download == null || Downloads.ContainsKey(download.MapsetId))
                return;

            Downloads.Add(download.MapsetId, new TrackedDownload(download,
                CompletedDownloads, RemovedDownloads));
        }

        private bool IsSamePrefix(IReadOnlyList<DownloadableMapset> mapsets)
        {
            for (var index = 0; index < AvailableItems.Count; index++)
            {
                if (AvailableItems[index].Id != mapsets[index].Id)
                    return false;
            }

            return true;
        }

        private void SelectFirstIfNeeded()
        {
            if (AvailableItems.Count > 0 && AvailableItems.All(mapset => mapset.Id != SelectedId))
                Select(AvailableItems[0]);
            else if (AvailableItems.Count == 0)
                Select(null!);
        }

        private MapsetRowSurfaceCache CreateSurfaceCache(int width) => new(Skin, RowConfig, RowConfig.Height, Math.Max(0, Math.Min(width - 1, RowConfig.LeftBorderWidth)), width);

        private sealed class TrackedDownload : IDisposable
        {
            private MapsetDownload Download { get; }
            private ConcurrentQueue<int> Completed { get; }
            private ConcurrentQueue<int> Removed { get; }
            private volatile float progress;

            internal float Progress => progress;

            internal TrackedDownload(MapsetDownload download, ConcurrentQueue<int> completed,
                ConcurrentQueue<int> removed)
            {
                Download = download;
                Completed = completed;
                Removed = removed;
                progress = MathHelper.Clamp(download.Progress.Value?.ProgressPercentage / 100f ?? 0, 0, 1);
                Download.Progress.ValueChanged += OnProgress;
                Download.Status.ValueChanged += OnStatus;
                Download.Removed += OnRemoved;
                if (download.Status.Value?.Status == FileDownloaderStatus.Complete)
                {
                    Completed.Enqueue(download.MapsetId);
                    Removed.Enqueue(download.MapsetId);
                }
            }

            private void OnProgress(object? sender, BindableValueChangedEventArgs<DownloadProgressEventArgs> args) =>
                progress = MathHelper.Clamp(args.Value?.ProgressPercentage / 100f ?? 0, 0, 1);

            private void OnStatus(object? sender, BindableValueChangedEventArgs<DownloadStatusChangedEventArgs> args)
            {
                if (args.Value?.Status == FileDownloaderStatus.Complete)
                    Completed.Enqueue(Download.MapsetId);
            }

            private void OnRemoved(object? sender, EventArgs args) => Removed.Enqueue(Download.MapsetId);

            public void Dispose()
            {
                Download.Progress.ValueChanged -= OnProgress;
                Download.Status.ValueChanged -= OnStatus;
                Download.Removed -= OnRemoved;
            }
        }
    }
}
