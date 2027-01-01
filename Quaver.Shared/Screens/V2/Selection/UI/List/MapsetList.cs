using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Assets;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    /// <summary>
    ///     Manages song select scrolling, row pooling, selection and mapset expansion
    /// </summary>
    internal sealed partial class MapsetList : PoolableScrollContainer<SelectionListEntry>
    {
        private const int ExpansionAnimationMilliseconds = 240;
        private const int MaximumCachedBanners = 64;

        internal SkinV2SelectionListConfig Config { get; }
        internal SkinV2SelectionMapsetRowConfig MapsetConfig { get; }
        internal SkinV2SelectionRowConfig DifficultyConfig { get; }
        internal SkinV2SelectionSingleDifficultyConfig SingleDifficultyConfig { get; }
        internal SkinV2SelectionRowConfig SingleDifficultyRowConfig { get; }
        private Texture2D MapsetBackground { get; }
        private Texture2D DifficultyBackground { get; }
        private Func<bool> CanHandleInput { get; }
        private Func<bool> CanHandlePointerInput { get; }
        private Action<Mapset> SelectMapset { get; }
        private Action<Map> SelectMap { get; }
        private Action StartSelectedMap { get; }
        private Action<SelectionListEntry> ShowMenu { get; }
        private List<Mapset> Mapsets { get; set; } = new();
        private Map SelectedMap { get; set; } = null!;
        private Mapset SelectedMapset { get; set; } = null!;
        private Mapset ExpandedMapset { get; set; } = null!;
        private Dictionary<Mapset, MapsetExpansion> Expansions { get; } = new();
        private Dictionary<Mapset, int> MapsetIndices { get; } = new();
        private List<SelectionListEntry> VisibleEntries { get; } = new();
        private List<MapsetRow> MapsetRows { get; } = new();
        private List<DifficultyRow> DifficultyRows { get; } = new();
        private List<MapsetRow> ReusableMapsetRows { get; } = new();
        private List<DifficultyRow> ReusableDifficultyRows { get; } = new();
        private List<SelectionListRow> ActiveRows { get; } = new();
        private Dictionary<BannerKey, Texture2D> MapsetBanners { get; } = new();
        private Dictionary<BannerKey, long> MapsetBannerLastUsed { get; } = new();
        private long BannerUseCounter { get; set; }
        private int VisibleRowCount { get; set; }
        private float LastVisibleRowsScrollY { get; set; } = float.NaN;
        private int MapsetPoolCapacity { get; set; }
        private int DifficultyPoolCapacity { get; set; }
        private HashSet<BannerKey> PendingBanners { get; } = new();

        internal MapsetRowSurfaceCache MapsetSurfaceCache { get; }
        internal MapsetRowSurfaceCache SingleDifficultyMapsetSurfaceCache { get; }
        internal RoundedTextureCache PartialBannerCache { get; }
        internal bool UsesSingleDifficultyRows { get; private set; }
        internal bool UsesPartialBannerRows => !UsesSingleDifficultyRows &&
            MapsetConfig.DisplayStyle == SkinV2SelectionMapsetDisplayStyle.PartialBanner;
        internal bool UsesFullBackgroundRows => !UsesPartialBannerRows;
        internal bool PrefersMapsetBanner => UsesPartialBannerRows;
        internal int MapsetRowHeight => UsesSingleDifficultyRows ? Config.SingleDifficultyRowHeight : MapsetConfig.Height;
        internal int MapsetLeftBorderWidth => Math.Max(0, Math.Min(MapsetConfig.Width - 1, MapsetConfig.LeftBorderWidth));
        internal int MapsetContentLeftInset => MapsetLeftBorderWidth + MapsetConfig.ContentStripGap;
        internal int MapsetBannerWidth => MapsetConfig.Width - MapsetLeftBorderWidth;
        internal int MapsetImageWidth => UsesPartialBannerRows
            ? MapsetConfig.PartialBannerWidth
            : MapsetBannerWidth;
        internal int MapsetImageHeight => UsesPartialBannerRows
            ? MapsetConfig.PartialBannerHeight
            : MapsetRowHeight;
        internal int SingleDifficultyRowLeftInset => MapsetLeftBorderWidth +
                                                     Config.SingleDifficultyContentInset;
        internal int SingleDifficultyHeaderHeight => Math.Max(0, MapsetRowHeight -
            Config.SingleDifficultyTopInset - Config.SingleDifficultyHeaderGap -
            Config.SingleDifficultyContentHeight - Config.SingleDifficultyBottomInset);
        internal bool IsInitialized { get; private set; }
        internal bool IsSelectedMapsetExpanded => !UsesSingleDifficultyRows && SelectedMapset != null && ExpandedMapset == SelectedMapset;
        internal float TopContentInset { get; set; }
        internal bool CanInteract => IsInitialized && CanHandleInput() && AvailableItems.Count > 0;
        internal bool CanInteractWithPointer => CanInteract && CanHandlePointerInput();
        internal float DifficultyLongNoteStatWidth { get; private set; }
        internal float DifficultyDurationStatWidth { get; private set; }
        internal float DifficultyBpmStatWidth { get; private set; }
        internal bool ShowDifficultyTimingStats { get; private set; }
        internal bool HasCustomMapsetImage => UsesSingleDifficultyRows
            ? SingleDifficultyMapsetSurfaceCache.HasCustomImage
            : MapsetSurfaceCache.HasCustomImage;
        internal SkinV2Fill DifficultyFill { get; }
        internal bool HasDifficultyImage => DifficultyFill.Image != null;
        internal SkinV2Fill SingleDifficultyBackground { get; }
        internal SkinV2Fill DifficultyPill { get; }
        internal SkinV2Fill SingleDifficultyPill { get; }
        internal MapsetPillFills Pills { get; }

        internal event Action? Scrolled;

        internal MapsetList(SkinStoreV2Lease skin, SkinV2SelectionListConfig config, SkinV2SelectionMapsetRowConfig mapsetConfig,
            SkinV2SelectionRowConfig difficultyConfig, SkinV2SelectionSingleDifficultyConfig singleDifficultyConfig,
            Func<bool> canHandleInput, Func<bool> canHandlePointerInput, Action<Mapset> selectMapset, Action<Map> selectMap, Action startSelectedMap, Action<SelectionListEntry> showMenu)
            : base(new List<SelectionListEntry>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            Config = config;
            MapsetConfig = mapsetConfig;
            SingleDifficultyConfig = singleDifficultyConfig;

            MapsetBackground = CreateRowBackground(mapsetConfig);
            MapsetSurfaceCache = new MapsetRowSurfaceCache(skin, mapsetConfig, mapsetConfig.Height, MapsetLeftBorderWidth);
            SingleDifficultyMapsetSurfaceCache = new MapsetRowSurfaceCache(skin, singleDifficultyConfig.ToMapsetRowConfig(mapsetConfig), config.SingleDifficultyRowHeight, MapsetLeftBorderWidth);
            PartialBannerCache = new RoundedTextureCache(mapsetConfig.PartialBannerWidth, mapsetConfig.PartialBannerHeight, mapsetConfig.PartialBannerCornerRadius, true);

            DifficultyConfig = difficultyConfig;
            SingleDifficultyRowConfig = singleDifficultyConfig.ToDifficultyRowConfig(difficultyConfig);
            SingleDifficultyBackground = SkinV2FillRenderer.Resolve(skin, singleDifficultyConfig.DifficultyBackground);
            DifficultyPill = SkinV2FillRenderer.Resolve(skin, difficultyConfig.DifficultyPill);
            SingleDifficultyPill = SkinV2FillRenderer.Resolve(skin, singleDifficultyConfig.DifficultyPill);
            Pills = new MapsetPillFills(skin, mapsetConfig);
            var defaultDifficultyBackground = difficultyConfig.CornerRadius == mapsetConfig.CornerRadius ? MapsetBackground : CreateRowBackground(difficultyConfig);
            DifficultyFill = SkinV2FillRenderer.Resolve(skin, difficultyConfig.Background);
            DifficultyBackground = DifficultyFill.Image ?? defaultDifficultyBackground;

            CanHandleInput = canHandleInput;
            CanHandlePointerInput = canHandlePointerInput;
            SelectMapset = selectMapset;
            SelectMap = selectMap;
            StartSelectedMap = startSelectedMap;
            ShowMenu = showMenu;

            CapturesMouseWheelInput = true;
            ScrollSpeed = config.ScrollSpeed;
            TimeToCompleteScroll = config.ScrollMilliseconds;
            EasingType = Easing.OutQuint;

            V2Scrollbar.Apply(this, config.ScrollbarWidth, SkinV2Color.Parse(config.ScrollbarColor), SkinV2Color.Parse(config.ScrollbarTrackColor), config.ScrollbarWidth / 2f);
            SizeChanged += OnSizeChanged;
            ModManager.ModsChanged += OnModsChanged;
            OnlineManager.OnlineGradeChanged += OnOnlineGradeChanged;
        }

        public override void Update(GameTime gameTime)
        {
            if (!IsInitialized)
                return;

            UpdateExpansions(gameTime);
            InputEnabled = CanInteract;
            var previousTargetY = TargetY;
            base.Update(gameTime);
            if (Scrollbar.Y > 0)
                Scrollbar.Y = 0;
            
            var userScrolled = MouseManager.IsScrolling || IsScrollbarDragging || IsMiddleMouseDragging || KeyboardManager.IsUniqueKeyPress(Keys.PageUp) || KeyboardManager.IsUniqueKeyPress(Keys.PageDown);
            if (userScrolled && Math.Abs(TargetY - previousTargetY) > 0.001f)
                Scrolled?.Invoke();
        }

        public override void DrawToSpriteBatch()
        {
        }

        internal sealed class ViewState
        {
            internal Mapset ExpandedMapset { get; }
            internal float ScrollY { get; }
            internal Dictionary<BannerKey, Texture2D> Banners { get; }
            internal Dictionary<BannerKey, long> BannerLastUsed { get; }
            internal long BannerUseCounter { get; }

            internal ViewState(Mapset expandedMapset, float scrollY, Dictionary<BannerKey, Texture2D> banners,
                Dictionary<BannerKey, long> bannerLastUsed, long bannerUseCounter)
            {
                ExpandedMapset = expandedMapset;
                ScrollY = scrollY;
                Banners = banners;
                BannerLastUsed = bannerLastUsed;
                BannerUseCounter = bannerUseCounter;
            }
        }

        internal ViewState DetachViewState()
        {
            var banners = new Dictionary<BannerKey, Texture2D>(MapsetBanners);
            var bannerLastUsed = new Dictionary<BannerKey, long>(MapsetBannerLastUsed);
            MapsetBanners.Clear();
            MapsetBannerLastUsed.Clear();
            return new ViewState(ExpandedMapset, ContentContainer.Y, banners, bannerLastUsed, BannerUseCounter);
        }

        internal void Initialize(ScalableVector2 viewportSize, List<Mapset> mapsets, Map selected, bool usesSingleDifficultyRows, ViewState? viewState = null)
        {
            if (IsInitialized)
                throw new InvalidOperationException("The mapset list has already been initialized.");

            Size = viewportSize;
            SetMapsets(mapsets, selected, usesSingleDifficultyRows, viewState);
            IsInitialized = true;
        }

        internal void SetMapsets(List<Mapset> mapsets, Map selected, bool usesSingleDifficultyRows, ViewState? viewState = null)
        {
            if (viewState != null)
            {
                foreach (var entry in viewState.Banners)
                {
                    if (entry.Value == null || entry.Value.IsDisposed)
                        continue;

                    MapsetBanners[entry.Key] = entry.Value;
                    MapsetBannerLastUsed[entry.Key] = viewState.BannerLastUsed.GetValueOrDefault(entry.Key);
                }

                BannerUseCounter = Math.Max(BannerUseCounter, viewState.BannerUseCounter);
            }

            UsesSingleDifficultyRows = usesSingleDifficultyRows;
            Mapsets = mapsets;
            SelectedMap = selected;
            SelectedMapset = FindMapset(selected);
            ClearExpansions();
            ExpandedMapset = null!;
            MapsetIndices.Clear();
            AvailableItems = new List<SelectionListEntry>(mapsets.Count);
            for (var i = 0; i < mapsets.Count; i++)
            {
                MapsetIndices.Add(mapsets[i], i);
                AvailableItems.Add(new SelectionListEntry(mapsets[i]));
            }

            if (UsesSingleDifficultyRows)
                UpdateDifficultyStatWidths(Mapsets.SelectMany(mapset => mapset.Maps), true);

            if (!UsesSingleDifficultyRows)
            {
                if (viewState != null)
                {
                    if (viewState.ExpandedMapset != null && MapsetIndices.ContainsKey(viewState.ExpandedMapset))
                        SetExpandedMapset(viewState.ExpandedMapset, animate: false);
                }
                else if (SelectedMapset != null)
                    SetExpandedMapset(SelectedMapset);
            }

            RecalculateContainerHeight();
            if (viewState != null)
                SetScrollImmediately(MathHelper.Clamp(viewState.ScrollY, Math.Min(0, Height - ContentContainer.Height), 0));
            else
                SetScrollImmediately(GetSelectedScrollPosition());
            RefreshPool();
        }

        internal void ScrollToTop()
        {
            SetScrollImmediately(0);
            RefreshVisibleRows();
        }

        internal void SetSelectedMap(Map selected, bool animate, bool expand = true)
        {
            var mapset = FindMapset(selected);
            var targetExpandedMapset = UsesSingleDifficultyRows
                ? null
                : expand
                    ? mapset
                    : ExpandedMapset != null && Mapsets.Contains(ExpandedMapset) ? ExpandedMapset : null;

            if (SelectedMap == selected && (UsesSingleDifficultyRows || ExpandedMapset == targetExpandedMapset))
                return;

            var previousExpandedMapset = ExpandedMapset;
            var targetIndex = FindMapsetIndex(mapset);
            var offsetBefore = targetIndex >= 0 ? GetItemOffset(targetIndex) : 0;

            SelectedMap = selected;
            SelectedMapset = mapset;
            if (!UsesSingleDifficultyRows && ExpandedMapset != targetExpandedMapset)
                SetExpandedMapset(targetExpandedMapset!);

            if (animate && previousExpandedMapset != ExpandedMapset && targetIndex >= 0)
            {
                var offsetDelta = offsetBefore - GetItemOffset(targetIndex);
                if (Math.Abs(offsetDelta) > 0.001f)
                    SetScrollImmediately(Math.Min(0, ContentContainer.Y + offsetDelta));
            }

            var scrollPosition = GetSelectedScrollPosition();

            if (animate)
            {
                RefreshVisibleRows();
                ScrollTo(scrollPosition, Config.ScrollMilliseconds);
            }
            else
            {
                SetScrollImmediately(scrollPosition);
                RefreshVisibleRows();
            }
        }

        /// <summary>
        ///     Opens the selected mapset when it is currently collapsed
        /// </summary>
        internal bool TryExpandSelectedMapset()
        {
            if (UsesSingleDifficultyRows || !IsInitialized || AvailableItems.Count == 0 ||
                SelectedMapset == null || ExpandedMapset == SelectedMapset)
                return false;

            var selectedIndex = FindMapsetIndex(SelectedMapset);
            var offsetBefore = selectedIndex >= 0 ? GetItemOffset(selectedIndex) : 0;

            SetExpandedMapset(SelectedMapset);
            if (selectedIndex >= 0)
            {
                var offsetDelta = offsetBefore - GetItemOffset(selectedIndex);
                if (Math.Abs(offsetDelta) > 0.001f)
                    SetScrollImmediately(Math.Min(0, ContentContainer.Y + offsetDelta));
            }

            RefreshVisibleRows();
            ScrollTo(GetSelectedScrollPosition(), Config.ScrollMilliseconds);
            return true;
        }

        internal Texture2D GetRowBackground(SelectionListEntry entry) => entry.IsDifficulty ? DifficultyBackground : MapsetBackground;

        internal Texture2D GetCachedBanner(Mapset mapset)
        {
            if (mapset == null || string.IsNullOrEmpty(mapset.Directory))
                return null!;

            var key = new BannerKey(mapset.Directory, MapsetImageWidth, MapsetImageHeight, PrefersMapsetBanner);
            if (!MapsetBanners.TryGetValue(key, out var banner))
                return null!;

            if (banner == null || banner.IsDisposed)
            {
                MapsetBanners.Remove(key);
                MapsetBannerLastUsed.Remove(key);
                return null!;
            }

            MapsetBannerLastUsed[key] = ++BannerUseCounter;
            return banner;
        }

        internal Texture2D RequestBanner(Mapset mapset)
        {
            var banner = GetCachedBanner(mapset);
            if (banner != null)
                return banner;

            if (mapset != null && !string.IsNullOrEmpty(mapset.Directory))
            {
                var width = MapsetImageWidth;
                var height = MapsetImageHeight;
                var preferMapsetBanner = PrefersMapsetBanner;
                var key = new BannerKey(mapset.Directory, width, height, preferMapsetBanner);
                if (PendingBanners.Add(key))
                {
                    Action<Texture2D, Mapset> loaded = (loadedBanner, loadedMapset) => OnBannerLoaded(loadedBanner, loadedMapset, width, height, preferMapsetBanner);

                    if (preferMapsetBanner)
                        BackgroundHelper.LoadMapsetBanner(mapset, width, height, loaded);
                    else
                        BackgroundHelper.LoadMapsetBackground(mapset, width, height, loaded);
                }
            }

            return null!;
        }

        private void OnBannerLoaded(Texture2D banner, Mapset mapset, int width, int height, bool preferMapsetBanner)
        {
            if (mapset == null)
                return;

            if (IsDisposed)
            {
                DisposeBanner(banner);
                return;
            }

            var key = new BannerKey(mapset.Directory, width, height, preferMapsetBanner);
            AddScheduledUpdate(() =>
            {
                if (IsDisposed)
                {
                    DisposeBanner(banner);
                    return;
                }

                PendingBanners.Remove(key);
                if (banner == null || banner.IsDisposed)
                    return;

                if (MapsetBanners.TryGetValue(key, out var existing))
                {
                    if (existing == null || existing.IsDisposed)
                    {
                        MapsetBanners[key] = banner;
                        MapsetBannerLastUsed[key] = ++BannerUseCounter;
                    }
                    else
                    {
                        if (existing != banner)
                            DisposeBanner(banner);

                        banner = existing;
                        MapsetBannerLastUsed[key] = ++BannerUseCounter;
                    }
                }
                else
                {
                    MapsetBanners.Add(key, banner);
                    MapsetBannerLastUsed[key] = ++BannerUseCounter;
                }

                foreach (var row in MapsetRows)
                    row.SetBanner(key.Directory, key.Width, key.Height, key.PreferMapsetBanner, banner);

                RemoveOldestBannerCache();
            });
        }

        private void RemoveOldestBannerCache()
        {
            while (MapsetBanners.Count > MaximumCachedBanners)
            {
                BannerKey? oldestKey = null;
                var oldestUse = long.MaxValue;
                foreach (var entry in MapsetBanners)
                {
                    if (MapsetRows.Any(row => row.UsesBanner(entry.Value)))
                        continue;

                    var lastUsed = MapsetBannerLastUsed.GetValueOrDefault(entry.Key);
                    if (lastUsed >= oldestUse)
                        continue;

                    oldestKey = entry.Key;
                    oldestUse = lastUsed;
                }

                if (oldestKey == null)
                    return;

                var key = oldestKey.Value;
                var banner = MapsetBanners[key];
                MapsetBanners.Remove(key);
                MapsetBannerLastUsed.Remove(key);
                DisposeBanner(banner);
            }
        }

        private static void DisposeBanner(Texture2D banner)
        {
            if (banner == null || banner == UserInterface.DefaultBanner || banner.IsDisposed)
                return;

            GameBase.Game.ScheduleRenderTargetDraw(() =>
            {
                if (!banner.IsDisposed)
                    banner.Dispose();
            });
        }

        private void OnModsChanged(object? sender, ModsChangedEventArgs args) => AddScheduledUpdate(() =>
        {
            if (IsDisposed)
                return;

            if (UsesSingleDifficultyRows)
                UpdateDifficultyStatWidths(Mapsets.SelectMany(mapset => mapset.Maps), true);
            else
                UpdateDifficultyStatWidths(ExpandedMapset?.Maps!, false);

            foreach (var row in MapsetRows)
            {
                if (row.Visible)
                    row.RefreshDynamicContent();
            }

            foreach (var row in DifficultyRows)
            {
                if (row.Visible)
                    row.RefreshDynamicContent();
            }
        });

        private void OnOnlineGradeChanged(Map map) => AddScheduledUpdate(() =>
        {
            if (IsDisposed)
                return;

            foreach (var row in DifficultyRows)
            {
                if (row.Visible && row.Item.Difficulty == map)
                    row.RefreshDynamicContent();
            }

            if (!UsesSingleDifficultyRows)
                return;

            foreach (var row in MapsetRows)
            {
                if (row.Visible && row.Item.Mapset?.Maps.Contains(map) == true)
                    row.RefreshDynamicContent();
            }
        });

        private void UpdateDifficultyStatWidths(IEnumerable<Map> source, bool forceTimingStats)
        {
            var maps = source as IReadOnlyList<Map> ?? source?.ToList();
            if (maps == null || maps.Count == 0)
                return;

            var font = FontManager.GetWobbleFont(DifficultyConfig.Font);
            var previousFontSize = font.FontSize;
            var renderScale = Math.Max(1f, Math.Max(Wobble.Window.WindowManager.ScreenScale.X, Wobble.Window.WindowManager.ScreenScale.Y));
            font.FontSize = DifficultyConfig.DifficultyStatFontSize * renderScale;

            try
            {
                ShowDifficultyTimingStats = forceTimingStats ||
                                            MapsetRow.HasVariousSongLengths(maps) ||
                                            maps.Select(DifficultyRow.GetBpmStatText).Distinct().Count() > 1;

                var longNoteValueWidth = (float) Math.Ceiling(font.Store.MeasureString(GetLongestStatText(maps, DifficultyRow.GetLongNoteStatText)).X) / renderScale;

                DifficultyLongNoteStatWidth = DifficultyConfig.DifficultyStatIconSize + DifficultyConfig.DifficultyStatItemGap + (float) Math.Ceiling(longNoteValueWidth);

                if (ShowDifficultyTimingStats)
                {
                    var durationValueWidth = (float) Math.Ceiling(font.Store.MeasureString(GetLongestStatText(maps, DifficultyRow.GetDurationStatText)).X) / renderScale;
                    DifficultyDurationStatWidth = DifficultyConfig.DifficultyStatIconSize + DifficultyConfig.DifficultyStatItemGap + (float) Math.Ceiling(durationValueWidth);

                    var bpmValueWidth = (float) Math.Ceiling(font.Store.MeasureString(
                        GetLongestStatText(maps, DifficultyRow.GetBpmStatText)).X) / renderScale;
                    DifficultyBpmStatWidth = DifficultyConfig.DifficultyStatIconSize + DifficultyConfig.DifficultyStatItemGap + (float) Math.Ceiling(bpmValueWidth);
                }
            }
            finally
            {
                font.FontSize = previousFontSize;
            }
        }

        /// <summary>
        ///     Finds the widest formatted numeric value without measuring every map in the library
        /// </summary>
        private static string GetLongestStatText(IReadOnlyList<Map> maps, Func<Map, string> selector)
        {
            var longest = "";
            for (var i = 0; i < maps.Count; i++)
            {
                var value = selector(maps[i]);
                if (value.Length > longest.Length)
                    longest = value;
            }

            return longest;
        }

        private static Texture2D CreateRowBackground(SkinV2SelectionRowConfig config)
        {
            var margin = (int)Math.Ceiling(config.CornerRadius);
            var textureSize = Math.Max(2, margin * 2 + 2);

            return RoundedRectTextureCache.Get(textureSize, textureSize, config.CornerRadius);
        }

        internal bool IsSelected(SelectionListEntry entry) => entry.IsDifficulty ? entry.Difficulty == SelectedMap : entry.Mapset == SelectedMapset;

        internal bool IsInteractive(SelectionListEntry entry) =>
            !entry.IsDifficulty || !UsesSingleDifficultyRows && entry.Mapset == ExpandedMapset && Expansions[entry.Mapset].Animation == null;

        internal void ShowContextMenu(SelectionListEntry entry)
        {
            if (CanInteractWithPointer && IsInteractive(entry))
                ShowMenu(entry);
        }

        internal void Select(SelectionListEntry entry)
        {
            if (!CanInteract || !IsInteractive(entry))
                return;

            if ((entry.IsDifficulty || UsesSingleDifficultyRows) && IsSelected(entry))
            {
                StartSelectedMap();
                return;
            }

            if (entry.IsDifficulty)
            {
                SelectMap(entry.Difficulty);
                if (entry.Difficulty == SelectedMap)
                    ScrollTo(GetSelectedScrollPosition(), Config.ScrollMilliseconds);
            }
            else if (UsesSingleDifficultyRows)
            {
                var map = entry.Mapset.Maps.FirstOrDefault();
                if (map != null)
                    SelectMap(map);

                if (map == SelectedMap)
                    ScrollTo(GetSelectedScrollPosition(), Config.ScrollMilliseconds);
            }
            else if (entry.Mapset == SelectedMapset)
            {
                if (ExpandedMapset != entry.Mapset)
                {
                    AddScheduledUpdate(() =>
                    {
                        if (!IsDisposed && CanInteract)
                            TryExpandSelectedMapset();
                    });
                }
                else
                    ScrollTo(GetSelectedScrollPosition(), Config.ScrollMilliseconds);
            }
            else
                SelectMapset(entry.Mapset);
        }

        protected override PoolableSprite<SelectionListEntry> CreateObject(SelectionListEntry item, int index) =>
            item.IsDifficulty
                ? new DifficultyRow(this, item, index)
                : new MapsetRow(this, item, index);

        /// <summary>
        ///     Gets a mapset's current vertical position, including expanded difficulties above it
        /// </summary>
        protected override float GetItemOffset(int index)
        {
            var offset = TopContentInset + (float)index * (MapsetRowHeight + Config.Gap);
            foreach (var expansion in Expansions.Values)
            {
                if (expansion.MapsetIndex < index)
                    offset += expansion.Height;
            }

            return offset;
        }

        /// <summary>
        ///     Refreshes the visible row pool after scrolling changes the viewport
        /// </summary>
        protected override void HandlePoolShifting()
        {
            var minimumStride = Math.Max(1, Math.Min(MapsetRowHeight, DifficultyConfig.Height) + Config.Gap);
            var overscan = Math.Max(2, Config.OverscanRows) / 2 * minimumStride;
            if (Math.Abs(ContentContainer.Y - LastVisibleRowsScrollY) < overscan / 2f)
                return;

            RefreshVisibleRows();
        }

        /// <summary>
        ///     Finds the mapset at or immediately above a vertical content position
        /// </summary>
        private int FindMapsetAtOffset(float offset)
        {
            var low = 0;
            var high = Mapsets.Count - 1;

            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                if (GetItemOffset(middle) <= offset)
                    low = middle + 1;
                else
                    high = middle - 1;
            }

            return Math.Max(0, high);
        }

        /// <summary>
        ///     Updates the scrollable height and each rows's expansion
        /// </summary>
        public override void RecalculateContainerHeight(bool usePoolCount = false)
        {
            var contentHeight = Math.Max(0, (float)Mapsets.Count * (MapsetRowHeight + Config.Gap) - Config.Gap);
            foreach (var expansion in Expansions.Values)
            {
                contentHeight += expansion.TargetHeight;
                var overlap = MapsetConfig.CornerRadius;
                expansion.Viewport.Y = GetItemOffset(expansion.MapsetIndex) + MapsetRowHeight - overlap;
                expansion.Viewport.Width = Width;
                expansion.Viewport.Height = overlap + Math.Max(0, expansion.Height);
                expansion.Viewport.Visible = expansion.Height > 0;

                var contentWidth = V2Scrollbar.GetContentWidth(this);
                var backgroundWidth = Math.Max(1, Math.Min(MapsetConfig.Width, contentWidth) - 1);
                expansion.Background.Position = new ScalableVector2(contentWidth - backgroundWidth, 0);
                expansion.Background.Size = new ScalableVector2(backgroundWidth, expansion.Viewport.Height);
            }

            ContentContainer.Height = Math.Max(Height, TopContentInset + contentHeight);
        }

        private Mapset FindMapset(Map selected) => (selected == null ? null : Mapsets.Find(set => set.Maps.Contains(selected)))!;

        private int FindMapsetIndex(Mapset mapset) => mapset != null && MapsetIndices.TryGetValue(mapset, out var index) ? index : -1;

        private float GetExpandedMapsetHeight(Mapset mapset) =>
            mapset.Maps.Count * (DifficultyConfig.Height + Config.Gap) + Config.Gap;

        /// <summary>
        ///     Starts opening the selected mapset and closes the previous one
        /// </summary>
        private void SetExpandedMapset(Mapset mapset, bool animate = true)
        {
            ClearExpansions();
            ExpandedMapset = mapset;
            UpdateDifficultyStatWidths(mapset?.Maps!, false);

            if (mapset != null)
            {
                var targetHeight = GetExpandedMapsetHeight(mapset);
                Expansions.Add(mapset, new MapsetExpansion(MapsetIndices[mapset], targetHeight, ContentContainer,
                    SkinV2Color.Parse(Config.ExpandedMapsetBackgroundColor), DifficultyConfig.CornerRadius)
                {
                    Height = animate ? 0 : targetHeight,
                    Animation = animate
                        ? new Animation(AnimationProperty.Height, Easing.OutCubic, 0, targetHeight, ExpansionAnimationMilliseconds)
                        : null!
                });
            }

            RecalculateContainerHeight();
        }

        /// <summary>
        ///     Removes all expansion state and returns pooled rows to the main content container
        /// </summary>
        private void ClearExpansions()
        {
            Pool?.ForEach(row => row.Parent = ContentContainer);
            foreach (var expansion in Expansions.Values)
                expansion.Viewport.Destroy();

            Expansions.Clear();
        }

        /// <summary>
        ///     Reveals difficulty rows while the selected mapset opens
        /// </summary>
        private void UpdateExpansions(GameTime gameTime)
        {
            if (ExpandedMapset == null || !Expansions.TryGetValue(ExpandedMapset, out var expansion) || expansion.Animation == null)
                return;

            expansion.Height = expansion.Animation.PerformInterpolation(gameTime);
            if (expansion.Animation.Done)
            {
                expansion.Height = expansion.Animation.End;
                expansion.Animation = null!;
            }

            RecalculateContainerHeight();
            RefreshVisibleRows();
        }

        /// <summary>
        ///     Parents a pooled row to the main list or its mapset's clipped difficulty area
        /// </summary>
        internal void AttachRow(SelectionListRow row)
        {
            row.Parent = row is DifficultyRow ? Expansions[row.Item.Mapset].Viewport : ContentContainer;
            PositionRow(row);
        }

        /// <summary>
        ///     Positions a mapset or difficulty row during the reveal
        /// </summary>
        private void PositionRow(SelectionListRow row)
        {
            var alpha = 1f;
            if (row is DifficultyRow)
            {
                var expansion = Expansions[row.Item.Mapset];
                var offset = row.Item.DifficultyIndex * (DifficultyConfig.Height + Config.Gap);
                alpha = MathHelper.Clamp((expansion.Height - offset) / (DifficultyConfig.Height + Config.Gap), 0, 1);
                row.Y = MapsetConfig.CornerRadius + Config.Gap + offset - DifficultyConfig.Height * (1 - alpha);
            }
            else
                row.Y = GetItemOffset(row.Index);

            if (row.Alpha != alpha)
                row.Alpha = alpha;
        }

        /// <summary>
        ///     Gets the scroll position that centers the selected mapset or visible difficulty
        /// </summary>
        private float GetSelectedScrollPosition()
        {
            var index = FindMapsetIndex(SelectedMapset);
            if (index < 0)
                return 0;

            var offset = GetItemOffset(index);
            var height = MapsetRowHeight;
            var difficulty = ExpandedMapset == SelectedMapset ? SelectedMapset.Maps.IndexOf(SelectedMap) : -1;
            if (difficulty >= 0)
            {
                offset += MapsetRowHeight + Config.Gap + difficulty * (DifficultyConfig.Height + Config.Gap);
                height = DifficultyConfig.Height;
            }

            return MathHelper.Clamp(Height / 2f - offset - height / 2f, Math.Min(0, Height - ContentContainer.Height), 0);
        }

        /// <summary>
        ///     Stops scroll animation and applies a scroll position immediately
        /// </summary>
        private void SetScrollImmediately(float y)
        {
            ContentContainer.ClearAnimations();
            ContentContainer.Y = TargetY = PreviousTargetY = PreviousContentContainerY = y;
        }

        private void OnSizeChanged(object? sender, ScalableVector2 size)
        {
            if (IsInitialized && !IsDisposed && ContentContainer.Parent == ContentViewport)
                RefreshPool();
        }

        /// <summary>
        ///     Recalculates pool capacity and visible rows after the list size changes
        /// </summary>
        private void RefreshPool()
        {
            ContentContainer.Width = Width;
            var overscanRows = Math.Max(2, Config.OverscanRows) + 2;
            MapsetPoolCapacity = Math.Max(1, (int) Math.Ceiling(Height / Math.Max(1, MapsetRowHeight + Config.Gap)) + overscanRows);
            DifficultyPoolCapacity = Math.Max(1, (int) Math.Ceiling(Height / Math.Max(1, DifficultyConfig.Height + Config.Gap)) + overscanRows);
            PoolSize = MapsetPoolCapacity + DifficultyPoolCapacity;
            
            RecalculateContainerHeight();

            // Resize may make the previous scroll offset invalid. Stop the old animation before clamping
            SetScrollImmediately(MathHelper.Clamp(ContentContainer.Y, Math.Min(0, Height - ContentContainer.Height), 0));
            RefreshVisibleRows(true);
        }

        /// <summary>
        ///     Finds the rows needed at the current scroll position, as well as the ones that might be above and below the screen
        /// </summary>
        private void CollectVisibleRows()
        {
            VisibleEntries.Clear();
            if (Mapsets.Count == 0)
                return;

            var minimumStride = Math.Max(1, Math.Min(MapsetRowHeight, DifficultyConfig.Height) + Config.Gap);
            var overscan = Math.Max(2, Config.OverscanRows) / 2 * minimumStride;
            var top = -ContentContainer.Y - overscan;
            var bottom = -ContentContainer.Y + Height + overscan;
            var firstMapset = FindMapsetAtOffset(top);

            for (var i = firstMapset; i < Mapsets.Count; i++)
            {
                var offset = GetItemOffset(i);
                if (offset > bottom)
                    break;

                if (offset + MapsetRowHeight >= top)
                    VisibleEntries.Add(AvailableItems[i]);

                if (!Expansions.TryGetValue(Mapsets[i], out var expansion) || expansion.Viewport.Height <= 0)
                    continue;

                var groupTop = expansion.Viewport.Y;
                if (groupTop > bottom || groupTop + expansion.Viewport.Height < top)
                    continue;

                var stride = DifficultyConfig.Height + Config.Gap;
                var difficultyTop = groupTop + MapsetConfig.CornerRadius + Config.Gap;

                var first = Math.Max(0, (int)Math.Floor((top - difficultyTop) / stride));
                var last = Math.Min(Mapsets[i].Maps.Count - 1, 
                    (int)Math.Ceiling(Math.Min(expansion.Height, bottom - difficultyTop + DifficultyConfig.Height) / stride) - 1);

                for (var difficulty = first; difficulty <= last; difficulty++)
                    VisibleEntries.Add(new SelectionListEntry(Mapsets[i], difficulty));
            }
        }

        /// <summary>
        ///     Reuses pooled rows for the collected entries and removes rows that are no longer visible
        /// </summary>
        private void RefreshVisibleRows(bool force = false)
        {
            LastVisibleRowsScrollY = ContentContainer.Y;
            CollectVisibleRows();

            var unchanged = !force && VisibleRowCount == VisibleEntries.Count;
            for (var i = 0; unchanged && i < VisibleEntries.Count; i++)
                unchanged = Pool[i].Item.HasSameItem(VisibleEntries[i]);

            if (unchanged)
            {
                for (var i = 0; i < VisibleEntries.Count; i++)
                    PositionRow((SelectionListRow)Pool[i]);

                return;
            }

            ReusableMapsetRows.Clear();
            ReusableMapsetRows.AddRange(MapsetRows);
            ReusableDifficultyRows.Clear();
            ReusableDifficultyRows.AddRange(DifficultyRows);

            ActiveRows.Clear();
            for (var i = 0; i < VisibleEntries.Count; i++)
                ActiveRows.Add(null!);

            // Preserve rows already bound to the same entry so width and selection animations keep running
            for (var i = 0; i < VisibleEntries.Count; i++)
            {
                var item = VisibleEntries[i];
                SelectionListRow row = item.IsDifficulty
                    ? TakeMatchingRow(ReusableDifficultyRows, item)
                    : TakeMatchingRow(ReusableMapsetRows, item);

                ActiveRows[i] = row;
                if (!force && row != null)
                {
                    row.SetActive(true);
                    AttachRow(row);
                }
            }

            for (var i = 0; i < VisibleEntries.Count; i++)
            {
                if (ActiveRows[i] != null)
                    continue;

                var item = VisibleEntries[i];
                if (item.IsDifficulty)
                {
                    ActiveRows[i] = ReusableDifficultyRows.Count > 0
                        ? TakeFirst(ReusableDifficultyRows)
                        : CreateDifficultyRow(item);
                }
                else
                {
                    ActiveRows[i] = ReusableMapsetRows.Count > 0
                        ? TakeFirst(ReusableMapsetRows)
                        : CreateMapsetRow(item);
                }

                if (!force)
                {
                    ActiveRows[i].SetActive(true);
                    ActiveRows[i].UpdateContent(item, MapsetIndices[item.Mapset]);
                }
            }

            if (force)
            {
                for (var i = 0; i < ActiveRows.Count; i++)
                {
                    var item = VisibleEntries[i];
                    var row = ActiveRows[i];
                    row.SetActive(true);
                    row.UpdateContent(item, MapsetIndices[item.Mapset]);
                }
            }

            DeactivateRows(ReusableMapsetRows);
            DeactivateRows(ReusableDifficultyRows);

            TrimPool(MapsetRows, ReusableMapsetRows, MapsetPoolCapacity);
            TrimPool(DifficultyRows, ReusableDifficultyRows, DifficultyPoolCapacity);

            Pool ??= new List<PoolableSprite<SelectionListEntry>>();
            Pool.Clear();
            var poolCount = MapsetRows.Count + DifficultyRows.Count;
            if (Pool.Capacity < poolCount)
                Pool.Capacity = poolCount;

            Pool.AddRange(ActiveRows);
            Pool.AddRange(ReusableMapsetRows);
            Pool.AddRange(ReusableDifficultyRows);

            VisibleRowCount = VisibleEntries.Count;
        }

        private T TakeMatchingRow<T>(List<T> rows, SelectionListEntry item) where T : SelectionListRow
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (!rows[i].Visible || !rows[i].Item.HasSameItem(item))
                    continue;

                var row = rows[i];
                rows.RemoveAt(i);
                return row;
            }

            return null!;
        }

        private static T TakeFirst<T>(List<T> rows)
        {
            var row = rows[0];
            rows.RemoveAt(0);

            return row;
        }

        private MapsetRow CreateMapsetRow(SelectionListEntry item)
        {
            var row = new MapsetRow(this, item, MapsetIndices[item.Mapset])
            {
                DestroyIfParentIsNull = false
            };
            MapsetRows.Add(row);
            AddContainedDrawable(row);

            return row;
        }

        private DifficultyRow CreateDifficultyRow(SelectionListEntry item)
        {
            var row = new DifficultyRow(this, item, MapsetIndices[item.Mapset])
            {
                DestroyIfParentIsNull = false
            };
            DifficultyRows.Add(row);
            AddContainedDrawable(row);

            return row;
        }

        private void DeactivateRows<T>(List<T> rows) where T : SelectionListRow
        {
            foreach (var row in rows)
            {
                row.SetActive(false);
                row.Parent = ContentContainer;
            }
        }

        private static void TrimPool<T>(List<T> pool, List<T> inactiveRows, int capacity)
            where T : SelectionListRow
        {
            while (pool.Count > capacity && inactiveRows.Count > 0)
            {
                var row = inactiveRows[^1];
                inactiveRows.RemoveAt(inactiveRows.Count - 1);
                pool.Remove(row);
                row.Destroy();
            }
        }

        /// <summary>
        ///     Stores the height and clipping viewport for one expanded difficulty group
        /// </summary>
        private sealed class MapsetExpansion
        {
            public HorizontalClippingContainer Viewport { get; }
            public NineSliceSprite Background { get; }
            public int MapsetIndex { get; }
            public float TargetHeight { get; }
            public float Height { get; set; }
            public Animation Animation { get; set; } = null!;

            public MapsetExpansion(int mapsetIndex, float targetHeight, Container parent, Color backgroundColor, float cornerRadius)
            {
                MapsetIndex = mapsetIndex;
                TargetHeight = targetHeight;
                Viewport = new HorizontalClippingContainer
                {
                    Parent = parent,
                    Visible = false,
                    UpdateWhenInvisible = false
                };
                var margin = (int)Math.Ceiling(cornerRadius);
                var textureSize = Math.Max(2, margin * 2 + 2);
                Background = new NineSliceSprite
                {
                    Parent = Viewport,
                    Image = RoundedRectTextureCache.Get(textureSize, textureSize, new RoundedRectCornerRadii(0, 0, cornerRadius, cornerRadius)),
                    Margins = new SliceMargins(margin),
                    Tint = backgroundColor,
                    UsePreviousSpriteBatchOptions = true
                };

                parent.Children.Remove(Viewport);
                parent.Children.Insert(0, Viewport);
            }
        }

        public override void Destroy()
        {
            ModManager.ModsChanged -= OnModsChanged;
            OnlineManager.OnlineGradeChanged -= OnOnlineGradeChanged;

            PendingBanners.Clear();
            SizeChanged -= OnSizeChanged;
            base.Destroy();

            MapsetSurfaceCache.Dispose();
            SingleDifficultyMapsetSurfaceCache.Dispose();
            PartialBannerCache.Dispose();

            foreach (var banner in MapsetBanners.Values.Distinct())
                DisposeBanner(banner);

            MapsetBanners.Clear();
            MapsetBannerLastUsed.Clear();
        }

        internal readonly record struct BannerKey(string Directory, int Width, int Height, bool PreferMapsetBanner);
    }
}
