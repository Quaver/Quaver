using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Quaver.Shared.Config;
using Wobble.Audio;
using Wobble.Audio.Tracks;
using Wobble.Logging;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal sealed class DownloadingMapsetPreview : IDisposable
    {
        private const int CacheSize = 8;
        internal const int SelectionDelayMilliseconds = 250;

        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private sealed record CachedPreview(IAudioTrack Track, string FilePath);

        private object SyncRoot { get; } = new();
        private Dictionary<int, CachedPreview> Tracks { get; } = new();
        private LinkedList<int> RecentIds { get; } = new();
        private IAudioTrack? Current { get; set; }
        private CancellationTokenSource? LoadCts { get; set; }
        private int SelectedId { get; set; }
        private int FailedMapsetId { get; set; }
        private int Generation { get; set; }
        private bool IsPausedByUser { get; set; }
        private bool IsDisposed { get; set; }

        internal void Select(int mapsetId)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || SelectedId == mapsetId)
                    return;

                StopCurrent();
                CancelPendingLoad();
                SelectedId = mapsetId;
                FailedMapsetId = 0;
                IsPausedByUser = false;
                var generation = ++Generation;
                if (mapsetId <= 0)
                    return;

                if (Tracks.TryGetValue(mapsetId, out var cached) && !cached.Track.IsDisposed)
                {
                    try
                    {
                        cached.Track.Seek(0);
                        cached.Track.Play();
                        Current = cached.Track;
                        Touch(mapsetId);
                        return;
                    }
                    catch (Exception exception)
                    {
                        RemoveCachedTrack(mapsetId);
                        Logger.Error(exception, LogType.Network);
                    }
                }

                var cts = new CancellationTokenSource();
                LoadCts = cts;
                _ = Task.Run(() => LoadAsync(mapsetId, generation, cts));
            }
        }

        internal (IAudioTrack? Track, bool Failed) GetTrackState(int mapsetId)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || mapsetId <= 0 || SelectedId != mapsetId)
                    return (null, false);

                if (Current is { IsDisposed: false })
                    return (Current, false);

                return (null, FailedMapsetId == mapsetId);
            }
        }

        internal IAudioTrack? GetCurrentTrack()
        {
            lock (SyncRoot)
                return !IsDisposed && Current is { IsDisposed: false } ? Current : null;
        }

        internal void Update()
        {
            lock (SyncRoot)
            {
                if (IsDisposed || IsPausedByUser || Current is not { IsDisposed: false } track)
                    return;

                if (track.HasPlayed && track.IsStopped)
                {
                    try
                    {
                        track.Seek(0);
                        track.Play();
                    }
                    catch (Exception exception)
                    {
                        Logger.Error(exception, LogType.Network);
                    }
                }
            }
        }

        internal void TogglePause()
        {
            lock (SyncRoot)
            {
                if (IsDisposed || Current is not { IsDisposed: false } track)
                    return;

                try
                {
                    if (track.IsPlaying)
                    {
                        IsPausedByUser = true;
                        track.Pause();
                    }
                    else
                    {
                        IsPausedByUser = false;
                        if (track.IsStopped || (track.Length > 0 && track.Position >= track.Length - 20))
                            track.Seek(0);
                        track.Play();
                    }
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, LogType.Network);
                }
            }
        }

        internal bool Seek(double normalizedPosition)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || Current is not { IsDisposed: false } track || track.Length <= 0)
                    return false;

                try
                {
                    var target = Math.Clamp(normalizedPosition, 0, 1) * track.Length;
                    track.Seek(target);
                    return true;
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, LogType.Network);
                    return false;
                }
            }
        }

        internal void Stop()
        {
            lock (SyncRoot)
            {
                ++Generation;
                SelectedId = 0;
                FailedMapsetId = 0;
                IsPausedByUser = false;
                CancelPendingLoad();
                StopCurrent();
            }
        }

        private async Task LoadAsync(int mapsetId, int generation, CancellationTokenSource cts)
        {
            string? filePath = null;
            AudioTrack? track = null;
            try
            {
                using (cts)
                {
                    var token = cts.Token;
                    await Task.Delay(SelectionDelayMilliseconds, token).ConfigureAwait(false);

                    if (IsStale(mapsetId, generation, token))
                        return;

                    filePath = await DownloadPreviewFileAsync(mapsetId, token).ConfigureAwait(false);
                    if (string.IsNullOrEmpty(filePath))
                    {
                        MarkFailed(mapsetId, generation, token);
                        return;
                    }

                    lock (SyncRoot)
                    {
                        if (IsStaleUnlocked(mapsetId, generation, token) || AudioManager.InitializedDevice < 0)
                        {
                            TryDeleteFile(filePath);
                            filePath = null;
                            return;
                        }

                        track = new AudioTrack(filePath, true, false);
                        if (!track.StreamLoaded)
                        {
                            track.Dispose();
                            track = null;
                            TryDeleteFile(filePath);
                            filePath = null;
                            FailedMapsetId = mapsetId;
                            return;
                        }

                        track.Play();

                        if (Tracks.ContainsKey(mapsetId))
                            RemoveCachedTrack(mapsetId);

                        Tracks[mapsetId] = new CachedPreview(track, filePath);
                        filePath = null;
                        Touch(mapsetId);
                        Current = track;
                        track = null;

                        while (Tracks.Count > CacheSize && RecentIds.First != null)
                        {
                            var oldest = RecentIds.First.Value;
                            RemoveCachedTrack(oldest);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                TryDeleteFile(filePath);
            }
            catch (Exception exception)
            {
                lock (SyncRoot)
                {
                    if (track != null)
                    {
                        if (ReferenceEquals(Current, track))
                            Current = null;
                        if (!track.IsDisposed)
                            track.Dispose();
                    }
                }

                TryDeleteFile(filePath);
                MarkFailed(mapsetId, generation, cts.Token);
                Logger.Error(exception, LogType.Network);
            }
        }

        private void MarkFailed(int mapsetId, int generation, CancellationToken token)
        {
            lock (SyncRoot)
            {
                if (!IsStaleUnlocked(mapsetId, generation, token))
                    FailedMapsetId = mapsetId;
            }
        }

        internal static async Task<string?> DownloadPreviewFileAsync(int mapsetId, CancellationToken token)
        {
            using var response = await HttpClient.GetAsync(
                $"https://cdn.quavergame.com/audio-previews/{mapsetId}.mp3",
                HttpCompletionOption.ResponseHeadersRead,
                token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                return null;

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.IsNullOrEmpty(mediaType) &&
                mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase))
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            if (bytes.Length == 0 || token.IsCancellationRequested)
                return null;

            var directory = GetPreviewCacheDirectory();
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"preview-{mapsetId}-{Guid.NewGuid():N}.mp3");
            try
            {
                await File.WriteAllBytesAsync(path, bytes, token).ConfigureAwait(false);
                return path;
            }
            catch
            {
                TryDeleteFile(path);
                throw;
            }
        }

        internal static void TryDeleteFile(string? path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // Ignored; temporary files are also cleaned on startup.
            }
        }

        private static string GetPreviewCacheDirectory()
        {
            var baseDir = !string.IsNullOrEmpty(ConfigManager.DataDirectory?.Value)
                ? ConfigManager.TempDirectory
                : Path.GetTempPath();
            return Path.Combine(baseDir, "AudioPreviews");
        }

        private bool IsStale(int mapsetId, int generation, CancellationToken token)
        {
            lock (SyncRoot)
                return IsStaleUnlocked(mapsetId, generation, token);
        }

        private bool IsStaleUnlocked(int mapsetId, int generation, CancellationToken token) =>
            IsDisposed || token.IsCancellationRequested || SelectedId != mapsetId || Generation != generation;

        private void CancelPendingLoad()
        {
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

        private void RemoveCachedTrack(int mapsetId)
        {
            RecentIds.Remove(mapsetId);
            if (!Tracks.Remove(mapsetId, out var entry))
                return;

            if (ReferenceEquals(Current, entry.Track))
                Current = null;

            if (!entry.Track.IsDisposed)
                entry.Track.Dispose();

            TryDeleteFile(entry.FilePath);
        }

        private void StopCurrent()
        {
            if (Current?.IsDisposed == false && Current.IsPlaying)
                Current.Stop();
            Current = null;
        }

        private void Touch(int mapsetId)
        {
            RecentIds.Remove(mapsetId);
            RecentIds.AddLast(mapsetId);
        }

        public void Dispose()
        {
            lock (SyncRoot)
            {
                if (IsDisposed)
                    return;

                IsDisposed = true;
                ++Generation;
                CancelPendingLoad();
                StopCurrent();
                foreach (var entry in Tracks.Values)
                {
                    if (!entry.Track.IsDisposed)
                        entry.Track.Dispose();
                    TryDeleteFile(entry.FilePath);
                }
                Tracks.Clear();
                RecentIds.Clear();
            }
        }
    }
}
