using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NvVibranceGamma.Core.Interop;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Monitoring;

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
    private const uint EventSystemDesktopSwitch = 0x0020;
    private const uint WineventOutofcontext = 0x0000;

    private readonly NativeMethods.WinEventDelegate _callback;
    private IntPtr _hook;
    private IntPtr _desktopHook;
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

        _desktopHook = NativeMethods.SetWinEventHook(
            EventSystemDesktopSwitch,
            EventSystemDesktopSwitch,
            IntPtr.Zero,
            _callback,
            0,
            0,
            WineventOutofcontext);

        if (_desktopHook == IntPtr.Zero)
        {
            Log.Warn("SetWinEventHook(EVENT_SYSTEM_DESKTOPSWITCH) failed.");
        }
    }

    public bool IsInstalled => _hook != IntPtr.Zero;

    public event EventHandler<ForegroundChangedEventArgs>? ForegroundChanged;

    /// <summary>Raised when the user switches virtual desktops.</summary>
    public event EventHandler? DesktopSwitched;

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (eventType == EventSystemDesktopSwitch)
        {
            DesktopSwitched?.Invoke(this, EventArgs.Empty);
            return;
        }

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

        if (_desktopHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_desktopHook);
            _desktopHook = IntPtr.Zero;
        }
    }
}
