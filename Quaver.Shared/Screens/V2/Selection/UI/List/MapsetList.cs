using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics.Backgrounds;
using Quaver.Shared.Graphics.Containers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble;
using Wobble.Bindables;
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
    internal sealed class MapsetList : PoolableScrollContainer<SelectionListEntry>
    {
        private const int ExpansionAnimationMilliseconds = 240;
        private const int BottomPinAnimationMilliseconds = 300;
        private const int TopPinSettleMilliseconds = 200;
        private const int MaximumCachedBanners = 64;

        internal SkinV2SelectionListConfig Config { get; }
        internal SkinV2SelectionMapsetRowConfig MapsetConfig { get; }
        internal SkinV2SelectionRowConfig DifficultyConfig { get; }
        private Texture2D MapsetBackground { get; }
        private Texture2D DifficultyBackground { get; }
        private Func<bool> CanHandleInput { get; }
        private Func<bool> CanHandlePointerInput { get; }
        private Action<Mapset> SelectMapset { get; }
        private Action<Map> SelectMap { get; }
        private Action StartSelectedMap { get; }
        private Action<SelectionListEntry> ShowMenu { get; }
        private ScrollingRowsViewport ScrollingViewport { get; }
        private Container ScrollingOrigin { get; }
        private HorizontalClippingContainer BottomInlineViewport { get; }
        private Container PinnedRows { get; }
        private HorizontalClippingContainer PinnedDifficulties { get; }
        private HorizontalClippingContainer UpperPinnedDifficulties { get; }
        private HorizontalClippingContainer LowerPinnedDifficulties { get; }
        private NineSliceSprite PinnedDifficultyBackground { get; }
        private PinLayout CurrentPin { get; set; }
        private float LastTopScrollProgress { get; set; }
        private Animation TopPinSettleAnimation { get; set; }
        private float BottomPinProgress { get; set; }
        private Animation BottomPinAnimation { get; set; }
        private List<Mapset> Mapsets { get; set; } = new();
        private Map SelectedMap { get; set; }
        private Mapset SelectedMapset { get; set; }
        private Mapset ExpandedMapset { get; set; }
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
        internal bool CanInteract => IsInitialized && CanHandleInput() && AvailableItems.Count > 0;
        internal bool CanInteractWithPointer => CanInteract && CanHandlePointerInput();
        internal float DifficultyLongNoteStatWidth { get; private set; }
        internal float DifficultyDurationStatWidth { get; private set; }
        internal float DifficultyBpmStatWidth { get; private set; }
        internal bool ShowDifficultyTimingStats { get; private set; }

        internal event Action Scrolled;
        protected override bool AutomaticallyShiftPool => false;

        internal MapsetList(SkinV2SelectionListConfig config, SkinV2SelectionMapsetRowConfig mapsetConfig, SkinV2SelectionRowConfig difficultyConfig,
            Func<bool> canHandleInput, Func<bool> canHandlePointerInput, Action<Mapset> selectMapset, Action<Map> selectMap, Action startSelectedMap, Action<SelectionListEntry> showMenu)
            : base(new List<SelectionListEntry>(), 1, 0, new ScalableVector2(1, 1), new ScalableVector2(1, 1))
        {
            Config = config;
            MapsetConfig = mapsetConfig;

            MapsetBackground = CreateRowBackground(mapsetConfig);
            MapsetSurfaceCache = new MapsetRowSurfaceCache(mapsetConfig, mapsetConfig.Height, MapsetLeftBorderWidth);
            SingleDifficultyMapsetSurfaceCache = new MapsetRowSurfaceCache(mapsetConfig, config.SingleDifficultyRowHeight, MapsetLeftBorderWidth);
            PartialBannerCache = new RoundedTextureCache(mapsetConfig.PartialBannerWidth, mapsetConfig.PartialBannerHeight, mapsetConfig.PartialBannerCornerRadius, true);

            DifficultyConfig = difficultyConfig;
            DifficultyBackground = difficultyConfig.CornerRadius == mapsetConfig.CornerRadius ? MapsetBackground : CreateRowBackground(difficultyConfig);

            CanHandleInput = canHandleInput;
            CanHandlePointerInput = canHandlePointerInput;
            SelectMapset = selectMapset;
            SelectMap = selectMap;
            StartSelectedMap = startSelectedMap;
            ShowMenu = showMenu;

            ScrollingViewport = new ScrollingRowsViewport { Parent = ContentViewport };
            ScrollingOrigin = new Container { Parent = ScrollingViewport, UsePreviousSpriteBatchOptions = true };
            ContentContainer.Parent = ScrollingOrigin;
            BottomInlineViewport = new HorizontalClippingContainer
            {
                Parent = ContentContainer,
                Visible = false,
                UpdateWhenInvisible = false
            };
            PinnedRows = new HorizontalClippingContainer
            {
                Parent = ContentViewport,
                Visible = false,
                UpdateWhenInvisible = false,
                UsePreviousSpriteBatchOptions = true
            };
            PinnedDifficultyBackground = CreateDifficultyBackground(PinnedRows);
            PinnedDifficulties = new HorizontalClippingContainer { Parent = PinnedRows };
            UpperPinnedDifficulties = new HorizontalClippingContainer { Parent = PinnedDifficulties, UpdateWhenInvisible = false };
            LowerPinnedDifficulties = new HorizontalClippingContainer { Parent = PinnedDifficulties, UpdateWhenInvisible = false };

            CapturesMouseWheelInput = true;
            ScrollSpeed = config.ScrollSpeed;
            TimeToCompleteScroll = config.ScrollMilliseconds;
            EasingType = Easing.OutQuint;

            V2Scrollbar.Apply(this, config.ScrollbarWidth, SkinV2Color.Parse(config.ScrollbarColor), SkinV2Color.Parse(config.ScrollbarTrackColor), config.ScrollbarWidth / 2f);
            SizeChanged += OnSizeChanged;
            ModManager.ModsChanged += OnModsChanged;
            ConfigManager.PinSelectedMapInSongSelect.ValueChanged += OnPinSettingChanged;
        }

        public override void Update(GameTime gameTime)
        {
            if (!IsInitialized)
                return;

            InputEnabled = CanInteract;
            var previousTargetY = TargetY;
            base.Update(gameTime);
            if (ContentContainer.Y > 0 && ContentContainer.Height > Height)
                Scrollbar.Y = Scrollbar.Height - Height;
            else if (Scrollbar.Y > 0)
                Scrollbar.Y = 0;

            var userScrolled = MouseManager.IsScrolling || IsScrollbarDragging || IsMiddleMouseDragging ||
                               KeyboardManager.IsUniqueKeyPress(Keys.PageUp) || KeyboardManager.IsUniqueKeyPress(Keys.PageDown);
            userScrolled &= Math.Abs(TargetY - previousTargetY) > 0.001f;
            var expansionChanged = UpdateExpansions(gameTime);
            var pin = ResolvePinLayout(gameTime);
            if (expansionChanged || pin != CurrentPin || Math.Abs(ContentContainer.Y - LastVisibleRowsScrollY) >= RowOverscan / 2f)
                RefreshVisibleRows(pin, expansionChanged: expansionChanged);

            if (userScrolled)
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

        internal void Initialize(ScalableVector2 viewportSize, List<Mapset> mapsets, Map selected, bool usesSingleDifficultyRows, ViewState viewState = null)
        {
            if (IsInitialized)
                throw new InvalidOperationException("The mapset list has already been initialized.");

            Size = viewportSize;
            SetMapsets(mapsets, selected, usesSingleDifficultyRows, viewState);
            IsInitialized = true;
        }

        internal void SetMapsets(List<Mapset> mapsets, Map selected, bool usesSingleDifficultyRows, ViewState viewState = null)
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
            ExpandedMapset = null;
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
                SetScrollImmediately(ClampScrollPosition(viewState.ScrollY));
            else
                SetScrollImmediately(GetSelectedScrollPosition());
            RefreshPool();
        }

        internal void SetSelectedMap(Map selected, bool animate, bool expand = true, bool followDifficulty = false)
        {
            var mapset = FindMapset(selected);
            var targetExpandedMapset = UsesSingleDifficultyRows
                ? null
                : expand
                    ? mapset
                    : ExpandedMapset != null && Mapsets.Contains(ExpandedMapset) ? ExpandedMapset : null;

            if (SelectedMap == selected && (UsesSingleDifficultyRows || ExpandedMapset == targetExpandedMapset))
                return;

            var previousMapset = SelectedMapset;
            var targetIndex = FindMapsetIndex(mapset);
            var offsetBefore = animate && targetIndex >= 0 ? GetMapsetViewportOffset(targetIndex, CurrentPin) : 0;

            SelectedMap = selected;
            SelectedMapset = mapset;
            if (previousMapset != SelectedMapset)
            {
                ResetTopPin();
                ResetBottomPin();
            }

            if (!UsesSingleDifficultyRows && ExpandedMapset != targetExpandedMapset)
                SetExpandedMapset(targetExpandedMapset);

            if (animate && previousMapset == SelectedMapset && CurrentPin.ScrollsTallGroup)
            {
                RefreshVisibleRows();
                if (followDifficulty)
                    ScrollTo(GetSelectedScrollPosition(), Math.Min(Config.ScrollMilliseconds, 180));
                return;
            }

            if (animate)
                ScrollToSelection(targetIndex, offsetBefore);
            else
            {
                SetScrollImmediately(GetSelectedScrollPosition());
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
            var offsetBefore = selectedIndex >= 0 ? GetMapsetViewportOffset(selectedIndex, CurrentPin) : 0;

            SetExpandedMapset(SelectedMapset);
            ScrollToSelection(selectedIndex, offsetBefore);
            return true;
        }

        private void ScrollToSelection(int index, float offsetBefore)
        {
            if (index >= 0)
            {
                var offsetDelta = offsetBefore - GetMapsetViewportOffset(index, ResolvePinLayout());
                // Preserve the row's starting position even when the new scroll range is smaller.
                if (Math.Abs(offsetDelta) > 0.001f)
                    SetScrollImmediately(ContentContainer.Y + offsetDelta);
            }

            RefreshVisibleRows();
            ScrollTo(GetSelectedScrollPosition(), Config.ScrollMilliseconds);
        }

        internal Texture2D GetRowBackground(SelectionListEntry entry) => entry.IsDifficulty ? DifficultyBackground : MapsetBackground;

        internal Texture2D GetCachedBanner(Mapset mapset)
        {
            if (mapset == null || string.IsNullOrEmpty(mapset.Directory))
                return null;

            var key = new BannerKey(mapset.Directory, MapsetImageWidth, MapsetImageHeight, PrefersMapsetBanner);
            if (!MapsetBanners.TryGetValue(key, out var banner))
                return null;

            if (banner == null || banner.IsDisposed)
            {
                MapsetBanners.Remove(key);
                MapsetBannerLastUsed.Remove(key);
                return null;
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

            return null;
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

        private void OnModsChanged(object sender, ModsChangedEventArgs args) => AddScheduledUpdate(() =>
        {
            if (IsDisposed)
                return;

            if (UsesSingleDifficultyRows)
                UpdateDifficultyStatWidths(Mapsets.SelectMany(mapset => mapset.Maps), true);
            else
                UpdateDifficultyStatWidths(ExpandedMapset?.Maps, false);

            foreach (var row in MapsetRows)
                row.RefreshDynamicContent();

            foreach (var row in DifficultyRows)
                row.RefreshDynamicContent();
        });

        private void UpdateDifficultyStatWidths(IEnumerable<Map> source, bool forceTimingStats)
        {
            var maps = source as IReadOnlyList<Map> ?? source?.ToList();
            if (maps == null || maps.Count == 0)
                return;

            var font = FontManager.GetWobbleFont(DifficultyConfig.Font);
            var previousFontSize = font.FontSize;
            font.FontSize = DifficultyConfig.DifficultyStatFontSize;

            try
            {
                ShowDifficultyTimingStats = forceTimingStats ||
                                            MapsetRow.HasVariousSongLengths(maps) ||
                                            maps.Select(DifficultyRow.GetBpmStatText).Distinct().Count() > 1;

                var longNoteValueWidth = font.Store.MeasureString(GetLongestStatText(maps, DifficultyRow.GetLongNoteStatText)).X;
                
                DifficultyLongNoteStatWidth = DifficultyConfig.DifficultyStatIconSize + DifficultyConfig.DifficultyStatItemGap + (float) Math.Ceiling(longNoteValueWidth);
                
                if (ShowDifficultyTimingStats)
                {
                    var durationValueWidth = font.Store.MeasureString(GetLongestStatText(maps, DifficultyRow.GetDurationStatText)).X;
                    DifficultyDurationStatWidth = DifficultyConfig.DifficultyStatIconSize + DifficultyConfig.DifficultyStatItemGap + (float) Math.Ceiling(durationValueWidth);
                    
                    var bpmValueWidth = font.Store.MeasureString(
                        GetLongestStatText(maps, DifficultyRow.GetBpmStatText)).X;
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
            !entry.IsDifficulty || !UsesSingleDifficultyRows && entry.Mapset == ExpandedMapset &&
            Expansions[entry.Mapset].Animation == null && (!entry.IsPinned || entry.Difficulty == SelectedMap);

        internal bool CanInteractWithRowPointer(SelectionListRow row) =>
            CanInteractWithPointer && IsInteractive(row.Item) && row.Alpha > 0 &&
            (row.Item.IsPinned
                ? IsHovered() && PinnedRows.IsHovered()
                : ScrollingViewport.IsHovered() && (!PinnedRows.Visible || !PinnedRows.IsHovered()) &&
                  (!IsBottomInline(row.Index) || BottomInlineViewport.IsHovered()) &&
                  (row is not DifficultyRow || row.Parent.IsHovered()));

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
            var offset = (float)index * (MapsetRowHeight + Config.Gap);
            foreach (var expansion in Expansions.Values)
            {
                if (expansion.MapsetIndex < index)
                    offset += expansion.Height;
            }

            return offset;
        }

        private int RowOverscan => Math.Max(2, Config.OverscanRows) / 2 *
                                   Math.Max(1, Math.Min(MapsetRowHeight, DifficultyConfig.Height) + Config.Gap);
        private int PinnedRowsHeight => UsesSingleDifficultyRows
            ? MapsetRowHeight
            : MapsetRowHeight + DifficultyConfig.Height + 2 * Config.Gap;
        private int PinnedAreaHeight => PinnedRowsHeight + Config.Gap;
        private bool CanPinSelection => ConfigManager.PinSelectedMapInSongSelect.Value &&
                                        SelectedMapset != null && Height > PinnedAreaHeight &&
                                        (UsesSingleDifficultyRows || IsSelectedMapsetExpanded);
        private float RemainingDifficultyFraction => 1 - CurrentPin.Progress;
        private float CollapsingDifficultyStride => (DifficultyConfig.Height + Config.Gap) * RemainingDifficultyFraction;

        private PinLayout ResolvePinLayout(GameTime gameTime = null)
        {
            if (!CanPinSelection)
            {
                ResetTopPin();
                ResetBottomPin();
                return default;
            }

            var geometry = GetPinGeometry();
            if (geometry == null)
                return default;

            var transition = ResolvePinTransition(geometry.Value, gameTime);
            return ProjectPinLayout(geometry.Value, transition);
        }

        private PinGeometry? GetPinGeometry()
        {
            var mapsetIndex = MapsetIndices[SelectedMapset];
            var mapsetOffset = GetItemOffset(mapsetIndex);
            var difficultyStride = DifficultyConfig.Height + Config.Gap;
            var groupHeight = (float)MapsetRowHeight;
            var selectedBottom = mapsetOffset + groupHeight;
            var difficultyIndex = -1;
            if (!UsesSingleDifficultyRows)
            {
                if (!Expansions.TryGetValue(SelectedMapset, out var expansion) || expansion.Animation != null)
                    return null;

                difficultyIndex = SelectedMapset.Maps.IndexOf(SelectedMap);
                if (difficultyIndex < 0)
                    return null;

                groupHeight += expansion.Height - Config.Gap;
                selectedBottom += (difficultyIndex + 1) * difficultyStride;
            }

            var groupFits = groupHeight < Height;
            var bottomEdge = groupFits ? Height - selectedBottom : Height - mapsetOffset;
            var scrollY = ClampScrollPosition(ContentContainer.Y);
            var groupStride = groupHeight + (UsesSingleDifficultyRows ? Config.Gap : 2 * Config.Gap);
            return new PinGeometry(mapsetIndex, difficultyIndex, difficultyStride, groupFits, groupStride,
                mapsetOffset, scrollY, bottomEdge);
        }

        private PinTransition ResolvePinTransition(PinGeometry geometry, GameTime gameTime)
        {
            var distancePastTop = -geometry.MapsetOffset - geometry.ScrollY;
            if (distancePastTop <= 0)
            {
                if (!UsesSingleDifficultyRows && CurrentPin.Edge == PinEdge.Top && CurrentPin.MapsetIndex == geometry.MapsetIndex)
                {
                    var releaseProgress = UpdateTopPinRelease(gameTime);
                    if (releaseProgress > 0)
                        return new PinTransition(PinEdge.Top, releaseProgress, ReturningInline: true);
                }

                ResetTopPin();
                if (gameTime != null)
                    UpdateBottomPin(gameTime, geometry.ScrollY > geometry.BottomEdge ||
                                             geometry.ScrollY == geometry.BottomEdge && geometry.ScrollY > Height - ContentContainer.Height);

                return BottomPinProgress > 0 ? new PinTransition(PinEdge.Bottom, BottomPinProgress) : default;
            }

            ResetBottomPin();
            var availableDistance = -geometry.MapsetOffset + ContentContainer.Height - Height;
            if (availableDistance <= 0)
                return default;

            if (!geometry.GroupFits)
            {
                ResetTopPin();
                return new PinTransition(PinEdge.Top, 1);
            }

            var transitionDistance = UsesSingleDifficultyRows
                ? MapsetRowHeight
                : MathHelper.Clamp(geometry.GroupStride - PinnedAreaHeight, geometry.DifficultyStride, PinnedAreaHeight);
            var scrollProgress = MathHelper.Clamp(distancePastTop / Math.Min(transitionDistance, availableDistance), 0, 1);
            return new PinTransition(PinEdge.Top, GetTopPinProgress(gameTime, geometry.MapsetIndex, scrollProgress));
        }

        private PinLayout ProjectPinLayout(PinGeometry geometry, PinTransition transition)
        {
            var progress = transition.Progress;
            if (transition.Edge == PinEdge.None)
                return default;

            if (transition.Edge == PinEdge.Bottom)
                return new PinLayout(geometry.MapsetIndex, PinEdge.Bottom, progress, geometry.GroupStride * progress);

            if (transition.ReturningInline)
            {
                var shift = geometry.GroupFits
                    ? (geometry.GroupStride - PinnedAreaHeight) * progress
                    : CurrentPin.FollowingRowsShift * (progress / CurrentPin.Progress);
                return new PinLayout(geometry.MapsetIndex, PinEdge.Top, progress, shift, CollapseDifficulties: geometry.GroupFits,
                    SelectedDifficultyIndex: geometry.DifficultyIndex, ReturningInline: true,
                    InlineTop: geometry.MapsetOffset + ContentContainer.Y, ScrollsTallGroup: !geometry.GroupFits);
            }

            if (!geometry.GroupFits)
            {
                var nextMapsetTop = geometry.MapsetOffset + geometry.GroupStride + geometry.ScrollY;
                var gap = geometry.MapsetIndex + 1 < Mapsets.Count
                    ? MathHelper.Clamp(PinnedAreaHeight - nextMapsetTop, 0, Config.Gap)
                    : 0;
                return new PinLayout(geometry.MapsetIndex, PinEdge.Top, progress, geometry.DifficultyStride,
                    SelectedDifficultyIndex: geometry.DifficultyIndex, ScrollsTallGroup: true, TallFollowingGap: gap);
            }

            var followingRowsShift = GetTopPinShift(geometry.GroupStride, geometry.MapsetOffset + geometry.ScrollY, progress);
            return new PinLayout(geometry.MapsetIndex, PinEdge.Top, progress, followingRowsShift,
                CollapseDifficulties: !UsesSingleDifficultyRows, SelectedDifficultyIndex: geometry.DifficultyIndex);
        }

        private void ResetTopPin()
        {
            LastTopScrollProgress = 0;
            TopPinSettleAnimation = null;
        }

        private float GetTopPinProgress(GameTime gameTime, int mapsetIndex, float scrollProgress)
        {
            var previousScrollProgress = LastTopScrollProgress;
            LastTopScrollProgress = scrollProgress;
            if (CurrentPin.Edge != PinEdge.Top || CurrentPin.MapsetIndex != mapsetIndex)
            {
                TopPinSettleAnimation = null;
                return scrollProgress;
            }

            var progress = CurrentPin.Progress;
            if (scrollProgress != previousScrollProgress)
            {
                TopPinSettleAnimation = null;
                // Use the current visual state as the start of the remaining scroll distance.
                if (scrollProgress < previousScrollProgress)
                {
                    var scrollDrivenProgress = progress * (scrollProgress / previousScrollProgress);
                    var maxRelease = (float)(gameTime?.ElapsedGameTime.TotalMilliseconds ?? 0) / ExpansionAnimationMilliseconds;
                    return Math.Max(scrollDrivenProgress, progress - maxRelease);
                }

                return MathHelper.Lerp(progress, 1, (scrollProgress - previousScrollProgress) / (1 - previousScrollProgress));
            }

            if (gameTime == null || progress >= 1)
                return progress;

            TopPinSettleAnimation ??= new Animation(AnimationProperty.Height, Easing.OutSine, progress, 1,
                TopPinSettleMilliseconds);
            progress = TopPinSettleAnimation.PerformInterpolation(gameTime);
            if (TopPinSettleAnimation.CurrentAnimationTime < TopPinSettleAnimation.Time)
                return progress;

            TopPinSettleAnimation = null;
            return 1;
        }

        private float UpdateTopPinRelease(GameTime gameTime)
        {
            LastTopScrollProgress = 0;
            if (gameTime == null)
                return CurrentPin.Progress;

            if (TopPinSettleAnimation?.End != 0)
                TopPinSettleAnimation = new Animation(AnimationProperty.Height, Easing.InOutSine, CurrentPin.Progress, 0,
                    ExpansionAnimationMilliseconds);

            return TopPinSettleAnimation.PerformInterpolation(gameTime);
        }

        private void ResetBottomPin()
        {
            BottomPinProgress = 0;
            BottomPinAnimation = null;
        }

        private void UpdateBottomPin(GameTime gameTime, bool shouldPinAtBottom)
        {
            var target = shouldPinAtBottom ? 1f : 0f;
            if ((BottomPinAnimation?.End ?? BottomPinProgress) != target)
            {
                var duration = BottomPinAnimationMilliseconds * Math.Abs(target - BottomPinProgress);
                BottomPinAnimation = duration > 0
                    ? new Animation(AnimationProperty.Height, Easing.OutSine, BottomPinProgress, target, duration)
                    : null;
            }

            if (BottomPinAnimation == null)
                return;

            BottomPinProgress = BottomPinAnimation.PerformInterpolation(gameTime);
            if (BottomPinAnimation.CurrentAnimationTime >= BottomPinAnimation.Time)
            {
                BottomPinProgress = BottomPinAnimation.End;
                BottomPinAnimation = null;
            }
        }

        private float GetTopPinShift(float groupStride, float mapsetTop, float progress)
        {
            var shift = Math.Max(0, groupStride - PinnedAreaHeight - Config.Gap);
            if (shift > 0)
            {
                var remainingScroll = ContentContainer.Height - Height + ContentContainer.Y;
                shift = MathHelper.SmoothStep(0, shift, remainingScroll / (3 * shift)) * progress;
            }

            // Preserve the normal gap even when the shift tapers near the end of the list.
            var nextRowTop = mapsetTop + groupStride;
            var compactedGroupEnd = MathHelper.Lerp(groupStride, PinnedAreaHeight, progress);
            return Math.Max(shift, nextRowTop - compactedGroupEnd);
        }

        private float GetDisplayItemOffset(int index) => GetDisplayItemOffset(index, CurrentPin);

        private float GetDisplayItemOffset(int index, PinLayout pin) =>
            GetItemOffset(index) - (index > pin.MapsetIndex ? pin.FollowingRowsShift : 0);

        private float GetMapsetViewportOffset(int index, PinLayout pin) =>
            GetDisplayItemOffset(index, pin) + GetScrollingInset(pin);

        private float GetScrollingInset(PinLayout pin) =>
            pin.Edge == PinEdge.Bottom ? PinnedAreaHeight * pin.Progress : pin.ScrollsTallGroup ? pin.FollowingRowsShift : 0;

        private bool IsBottomInline(int index) => CurrentPin.Edge == PinEdge.Bottom && CurrentPin.MapsetIndex == index;

        private void LayoutScrollingViewport()
        {
            var progress = CurrentPin.Progress;
            var pinAtTop = CurrentPin.Edge == PinEdge.Top;
            var slideTopPanel = pinAtTop && CurrentPin.ReturningInline && !CurrentPin.CollapseDifficulties;
            float visiblePinnedHeight = PinnedRowsHeight;
            if (CurrentPin.CollapseDifficulties)
                visiblePinnedHeight += (SelectedMapset.Maps.Count - 1) * CollapsingDifficultyStride;

            var clipTop = GetScrollingInset(CurrentPin);
            if (CurrentPin.ScrollsTallGroup)
                clipTop = visiblePinnedHeight * progress + CurrentPin.TallFollowingGap;
            else if (slideTopPanel)
                clipTop = PinnedAreaHeight * progress;
            else if (pinAtTop && !CurrentPin.ReturningInline)
                clipTop = visiblePinnedHeight + Config.Gap * progress;

            PinnedRows.Visible = progress > 0;
            PinnedRows.Y = pinAtTop && !slideTopPanel ? CurrentPin.InlineTop : -visiblePinnedHeight * (1 - progress);
            PinnedDifficultyBackground.Visible = PinnedDifficulties.Visible = !UsesSingleDifficultyRows;
            PinnedDifficultyBackground.Alpha = pinAtTop && !CurrentPin.CollapseDifficulties ? progress : 1;

            var pinnedWidth = V2Scrollbar.GetContentWidth(this);
            if (PinnedRows.Width != pinnedWidth || PinnedRows.Height != visiblePinnedHeight)
                PinnedRows.Size = new ScalableVector2(pinnedWidth, visiblePinnedHeight);

            PinnedDifficulties.Y = MapsetRowHeight;
            PinnedDifficulties.Width = pinnedWidth;
            PinnedDifficulties.Height = visiblePinnedHeight - MapsetRowHeight;
            LayoutPinnedDifficultyGroups();
            var backgroundHeight = visiblePinnedHeight - MapsetRowHeight + MapsetConfig.CornerRadius;
            if (CurrentPin.ScrollsTallGroup)
            {
                var gapFraction = Config.Gap > 0 ? CurrentPin.TallFollowingGap / Config.Gap : 0;
                // Keep the bottom corners below the clip until a gap opens after the pinned row.
                backgroundHeight += (float)Math.Ceiling(DifficultyConfig.CornerRadius) * (1 - gapFraction);
            }

            LayoutDifficultyBackground(PinnedDifficultyBackground, MapsetRowHeight - MapsetConfig.CornerRadius,
                backgroundHeight);

            ScrollingViewport.Y = clipTop;
            ScrollingViewport.Width = Width;
            ScrollingViewport.Height = Height - clipTop;

            // Reserve room above the first row when the selection is pinned from the bottom.
            ScrollingOrigin.Y = GetScrollingInset(CurrentPin) - clipTop;
            if (ScrollingOrigin.Width != Width || ScrollingOrigin.Height != Height)
                ScrollingOrigin.Size = Size;

            BottomInlineViewport.Visible = CurrentPin.Edge == PinEdge.Bottom && progress < 1;
            if (BottomInlineViewport.Visible)
            {
                BottomInlineViewport.Y = GetItemOffset(CurrentPin.MapsetIndex);
                BottomInlineViewport.Width = Width;
                var difficultyHeight = Expansions.TryGetValue(SelectedMapset, out var expansion) ? expansion.Height : 0;
                // The fading header and difficulties share the space vacated by this mapset.
                BottomInlineViewport.Height = (MapsetRowHeight + difficultyHeight) * (1 - progress);
            }
        }

        private float GetPinnedDifficultyOffset(int difficultyIndex)
        {
            var offset = Config.Gap + difficultyIndex * CollapsingDifficultyStride;
            if (difficultyIndex > CurrentPin.SelectedDifficultyIndex)
                offset += (DifficultyConfig.Height + Config.Gap) * CurrentPin.Progress;

            return offset;
        }

        private void LayoutPinnedDifficultyGroups()
        {
            var selectedIndex = CurrentPin.SelectedDifficultyIndex;
            var collapsing = CurrentPin.CollapseDifficulties && RemainingDifficultyFraction > 0;
            UpperPinnedDifficulties.Visible = collapsing && selectedIndex > 0;
            LowerPinnedDifficulties.Visible = collapsing && selectedIndex + 1 < SelectedMapset.Maps.Count;
            if (!collapsing)
                return;

            UpperPinnedDifficulties.Y = Config.Gap;
            UpperPinnedDifficulties.Width = PinnedDifficulties.Width;
            UpperPinnedDifficulties.Height = selectedIndex * CollapsingDifficultyStride;
            LowerPinnedDifficulties.Y = GetPinnedDifficultyOffset(selectedIndex + 1);
            LowerPinnedDifficulties.Width = PinnedDifficulties.Width;
            LowerPinnedDifficulties.Height = (SelectedMapset.Maps.Count - selectedIndex - 1) * CollapsingDifficultyStride;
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
                if (GetDisplayItemOffset(middle) <= offset)
                    low = middle + 1;
                else
                    high = middle - 1;
            }

            return Math.Max(0, high);
        }

        /// <summary>
        ///     Updates the scroll bounds without changing the displayed row positions
        /// </summary>
        public override void RecalculateContainerHeight(bool usePoolCount = false)
        {
            var contentHeight = Math.Max(0, (float)Mapsets.Count * (MapsetRowHeight + Config.Gap) - Config.Gap);
            foreach (var expansion in Expansions.Values)
            {
                contentHeight += expansion.TargetHeight;
                if (ConfigManager.PinSelectedMapInSongSelect.Value &&
                    expansion.MapsetIndex == Mapsets.Count - 1 && Height > PinnedAreaHeight &&
                    MapsetRowHeight + expansion.TargetHeight - Config.Gap >= Height)
                {
                    // Leave room to align the last difficulty with the pinned panel.
                    contentHeight += Height - PinnedRowsHeight;
                }
            }

            ContentContainer.Height = Math.Max(Height, contentHeight);
        }

        private float GetDisplayExpansionHeight(MapsetExpansion expansion)
        {
            if (expansion.MapsetIndex != CurrentPin.MapsetIndex)
                return expansion.Height;
            if (CurrentPin.CollapseDifficulties)
                return 0;

            return CurrentPin.ReturningInline || CurrentPin.ScrollsTallGroup
                ? expansion.Height
                : expansion.Height * (1 - CurrentPin.Progress);
        }

        private void LayoutExpansion(MapsetExpansion expansion)
        {
            var height = GetDisplayExpansionHeight(expansion);
            var inBottomViewport = IsBottomInline(expansion.MapsetIndex);
            var parent = inBottomViewport ? BottomInlineViewport : ContentContainer;
            if (expansion.Viewport.Parent != parent)
            {
                expansion.Viewport.Parent = parent;
                parent.Children.Remove(expansion.Viewport);
                parent.Children.Insert(0, expansion.Viewport);
            }

            expansion.Viewport.Y = (inBottomViewport ? 0 : GetItemOffset(expansion.MapsetIndex)) +
                                   MapsetRowHeight - MapsetConfig.CornerRadius;
            var scrollsTallGroup = CurrentPin.ScrollsTallGroup && expansion.MapsetIndex == CurrentPin.MapsetIndex;
            var rowShift = scrollsTallGroup ? CurrentPin.FollowingRowsShift : 0;
            expansion.Viewport.Width = Width;
            expansion.Viewport.Height = MapsetConfig.CornerRadius + height - rowShift;
            expansion.Viewport.Visible = height > 0;
            LayoutDifficultyBackground(expansion.Background, 0, expansion.Viewport.Height);

            if (scrollsTallGroup && CurrentPin.ReturningInline)
            {
                expansion.SelectedDifficultyViewport ??= new HorizontalClippingContainer
                {
                    Parent = expansion.Viewport,
                    UpdateWhenInvisible = false
                };
                var selectedViewport = expansion.SelectedDifficultyViewport;
                selectedViewport.Visible = true;
                selectedViewport.Y = MapsetConfig.CornerRadius + Config.Gap +
                                     CurrentPin.SelectedDifficultyIndex * (DifficultyConfig.Height + Config.Gap);
                selectedViewport.Width = Width;
                selectedViewport.Height = DifficultyConfig.Height * RemainingDifficultyFraction;
            }
            else if (expansion.SelectedDifficultyViewport != null)
                expansion.SelectedDifficultyViewport.Visible = false;
        }

        private NineSliceSprite CreateDifficultyBackground(Container parent)
        {
            var radius = DifficultyConfig.CornerRadius;
            var margin = (int)Math.Ceiling(radius);
            var textureSize = Math.Max(2, margin * 2 + 2);
            return new NineSliceSprite
            {
                Parent = parent,
                Image = RoundedRectTextureCache.Get(textureSize, textureSize, new RoundedRectCornerRadii(0, 0, radius, radius)),
                Margins = new SliceMargins(margin),
                Tint = SkinV2Color.Parse(Config.ExpandedMapsetBackgroundColor),
                UsePreviousSpriteBatchOptions = true
            };
        }

        private void LayoutDifficultyBackground(NineSliceSprite background, float y, float height)
        {
            var contentWidth = V2Scrollbar.GetContentWidth(this);
            var width = Math.Max(1, Math.Min(MapsetConfig.Width, contentWidth) - 1);
            background.X = contentWidth - width;
            background.Y = y;
            if (background.Width != width || background.Height != height)
                background.Size = new ScalableVector2(width, height);
        }

        private Mapset FindMapset(Map selected) => selected == null ? null : Mapsets.Find(set => set.Maps.Contains(selected));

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
            UpdateDifficultyStatWidths(mapset?.Maps, false);

            if (mapset != null)
            {
                var targetHeight = GetExpandedMapsetHeight(mapset);
                Expansions.Add(mapset, new MapsetExpansion(MapsetIndices[mapset], targetHeight, this)
                {
                    Height = animate ? 0 : targetHeight,
                    Animation = animate
                        ? new Animation(AnimationProperty.Height, Easing.OutCubic, 0, targetHeight, ExpansionAnimationMilliseconds)
                        : null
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
            ResetTopPin();
            ResetBottomPin();
        }

        /// <summary>
        ///     Reveals difficulty rows while the selected mapset opens
        /// </summary>
        private bool UpdateExpansions(GameTime gameTime)
        {
            if (ExpandedMapset == null || !Expansions.TryGetValue(ExpandedMapset, out var expansion) || expansion.Animation == null)
                return false;

            expansion.Height = expansion.Animation.PerformInterpolation(gameTime);
            if (expansion.Animation.Done)
            {
                expansion.Height = expansion.Animation.End;
                expansion.Animation = null;
            }

            return true;
        }

        /// <summary>
        ///     Parents a pooled row to the main list or its mapset's clipped difficulty area
        /// </summary>
        internal void AttachRow(SelectionListRow row)
        {
            if (row.Item.IsPinned && CurrentPin.CollapseDifficulties && row is DifficultyRow &&
                row.Item.DifficultyIndex != CurrentPin.SelectedDifficultyIndex)
                row.Parent = row.Item.DifficultyIndex < CurrentPin.SelectedDifficultyIndex
                    ? UpperPinnedDifficulties : LowerPinnedDifficulties;
            else
                row.Parent = row.Item.IsPinned
                    ? row is DifficultyRow ? PinnedDifficulties : PinnedRows
                    : row is DifficultyRow ? Expansions[row.Item.Mapset].Viewport : ContentContainer;

            PositionRow(row);
        }

        /// <summary>
        ///     Positions a mapset or difficulty row during the reveal
        /// </summary>
        private void PositionRow(SelectionListRow row)
        {
            var alpha = 1f;
            if (row.Item.IsPinned)
            {
                row.Y = row is DifficultyRow ? Config.Gap : 0;
                if (row is DifficultyRow && CurrentPin.CollapseDifficulties)
                {
                    if (row.Item.DifficultyIndex == CurrentPin.SelectedDifficultyIndex)
                        row.Y = GetPinnedDifficultyOffset(row.Item.DifficultyIndex);
                    else
                    {
                        var selectedIndex = CurrentPin.SelectedDifficultyIndex;
                        var aboveSelection = row.Item.DifficultyIndex < selectedIndex;
                        var firstIndex = aboveSelection ? 0 : selectedIndex + 1;
                        var count = aboveSelection ? selectedIndex : SelectedMapset.Maps.Count - firstIndex;
                        var stride = DifficultyConfig.Height + Config.Gap;
                        row.Y = (row.Item.DifficultyIndex - firstIndex - count * CurrentPin.Progress) * stride;
                        alpha = RemainingDifficultyFraction;
                    }
                }
                else if (CurrentPin.Edge == PinEdge.Top && row is DifficultyRow)
                    alpha = CurrentPin.Progress;
            }
            else if (row is DifficultyRow)
            {
                var expansion = Expansions[row.Item.Mapset];
                var offset = row.Item.DifficultyIndex * (DifficultyConfig.Height + Config.Gap);
                alpha = MathHelper.Clamp((GetDisplayExpansionHeight(expansion) - offset) / (DifficultyConfig.Height + Config.Gap), 0, 1);
                row.Y = MapsetConfig.CornerRadius + Config.Gap + offset - DifficultyConfig.Height * (1 - alpha);
                var scrollsTallGroup = CurrentPin.ScrollsTallGroup && row.Index == CurrentPin.MapsetIndex;
                var showSelectedInline = scrollsTallGroup && CurrentPin.ReturningInline &&
                                         row.Item.DifficultyIndex == CurrentPin.SelectedDifficultyIndex;
                var viewport = showSelectedInline ? expansion.SelectedDifficultyViewport : expansion.Viewport;
                if (row.Parent != viewport)
                    row.Parent = viewport;

                if (showSelectedInline)
                {
                    row.Y = -DifficultyConfig.Height * CurrentPin.Progress;
                    alpha *= RemainingDifficultyFraction;
                }
                else if (scrollsTallGroup && row.Item.DifficultyIndex > CurrentPin.SelectedDifficultyIndex)
                    row.Y -= CurrentPin.FollowingRowsShift;
            }
            else
            {
                var inBottomViewport = IsBottomInline(row.Index);
                var parent = inBottomViewport ? BottomInlineViewport : ContentContainer;
                if (row.Parent != parent)
                    row.Parent = parent;
                row.Y = inBottomViewport ? 0 : GetDisplayItemOffset(row.Index);
            }

            if (!row.Item.IsPinned && row.Index == CurrentPin.MapsetIndex &&
                (!CurrentPin.ScrollsTallGroup || row is MapsetRow))
                alpha *= row is MapsetRow && CurrentPin.Edge == PinEdge.Top && !CurrentPin.ReturningInline
                    ? 0
                    : 1 - CurrentPin.Progress;

            row.SetTransitionOpacity(alpha);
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
            var groupTop = offset;
            var difficulty = ExpandedMapset == SelectedMapset ? SelectedMapset.Maps.IndexOf(SelectedMap) : -1;
            if (difficulty >= 0)
            {
                offset += MapsetRowHeight + Config.Gap + difficulty * (DifficultyConfig.Height + Config.Gap);
                height = DifficultyConfig.Height;
            }

            var scrollY = Height / 2f - offset - height / 2f;
            if (difficulty >= 0)
            {
                var groupHeight = MapsetRowHeight + GetExpandedMapsetHeight(SelectedMapset) - Config.Gap;
                if (groupHeight < Height)
                {
                    var inset = Math.Min(1, (Height - groupHeight) / 4f);
                    scrollY = MathHelper.Clamp(scrollY, inset - groupTop, Height - groupTop - groupHeight - inset);
                }
                else if (CanPinSelection)
                    scrollY = -groupTop - difficulty * (DifficultyConfig.Height + Config.Gap);
            }

            return ClampScrollPosition(scrollY);
        }

        private float ClampScrollPosition(float y) => MathHelper.Clamp(y, Math.Min(0, Height - ContentContainer.Height), 0);

        /// <summary>
        ///     Stops scroll animation and applies a scroll position immediately
        /// </summary>
        private void SetScrollImmediately(float y)
        {
            ContentContainer.ClearAnimations();
            ContentContainer.Y = TargetY = PreviousTargetY = y;
        }

        private void OnSizeChanged(object sender, ScalableVector2 size)
        {
            if (IsInitialized && !IsDisposed && ContentContainer.Parent == ScrollingOrigin)
                RefreshPool();
        }

        private void OnPinSettingChanged(object sender, BindableValueChangedEventArgs<bool> args) => AddScheduledUpdate(() =>
        {
            if (IsInitialized && !IsDisposed)
                RefreshPool();
        });

        /// <summary>
        ///     Recalculates pool capacity and visible rows after the list size changes
        /// </summary>
        private void RefreshPool()
        {
            ContentContainer.Width = Width;
            var overscanRows = Math.Max(2, Config.OverscanRows) + 2;
            MapsetPoolCapacity = Math.Max(1, (int) Math.Ceiling(Height / Math.Max(1, MapsetRowHeight + Config.Gap)) + overscanRows);
            DifficultyPoolCapacity = Math.Max(1, (int) Math.Ceiling(Height / Math.Max(1, DifficultyConfig.Height + Config.Gap)) + overscanRows);
            
            RecalculateContainerHeight();

            // Resize may make the previous scroll offset invalid. Stop the old animation before clamping
            SetScrollImmediately(ClampScrollPosition(ContentContainer.Y));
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

            var overscan = RowOverscan;
            var contentTop = -ContentContainer.Y - ScrollingOrigin.Y;
            var top = contentTop - overscan;
            var bottom = contentTop + ScrollingViewport.Height + overscan;
            var firstMapset = FindMapsetAtOffset(top);

            for (var i = firstMapset; i < Mapsets.Count; i++)
            {
                var scrollsTallGroup = i == CurrentPin.MapsetIndex && CurrentPin.ScrollsTallGroup;
                if (!scrollsTallGroup && i == CurrentPin.MapsetIndex &&
                    (CurrentPin.Progress == 1 || CurrentPin.CollapseDifficulties ||
                     UsesSingleDifficultyRows && CurrentPin.Edge == PinEdge.Top))
                    continue;

                var offset = GetDisplayItemOffset(i);
                if (offset > bottom)
                    break;

                if ((!scrollsTallGroup || CurrentPin.ReturningInline) && offset + MapsetRowHeight >= top)
                    VisibleEntries.Add(AvailableItems[i]);

                if (!Expansions.TryGetValue(Mapsets[i], out var expansion) || !expansion.Viewport.Visible)
                    continue;

                var groupTop = expansion.Viewport.Y + (IsBottomInline(i) ? BottomInlineViewport.Y : 0);
                if (groupTop > bottom || groupTop + expansion.Viewport.Height < top)
                    continue;

                var stride = DifficultyConfig.Height + Config.Gap;
                var difficultyTop = groupTop + MapsetConfig.CornerRadius + Config.Gap;

                var first = Math.Max(0, (int)Math.Floor((top - difficultyTop) / stride));
                var rowShift = scrollsTallGroup ? CurrentPin.FollowingRowsShift : 0;
                var last = Math.Min(Mapsets[i].Maps.Count - 1, 
                    (int)Math.Ceiling(Math.Min(GetDisplayExpansionHeight(expansion), bottom - difficultyTop + DifficultyConfig.Height + rowShift) / stride) - 1);

                for (var difficulty = first; difficulty <= last; difficulty++)
                {
                    if (!scrollsTallGroup || CurrentPin.ReturningInline || difficulty != CurrentPin.SelectedDifficultyIndex)
                        VisibleEntries.Add(new SelectionListEntry(Mapsets[i], difficulty));
                }
            }

            if (PinnedRows.Visible)
            {
                VisibleEntries.Add(new SelectionListEntry(SelectedMapset, isPinned: true));
                if (UsesSingleDifficultyRows)
                    return;

                var selectedDifficulty = SelectedMapset.Maps.IndexOf(SelectedMap);
                if (CurrentPin.CollapseDifficulties && CurrentPin.Progress < 1)
                {
                    for (var i = 0; i < SelectedMapset.Maps.Count; i++)
                    {
                        if (i != selectedDifficulty)
                            VisibleEntries.Add(new SelectionListEntry(SelectedMapset, i, isPinned: true));
                    }
                }

                VisibleEntries.Add(new SelectionListEntry(SelectedMapset, selectedDifficulty, isPinned: true));
            }
        }

        /// <summary>
        ///     Reuses pooled rows for the collected entries and removes rows that are no longer visible
        /// </summary>
        private void RefreshVisibleRows(bool force = false) => RefreshVisibleRows(ResolvePinLayout(), force, expansionChanged: true);

        private void RefreshVisibleRows(PinLayout pin, bool force = false, bool expansionChanged = false)
        {
            LastVisibleRowsScrollY = ContentContainer.Y;
            var previousPin = CurrentPin;
            var pinChanged = pin != previousPin;
            CurrentPin = pin;
            if (force || (pin with { FollowingRowsShift = previousPin.FollowingRowsShift }) != previousPin)
                LayoutScrollingViewport();

            if (force || pinChanged || expansionChanged)
            {
                foreach (var expansion in Expansions.Values)
                    LayoutExpansion(expansion);
            }

            CollectVisibleRows();

            var unchanged = !force && ActiveRows.Count == VisibleEntries.Count;
            for (var i = 0; unchanged && i < VisibleEntries.Count; i++)
                unchanged = ActiveRows[i].Item.HasSameItem(VisibleEntries[i]);

            if (unchanged)
            {
                foreach (var row in ActiveRows)
                    PositionRow(row);
                return;
            }

            ReusableMapsetRows.Clear();
            ReusableMapsetRows.AddRange(MapsetRows);
            ReusableDifficultyRows.Clear();
            ReusableDifficultyRows.AddRange(DifficultyRows);

            ActiveRows.Clear();
            // Preserve rows already bound to the same entry so width and selection animations keep running
            foreach (var item in VisibleEntries)
                ActiveRows.Add(item.IsDifficulty
                    ? TakeMatchingRow(ReusableDifficultyRows, item)
                    : TakeMatchingRow(ReusableMapsetRows, item));

            for (var i = 0; i < VisibleEntries.Count; i++)
            {
                var item = VisibleEntries[i];
                var matchingRow = ActiveRows[i];
                var row = matchingRow ?? GetReusableRow(item);
                ActiveRows[i] = row;
                row.SetActive(true);
                if (force || matchingRow == null)
                    row.UpdateContent(item, MapsetIndices[item.Mapset]);
                else
                    AttachRow(row);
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
        }

        private SelectionListRow GetReusableRow(SelectionListEntry item)
        {
            if (item.IsDifficulty)
                return ReusableDifficultyRows.Count > 0 ? TakeFirst(ReusableDifficultyRows) : CreateDifficultyRow(item);

            return ReusableMapsetRows.Count > 0 ? TakeFirst(ReusableMapsetRows) : CreateMapsetRow(item);
        }

        private T TakeMatchingRow<T>(List<T> rows, SelectionListEntry item) where T : SelectionListRow
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (!rows[i].Item.HasSameItem(item))
                    continue;

                var row = rows[i];
                rows.RemoveAt(i);
                return row;
            }

            return null;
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

        private sealed class ScrollingRowsViewport : HorizontalClippingContainer
        {
            protected override bool ShouldClip() => Y > 0;
        }

        private enum PinEdge
        {
            None,
            Top,
            Bottom
        }

        private readonly record struct PinGeometry(int MapsetIndex, int DifficultyIndex, int DifficultyStride,
            bool GroupFits, float GroupStride, float MapsetOffset, float ScrollY, float BottomEdge);

        private readonly record struct PinTransition(PinEdge Edge, float Progress, bool ReturningInline = false);

        private readonly record struct PinLayout(int MapsetIndex, PinEdge Edge, float Progress, float FollowingRowsShift,
            bool CollapseDifficulties = false, int SelectedDifficultyIndex = -1, bool ReturningInline = false, float InlineTop = 0,
            bool ScrollsTallGroup = false, float TallFollowingGap = 0);

        /// <summary>
        ///     Stores the height and clipping viewport for one expanded difficulty group
        /// </summary>
        private sealed class MapsetExpansion
        {
            public HorizontalClippingContainer Viewport { get; }
            public HorizontalClippingContainer SelectedDifficultyViewport { get; set; }
            public NineSliceSprite Background { get; }
            public int MapsetIndex { get; }
            public float TargetHeight { get; }
            public float Height { get; set; }
            public Animation Animation { get; set; }
            public MapsetExpansion(int mapsetIndex, float targetHeight, MapsetList list)
            {
                MapsetIndex = mapsetIndex;
                TargetHeight = targetHeight;
                var parent = list.ContentContainer;
                Viewport = new HorizontalClippingContainer
                {
                    Parent = parent,
                    Visible = false,
                    UpdateWhenInvisible = false
                };
                Background = list.CreateDifficultyBackground(Viewport);

                parent.Children.Remove(Viewport);
                parent.Children.Insert(0, Viewport);
            }
        }

        public override void Destroy()
        {
            ModManager.ModsChanged -= OnModsChanged;
            ConfigManager.PinSelectedMapInSongSelect.ValueChanged -= OnPinSettingChanged;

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
