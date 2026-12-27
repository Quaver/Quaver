using System;
using System.Collections.Generic;
using Quaver.Shared.Scheduling;
using Wobble.Audio.Tracks;
using Wobble.Logging;

namespace Quaver.Shared.Screens.V2.Downloading
{
    internal sealed class DownloadingMapsetPreview : IDisposable
    {
        private const int CacheSize = 8;
        private const int SelectionDelayMilliseconds = 250;

        private object SyncRoot { get; } = new();
        private Dictionary<int, IAudioTrack> Tracks { get; } = new();
        private LinkedList<int> RecentIds { get; } = new();
        private IAudioTrack Current { get; set; }
        private int SelectedId { get; set; }
        private int Generation { get; set; }
        private bool IsDisposed { get; set; }

        internal void Select(int mapsetId)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || SelectedId == mapsetId)
                    return;

                StopCurrent();
                SelectedId = mapsetId;
                var generation = ++Generation;
                if (mapsetId == 0)
                    return;

                if (Tracks.TryGetValue(mapsetId, out var cached) && !cached.IsDisposed)
                {
                    try
                    {
                        cached.Seek(0);
                        cached.Play();
                        Current = cached;
                        Touch(mapsetId);
                        return;
                    }
                    catch (Exception exception)
                    {
                        Tracks.Remove(mapsetId);
                        RecentIds.Remove(mapsetId);
                        if (!cached.IsDisposed)
                            cached.Dispose();
                        Logger.Error(exception, LogType.Network);
                    }
                }

                ThreadScheduler.RunAfter(() => Load(mapsetId, generation),
                    SelectionDelayMilliseconds);
            }
        }

        internal void Stop()
        {
            lock (SyncRoot)
            {
                ++Generation;
                SelectedId = 0;
                StopCurrent();
            }
        }

        private void Load(int mapsetId, int generation)
        {
            lock (SyncRoot)
            {
                if (IsDisposed || SelectedId != mapsetId || Generation != generation)
                    return;
            }

            AudioTrack track = null;
            try
            {
                track = new AudioTrack(
                    new Uri($"https://cdn.quavergame.com/audio-previews/{mapsetId}.mp3"),
                    false, false);
                if (track.Stream == 0)
                {
                    track.Dispose();
                    return;
                }

                lock (SyncRoot)
                {
                    if (IsDisposed || SelectedId != mapsetId || Generation != generation)
                    {
                        track.Dispose();
                        return;
                    }

                    Tracks[mapsetId] = track;
                    Touch(mapsetId);
                    Current = track;
                    track.Play();
                    while (Tracks.Count > CacheSize)
                    {
                        var oldest = RecentIds.First.Value;
                        RecentIds.RemoveFirst();
                        Tracks[oldest].Dispose();
                        Tracks.Remove(oldest);
                    }
                }
            }
            catch (Exception exception)
            {
                lock (SyncRoot)
                {
                    if (ReferenceEquals(Current, track))
                        Current = null;
                    if (Tracks.TryGetValue(mapsetId, out var cached) &&
                        ReferenceEquals(cached, track))
                    {
                        Tracks.Remove(mapsetId);
                        RecentIds.Remove(mapsetId);
                    }
                }
                if (track?.IsDisposed == false)
                    track.Dispose();
                Logger.Error(exception, LogType.Network);
            }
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
                StopCurrent();
                foreach (var track in Tracks.Values)
                {
                    if (!track.IsDisposed)
                        track.Dispose();
                }
                Tracks.Clear();
                RecentIds.Clear();
            }
        }
    }
}
