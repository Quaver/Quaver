using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Wobble.Logging;

namespace Quaver.Shared.IPC
{
    /// <summary>
    ///     Intercepts SDL_DROPFILE events containing quaver:// URIs on macOS before MonoGame's
    ///     SdlGameWindow.CallFileDrop passes them through Uri.LocalPath (which strips the scheme
    ///     and host, turning "quaver://mapset/46833" into "/46833").
    /// </summary>
    public static class SdlUrlSchemeHandler
    {
        // SDL2 public event type constant.
        private const uint SdlDropFileEvent = 0x1000;
        private const string ProtocolUriPrefix = "quaver://";

        // Offset of `char *file` in SDL_DropEvent (type: uint32, timestamp: uint32, file: char*).
        private const int DropEventFileOffset = 8;

        private static readonly ConcurrentQueue<string> PendingUrls = new ConcurrentQueue<string>();
        private static readonly object LifecycleLock = new object();

        private static bool _installed;
        private static GetEventFilterDelegate? _getEventFilter;
        private static SetEventFilterDelegate? _setEventFilter;
        private static FilterEventsDelegate? _filterEvents;
        private static SdlFreeDelegate? _sdlFree;
        private static EventFilterDelegate? _filterDelegate;
        private static IntPtr _filterPointer;
        private static IntPtr _previousFilterPointer;
        private static IntPtr _previousUserData;
        private static EventFilterDelegate? _previousFilterDelegate;

        /// <summary>
        ///     Installs the SDL2 event filter on macOS to capture quaver:// URL events.
        /// </summary>
        public static void Install(GameWindow window)
        {
            if (!OperatingSystem.IsMacOS())
                return;

            if (window?.GetType().Name != "SdlGameWindow")
                return;

            lock (LifecycleLock)
            {
                if (_installed)
                    return;

                try
                {
                    var sdlType = window.GetType().Assembly.GetType("Sdl");
                    var nativeLibraryField = sdlType?.GetField("NativeLibrary", BindingFlags.Public | BindingFlags.Static);
                    var nativeLibrary = nativeLibraryField?.GetValue(null) is IntPtr ptr ? ptr : IntPtr.Zero;

                    if (nativeLibrary == IntPtr.Zero)
                        return;

                    _getEventFilter = LoadDelegate<GetEventFilterDelegate>(nativeLibrary, "SDL_GetEventFilter");
                    _setEventFilter = LoadDelegate<SetEventFilterDelegate>(nativeLibrary, "SDL_SetEventFilter");
                    _filterEvents = LoadDelegate<FilterEventsDelegate>(nativeLibrary, "SDL_FilterEvents");
                    _sdlFree = LoadDelegate<SdlFreeDelegate>(nativeLibrary, "SDL_free");

                    if (_setEventFilter == null)
                        return;

                    if (_getEventFilter != null && _getEventFilter(out _previousFilterPointer, out _previousUserData) != 0 &&
                        _previousFilterPointer != IntPtr.Zero)
                    {
                        _previousFilterDelegate = Marshal.GetDelegateForFunctionPointer<EventFilterDelegate>(_previousFilterPointer);
                    }

                    _filterDelegate = FilterEvent;
                    _filterPointer = Marshal.GetFunctionPointerForDelegate(_filterDelegate);
                    _setEventFilter(_filterDelegate, IntPtr.Zero);

                    // Sweep any URL event that may have been queued before the filter was installed.
                    _filterEvents?.Invoke(_filterDelegate, IntPtr.Zero);

                    _installed = true;
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                }
            }
        }

        /// <summary>
        ///     Restores the previous SDL2 event filter if this handler is still active.
        /// </summary>
        public static void Uninstall()
        {
            lock (LifecycleLock)
            {
                if (!_installed)
                    return;

                try
                {
                    if (_getEventFilter != null && _setEventFilter != null &&
                        _getEventFilter(out var currentFilter, out _) != 0 &&
                        currentFilter == _filterPointer)
                    {
                        _setEventFilter(_previousFilterDelegate, _previousUserData);
                    }
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                }
                finally
                {
                    _installed = false;
                    _previousFilterPointer = IntPtr.Zero;
                    _previousUserData = IntPtr.Zero;
                    _previousFilterDelegate = null;
                    _filterPointer = IntPtr.Zero;
                    _filterDelegate = null;
                }
            }
        }

        /// <summary>
        ///     Dispatches any intercepted quaver:// URLs on the calling thread.
        /// </summary>
        public static void ProcessPending(Action<string> handler)
        {
            if (handler == null)
                return;

            while (PendingUrls.TryDequeue(out var url))
            {
                try
                {
                    handler(url);
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                }
            }
        }

        private static int FilterEvent(IntPtr userdata, IntPtr sdlEvent)
        {
            if (sdlEvent != IntPtr.Zero && (uint)Marshal.ReadInt32(sdlEvent) == SdlDropFileEvent)
            {
                var filePtr = Marshal.ReadIntPtr(sdlEvent, DropEventFileOffset);

                if (filePtr != IntPtr.Zero)
                {
                    var value = Marshal.PtrToStringUTF8(filePtr);

                    if (!string.IsNullOrEmpty(value) && value.StartsWith(ProtocolUriPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        PendingUrls.Enqueue(value);

                        // SDL_SendDrop does not free drop.file when SDL_PushEvent returns 0 (filtered),
                        // and SDL_FilterEvents does not free dropped events either.
                        _sdlFree?.Invoke(filePtr);
                        return 0;
                    }
                }
            }

            return _previousFilterDelegate != null ? _previousFilterDelegate(_previousUserData, sdlEvent) : 1;
        }

        private static T? LoadDelegate<T>(IntPtr nativeLibrary, string name) where T : Delegate
        {
            return NativeLibrary.TryGetExport(nativeLibrary, name, out var address)
                ? Marshal.GetDelegateForFunctionPointer<T>(address)
                : null;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int EventFilterDelegate(IntPtr userdata, IntPtr sdlEvent);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetEventFilterDelegate(out IntPtr filter, out IntPtr userdata);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void SetEventFilterDelegate(EventFilterDelegate? filter, IntPtr userdata);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void FilterEventsDelegate(EventFilterDelegate filter, IntPtr userdata);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void SdlFreeDelegate(IntPtr mem);
    }
}
