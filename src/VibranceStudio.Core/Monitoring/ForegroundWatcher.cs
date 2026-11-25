using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using VibranceStudio.Core.Interop;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.Core.Monitoring;

public sealed record ForegroundChangedEventArgs(IntPtr WindowHandle, ProcessInfo Process);

/// <summary>
/// Out-of-context <c>SetWinEventHook</c> for <c>EVENT_SYSTEM_FOREGROUND</c>. Callbacks are
/// delivered on the installing thread's message loop (the UI thread), which is what the
/// automation debounce relies on.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ForegroundWatcher : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WineventOutofcontext = 0x0000;

    private readonly NativeMethods.WinEventDelegate _callback;
    private IntPtr _hook;
    private bool _disposed;

    public ForegroundWatcher()
    {
        _callback = OnWinEvent;
        _hook = NativeMethods.SetWinEventHook(
            EventSystemForeground,
            EventSystemForeground,
            IntPtr.Zero,
            _callback,
            0,
            0,
            // Intentionally no WINEVENT_SKIPOWNPROCESS: switching back to our own window must
            // also restore the desktop settings (otherwise the last profile stays applied).
            WineventOutofcontext);

        if (_hook == IntPtr.Zero)
        {
            Log.Warn("SetWinEventHook(EVENT_SYSTEM_FOREGROUND) failed.");
        }
    }

    public bool IsInstalled => _hook != IntPtr.Zero;

    public event EventHandler<ForegroundChangedEventArgs>? ForegroundChanged;

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == IntPtr.Zero || idObject != 0)
        {
            return;
        }

        try
        {
            ProcessInfo info = ProcessQuery.FromWindow(hwnd);
            ForegroundChanged?.Invoke(this, new ForegroundChangedEventArgs(hwnd, info));
        }
        catch (Exception exception)
        {
            Log.Warn("Foreground event handling failed.", exception);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
