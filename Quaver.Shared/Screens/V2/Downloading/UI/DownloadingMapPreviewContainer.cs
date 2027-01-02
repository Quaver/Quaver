using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Force.DeepCloner;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.API.Replays;
using Quaver.Shared.Assets;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Graphs;
using Quaver.Shared.Graphics.Menu.Border;
using Quaver.Shared.Helpers;
using Quaver.Shared.Online;
using Quaver.Shared.Online.API.MapsetSearch;
using Quaver.Shared.Screens.Gameplay;
using Quaver.Shared.Screens.Gameplay.Rulesets.Keys.Playfield;
using Quaver.Shared.Skinning;
using Wobble;
using Wobble.Audio.Tracks;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Downloading.UI
{
    /// <summary>
    ///     Renders a trimmed preview .qua synced with the mapset's audio preview MP3 inside the Download V2 panel.
    ///     Mirrors V2 Song Select's <see cref="Quaver.Shared.Screens.Selection.UI.Preview.SelectMapPreviewContainer"/> layout.
    /// </summary>
    internal sealed class DownloadingMapPreviewContainer : Sprite
    {
        private const int FetchDelayMilliseconds = DownloadingMapsetPreview.SelectionDelayMilliseconds;
        private const int QuaCacheSize = 12;

        private static readonly object CacheLock = new();
        private static readonly Dictionary<int, Qua> QuaCache = new();
        private static readonly LinkedList<int> RecentQuaIds = new();

        private Func<int, (IAudioTrack? Track, bool Failed)> GetTrackState { get; }
        private float PlayfieldOffsetY { get; }
        private float SeekBarOffsetX { get; }

        private LoadingWheel Wheel { get; }
        private SpriteTextPlus StatusText { get; }
        private DifficultySeekBar? SeekBar { get; set; }
        private GameplayScreen? LoadedGameplayScreen { get; set; }
        private Map? FakeMap { get; set; }
        private IAudioTrack? AttachedTrack { get; set; }
        private double LastTrackTime { get; set; }
        private int RefreshPending;

        private DownloadableMap? TargetMap { get; set; }
        private Qua? LoadedQua { get; set; }
        private int LoadedQuaMapId { get; set; }
        private string? LoadedError { get; set; }
        private bool IsPreviewActive { get; set; }
        private bool IsEditorPreview { get; set; }
        private CancellationTokenSource? LoadCts { get; set; }
        private int LoadGeneration { get; set; }

        private static bool IsCurrentScreenExiting =>
            (GameBase.Game as QuaverGame)?.CurrentScreen?.Exiting ?? false;

        internal event Action? PreviewStateChanged;

        internal bool HasScrollVelocities =>
            !IsEditorPreview && LoadedError == null && HasScrollVelocityTag(LoadedQua);

        internal ScrollDirection PreviewScrollDirection =>
            LoadedQua != null ? ConfigManager.ScrollDirections[LoadedQua.Mode].Value : ScrollDirection.Down;

        internal bool HasVisibleSeekBar =>
            SeekBar is { IsDisposed: false, Visible: true };

        internal float SeekBarLeftInParent =>
            HasVisibleSeekBar
                ? X + Width + SeekBar!.X - SeekBar.Width
                : X + Width;

        internal bool IsSeekBarHovered =>
            IsPreviewActive &&
            Visible &&
            SeekBar is { IsDisposed: false, Visible: true } &&
            SeekBar.Parent == this &&
            (SeekBar.IsHovered || SeekBar.IsHovered());

        internal DownloadingMapPreviewContainer(int height,
            Func<int, (IAudioTrack? Track, bool Failed)> getTrackState,
            float playfieldOffsetY = -20, float seekBarOffsetX = -11)
        {
            GetTrackState = getTrackState;
            PlayfieldOffsetY = playfieldOffsetY;
            SeekBarOffsetX = seekBarOffsetX;
            Size = new ScalableVector2(564, Math.Max(1, height));
            Alpha = 0f;

            Wheel = new LoadingWheel
            {
                Parent = this,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(60, 60),
                Alpha = 0f
            };

            StatusText = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), string.Empty, 18)
            {
                Parent = this,
                Alignment = Alignment.MidCenter,
                Tint = Color.White,
                Visible = false
            };

            SkinManager.SkinLoaded += OnSkinLoaded;
        }

        internal void SetMap(DownloadableMap? map)
        {
            if (TargetMap?.Id == map?.Id)
                return;

            CancelPendingLoad();
            DestroyLoadedGameplayScreen();
            SeekBar?.Destroy();
            SeekBar = null;
            SetTrack(null);

            TargetMap = map;
            LoadedQua = null;
            LoadedQuaMapId = 0;
            LoadedError = null;
            LastTrackTime = 0;

            if (map == null)
            {
                HideWheel();
                ShowStatus(IsEditorPreview ? "Map Preview" : "Select a map to preview");
                NotifyPreviewStateChanged();
                return;
            }

            if (IsPreviewActive && !IsEditorPreview)
                StartLoadingTarget();

            NotifyPreviewStateChanged();
        }

        internal void SetActive(bool active)
        {
            if (IsPreviewActive == active)
                return;

            IsPreviewActive = active;

            if (!active)
            {
                CancelPendingLoad();
                if (LoadedGameplayScreen != null)
                    LoadedGameplayScreen.IsPaused = true;
                return;
            }

            if (IsEditorPreview)
            {
                HideWheel();
                ShowStatus("Map Preview");
                return;
            }

            if (TargetMap == null)
            {
                HideWheel();
                ShowStatus("Select a map to preview");
                return;
            }

            if (LoadedQua == null && LoadedError == null)
                StartLoadingTarget();
        }

        internal void SetEditorPreview(bool active)
        {
            if (IsEditorPreview == active)
                return;

            IsEditorPreview = active;

            if (active)
            {
                CancelPendingLoad();
                DestroyLoadedGameplayScreen();
                SeekBar?.Destroy();
                SeekBar = null;
                SetTrack(null);
                HideWheel();
                ShowStatus("Map Preview");
                NotifyPreviewStateChanged();
            }
            else if (IsPreviewActive)
            {
                HideStatus();
                if (TargetMap != null && LoadedQua == null && LoadedError == null)
                    StartLoadingTarget();
                NotifyPreviewStateChanged();
            }
            else
            {
                NotifyPreviewStateChanged();
            }
        }

        public override void Update(GameTime gameTime)
        {
            UpdatePreview(gameTime);
            base.Update(gameTime);
        }

        private void UpdatePreview(GameTime gameTime)
        {
            if (!IsPreviewActive || IsEditorPreview || IsDisposed || IsCurrentScreenExiting)
                return;

            var map = TargetMap;
            if (map == null)
                return;

            if (LoadedError != null)
            {
                HideWheel();
                ShowStatus(LoadedError);
                return;
            }

            var (track, audioFailed) = GetTrackState(map.MapsetId);

            if (audioFailed)
            {
                if (LoadedGameplayScreen != null)
                {
                    DestroyLoadedGameplayScreen();
                    SeekBar?.Destroy();
                    SeekBar = null;
                    SetTrack(null);
                }

                HideWheel();
                ShowStatus("Preview audio unavailable");
                return;
            }

            if (LoadedQua == null || LoadedQuaMapId != map.Id || track == null || track.IsDisposed)
            {
                HideStatus();
                ShowWheel();
                return;
            }

            if (LoadedGameplayScreen == null || LoadedGameplayScreen.IsDisposed || !ReferenceEquals(AttachedTrack, track))
            {
                BuildGameplayScreen(map, LoadedQua, track);
                if (LoadedGameplayScreen == null)
                    return;
            }

            if (AttachedTrack == null || AttachedTrack.IsDisposed || FakeMap == null)
            {
                DestroyLoadedGameplayScreen();
                SeekBar?.Destroy();
                SeekBar = null;
                SetTrack(null);
                return;
            }

            try
            {
                var currentTime = AttachedTrack.Time;
                if (currentTime + 200 < LastTrackTime)
                    RefreshScreen();
                LastTrackTime = currentTime;

                LoadedGameplayScreen.IsPaused = AttachedTrack.IsPaused || AttachedTrack.IsStopped;
                WithPreviewContext(FakeMap, AttachedTrack, () => LoadedGameplayScreen.Update(gameTime));
            }
            catch (Exception)
            {
                // Ignored while track transitions or disposes
            }
        }

        private void StartLoadingTarget()
        {
            CancelPendingLoad();
            HideStatus();

            var map = TargetMap;
            if (map == null || map.Id <= 0)
            {
                HideWheel();
                ShowStatus("Preview unavailable");
                NotifyPreviewStateChanged();
                return;
            }

            if (TryGetCachedQua(map.Id, out var cachedQua))
            {
                LoadedQua = cachedQua;
                LoadedQuaMapId = map.Id;
                LoadedError = null;
                NotifyPreviewStateChanged();
                return;
            }

            ShowWheel();

            var generation = ++LoadGeneration;
            var cts = new CancellationTokenSource();
            LoadCts = cts;

            _ = Task.Run(() => FetchPreviewQuaAsync(map, generation, cts));
        }

        private async Task FetchPreviewQuaAsync(DownloadableMap map, int generation, CancellationTokenSource cts)
        {
            try
            {
                using (cts)
                {
                    var token = cts.Token;
                    await Task.Delay(FetchDelayMilliseconds, token).ConfigureAwait(false);

                    if (token.IsCancellationRequested)
                        return;

                    var client = OnlineManager.Client;
                    if (client == null)
                    {
                        ApplyFetchResult(map.Id, generation, null, "Preview unavailable");
                        return;
                    }

                    var bytes = await client.DownloadMapPreviewAsync(map.Id, token)
                        .ConfigureAwait(false);
                    if (token.IsCancellationRequested)
                        return;

                    if (bytes == null || bytes.Length == 0)
                    {
                        ApplyFetchResult(map.Id, generation, null, "Preview unavailable");
                        return;
                    }

                    var qua = Qua.Parse(bytes, false);
                    if (qua == null || qua.HitObjects.Count == 0 || qua.TimingPoints.Count == 0)
                    {
                        ApplyFetchResult(map.Id, generation, null, "No preview available");
                        return;
                    }

                    CacheQua(map.Id, qua);
                    ApplyFetchResult(map.Id, generation, qua, null);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Network);
                ApplyFetchResult(map.Id, generation, null, "Failed to load preview");
            }
        }

        private void ApplyFetchResult(int mapId, int generation, Qua? qua, string? error) =>
            AddScheduledUpdate(() =>
            {
                if (IsDisposed || generation != LoadGeneration || TargetMap?.Id != mapId)
                    return;

                LoadedQua = qua;
                LoadedQuaMapId = qua != null ? mapId : 0;
                LoadedError = error;

                if (error != null)
                {
                    HideWheel();
                    ShowStatus(error);
                }

                NotifyPreviewStateChanged();
            });

        private void BuildGameplayScreen(DownloadableMap map, Qua sourceQua, IAudioTrack track)
        {
            DestroyLoadedGameplayScreen();
            SeekBar?.Destroy();
            SeekBar = null;
            SetTrack(track);

            GameplayScreen? screen = null;
            Map? fakeMap = null;
            try
            {
                var qua = sourceQua.DeepClone();
                fakeMap = Map.FromQua(qua, string.Empty, true);
                fakeMap.Qua = qua;
                fakeMap.Md5Checksum = map.Md5 ?? string.Empty;
                fakeMap.Game = MapGame.Quaver;
                fakeMap.LocalOffset = 0;
                fakeMap.OnlineOffset = 0;

                var autoplay = Replay.GeneratePerfectReplayKeys(
                    new Replay(qua.Mode, "Autoplay", 0, fakeMap.Md5Checksum), qua);

                WithPreviewContext(fakeMap, track, () =>
                {
                    screen = new GameplayScreen(qua, fakeMap.Md5Checksum, new List<Score>(), autoplay, true, 0,
                        false, null!, null!, true);

                    screen.HandleReplaySeeking();
                });
            }
            catch (Exception e)
            {
                if (screen != null && fakeMap != null)
                    WithPreviewContext(fakeMap, track, () => screen.Destroy());
                else
                    screen?.Destroy();
                SetTrack(null);
                Logger.Error(e, LogType.Runtime);
                LoadedError = "Failed to load preview";
                HideWheel();
                ShowStatus(LoadedError);
                return;
            }

            FakeMap = fakeMap;
            LoadedGameplayScreen = screen;
            LastTrackTime = track.Time;

            var playfield = (GameplayPlayfieldKeys) screen!.Ruleset.Playfield;

            playfield.Stage.HealthBar.Visible = false;
            playfield.Stage.HitBubbles.Visible = false;

            HideWheel(true);
            HideStatus();

            playfield.Stage.FadeIn();
            playfield.Container.Parent = this;
            playfield.Container.Size = Size;
            playfield.Container.X = 0;
            playfield.ForegroundContainer.X = 0;
            playfield.BackgroundContainer.X = 0;
            playfield.Stage.HitLightingObjects.ForEach(x => x.StopHolding());

            var scroll = ConfigManager.ScrollDirections[screen.Map.Mode];
            var previewTop = AbsolutePosition.Y;
            const float previewMultiplier = 11 / 15f;

            switch (scroll.Value)
            {
                case ScrollDirection.Up:
                    playfield.Container.Alignment = Alignment.TopLeft;
                    playfield.Container.Y = PlayfieldOffsetY;
                    playfield.Stage.HitError.Y -= previewTop;
                    for (var i = 0; i < playfield.Stage.JudgementHitBursts.Count; i++)
                        playfield.Stage.JudgementHitBursts[i].OriginalPosY -= previewTop;
                    playfield.Stage.ComboDisplay.OriginalPosY -= previewTop;

                    if (playfield.Stage.HitError.Y < 0)
                        playfield.Stage.HitError.Y *= previewMultiplier;

                    if (playfield.Stage.JudgementHitBursts[0].OriginalPosY < 0)
                        for (var i = 0; i < playfield.Stage.JudgementHitBursts.Count; i++)
                            playfield.Stage.JudgementHitBursts[i].OriginalPosY *= previewMultiplier;

                    if (playfield.Stage.ComboDisplay.OriginalPosY < 0)
                        playfield.Stage.ComboDisplay.OriginalPosY *= previewMultiplier;

                    playfield.Stage.HitBubbles.Y -= previewTop;
                    if (playfield.Stage.HitBubbles.Y < 0)
                        playfield.Stage.HitBubbles.Y *= previewMultiplier;

                    playfield.Stage.ComboDisplay.Y = playfield.Stage.ComboDisplay.OriginalPosY;
                    break;
                default:
                    playfield.Container.Alignment = Alignment.BotLeft;
                    playfield.Container.Y = -MenuBorder.HEIGHT - previewTop + PlayfieldOffsetY;

                    if (playfield.Stage.HitError.Y < 0)
                        playfield.Stage.HitError.Y *= previewMultiplier;

                    if (playfield.Stage.HitBubbles.Y < 0)
                        playfield.Stage.HitBubbles.Y *= previewMultiplier;

                    if (playfield.Stage.JudgementHitBursts[0].OriginalPosY < 0)
                        for (var i = 0; i < playfield.Stage.JudgementHitBursts.Count; i++)
                            playfield.Stage.JudgementHitBursts[i].OriginalPosY *= previewMultiplier;

                    if (playfield.Stage.ComboDisplay.OriginalPosY < 0)
                        playfield.Stage.ComboDisplay.OriginalPosY *= previewMultiplier;

                    playfield.Stage.ComboDisplay.Y = playfield.Stage.ComboDisplay.OriginalPosY;
                    break;
            }

            CreateSeekBar(screen.Map, playfield, track);
        }

        private void CreateSeekBar(Qua qua, GameplayPlayfieldKeys playfield, IAudioTrack track)
        {
            var oldSeekBar = SeekBar;
            var stageRightWidth = (int) MathHelper.Clamp(playfield.Stage.StageRight.Width, 0, 8);

            SeekBar = new DifficultySeekBar(qua, ModIdentifier.None, new ScalableVector2(56, Height), 200, track: track)
            {
                Parent = this,
                Alignment = Alignment.BotRight,
                X = stageRightWidth - 8 + SeekBarOffsetX,
                Tint = ColorHelper.HexToColor("#181818"),
                SetChildrenAlpha = true,
                Alpha = 0
            };

            new Sprite
            {
                Parent = SeekBar,
                Size = new ScalableVector2(2, SeekBar.Height),
                Tint = ColorHelper.HexToColor("#808080")
            };

            new Sprite
            {
                Parent = SeekBar,
                Alignment = Alignment.BotRight,
                Size = new ScalableVector2(2, SeekBar.Height),
                Tint = ColorHelper.HexToColor("#808080")
            };

            SeekBar.AudioSeeked += (_, _) => RefreshScreen();

            oldSeekBar?.Destroy();

            SeekBar.FadeTo(1, Easing.Linear, 300);

            playfield.Container.X -= SeekBar.X;
            playfield.Container.X -= SeekBar.Width / 3f;

            if (qua.HasScratchKey)
                SeekBar.X += SkinManager.Skin.Keys[qua.Mode].ScratchLaneSize / 4f;

            playfield.Container.X += 2;
            NotifyPreviewStateChanged();
        }

        private void OnSkinLoaded(object? sender, SkinReloadedEventArgs e)
        {
            if (IsDisposed || !IsPreviewActive || IsEditorPreview || LoadedGameplayScreen == null)
                return;

            AddScheduledUpdate(() =>
            {
                if (!IsDisposed && IsPreviewActive && !IsEditorPreview)
                {
                    DestroyLoadedGameplayScreen();
                    SeekBar?.Destroy();
                    SeekBar = null;
                    NotifyPreviewStateChanged();
                }
            });
        }

        private void SetTrack(IAudioTrack? track)
        {
            if (ReferenceEquals(AttachedTrack, track))
                return;

            if (AttachedTrack != null)
                AttachedTrack.Seeked -= OnTrackSeeked;

            AttachedTrack = track;

            if (AttachedTrack != null)
                AttachedTrack.Seeked += OnTrackSeeked;
        }

        private void OnTrackSeeked(object? sender, TrackSeekedEventArgs e)
        {
            if (IsDisposed || IsCurrentScreenExiting || !ReferenceEquals(sender, AttachedTrack))
                return;

            if (Interlocked.Exchange(ref RefreshPending, 1) != 0)
                return;

            AddScheduledUpdate(() =>
            {
                Interlocked.Exchange(ref RefreshPending, 0);

                if (!IsDisposed && !IsCurrentScreenExiting && ReferenceEquals(sender, AttachedTrack))
                    RefreshScreen();
            });
        }

        private void RefreshScreen()
        {
            if (IsDisposed || IsCurrentScreenExiting)
                return;

            var screen = LoadedGameplayScreen;
            var fakeMap = FakeMap;
            var track = AttachedTrack;
            if (screen == null || screen.IsDisposed || fakeMap == null || track == null || track.IsDisposed)
                return;

            WithPreviewContext(fakeMap, track, () => screen.HandleReplaySeeking());
        }

        private void DestroyLoadedGameplayScreen()
        {
            var screen = LoadedGameplayScreen;
            var fakeMap = FakeMap;
            var track = AttachedTrack;

            LoadedGameplayScreen = null;
            FakeMap = null;

            if (screen == null)
                return;

            if (screen.Ruleset?.Playfield?.Container != null)
                screen.Ruleset.Playfield.Container.Parent = null;

            if (fakeMap != null && track != null)
                WithPreviewContext(fakeMap, track, () => screen.Destroy());
            else
                screen.Destroy();
        }

        /// <summary>
        ///     Temporarily swaps <see cref="MapManager.Selected"/> (by bindable reference, without firing ValueChanged)
        ///     and <see cref="AudioEngine.Track"/> so <see cref="GameplayScreen"/> runs unmodified against the preview map and audio.
        /// </summary>
        private static void WithPreviewContext(Map fakeMap, IAudioTrack track, Action action)
        {
            var previousSelected = MapManager.Selected;
            var previousTrack = AudioEngine.Track;

            MapManager.Selected = new Bindable<Map>(fakeMap);
            AudioEngine.Track = track;

            try
            {
                action();
            }
            finally
            {
                MapManager.Selected = previousSelected;
                AudioEngine.Track = previousTrack;
            }
        }

        private void CancelPendingLoad()
        {
            ++LoadGeneration;
            if (LoadCts == null)
                return;

            try
            {
                LoadCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            LoadCts = null;
        }

        private void ShowWheel()
        {
            if (Wheel.Alpha >= 0.99f)
                return;

            Wheel.ClearAnimations();
            Wheel.FadeTo(1, Easing.Linear, 150);
        }

        private void HideWheel(bool animate = false)
        {
            Wheel.ClearAnimations();
            if (animate)
                Wheel.FadeTo(0, Easing.Linear, 250);
            else
                Wheel.Alpha = 0f;
        }

        private void ShowStatus(string message)
        {
            StatusText.Text = message;
            StatusText.Visible = true;
        }

        private void HideStatus() => StatusText.Visible = false;

        private void NotifyPreviewStateChanged() => PreviewStateChanged?.Invoke();

        private static bool HasScrollVelocityTag(Qua? qua) =>
            string.Equals(qua?.Tags?.Trim(), "1", StringComparison.Ordinal);

        private static bool TryGetCachedQua(int mapId, out Qua qua)
        {
            lock (CacheLock)
            {
                if (QuaCache.TryGetValue(mapId, out qua!))
                {
                    RecentQuaIds.Remove(mapId);
                    RecentQuaIds.AddLast(mapId);
                    return true;
                }

                qua = null!;
                return false;
            }
        }

        private static void CacheQua(int mapId, Qua qua)
        {
            lock (CacheLock)
            {
                QuaCache[mapId] = qua;
                RecentQuaIds.Remove(mapId);
                RecentQuaIds.AddLast(mapId);

                while (QuaCache.Count > QuaCacheSize && RecentQuaIds.First != null)
                {
                    var oldest = RecentQuaIds.First.Value;
                    RecentQuaIds.RemoveFirst();
                    QuaCache.Remove(oldest);
                }
            }
        }

        public override void Destroy()
        {
            SkinManager.SkinLoaded -= OnSkinLoaded;
            CancelPendingLoad();
            DestroyLoadedGameplayScreen();
            SetTrack(null);
            SeekBar?.Destroy();
            SeekBar = null;
            base.Destroy();
        }
    }
}
