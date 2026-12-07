using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NvVibranceGamma.Core.Interop;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Platform;

/// <summary>
/// A message-only window used as the application's system event sink: tray callbacks,
/// display/device changes, power resume, session end and single-instance activation.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class HiddenMessageWindow : IDisposable
{
    public const string DefaultClassName = "NvVibranceGamma.MessageWindow";
    public const string DefaultWindowName = "NV数字亮丽+伽马值调整";

    private static NativeMethods.WndProc? s_wndProcDelegate;
    private static HiddenMessageWindow? s_active;

    private readonly string _className;
    private IntPtr _handle;
    private bool _disposed;

    public HiddenMessageWindow(string className = DefaultClassName, string windowName = DefaultWindowName)
    {
        _className = className;
        WindowName = windowName;

        s_wndProcDelegate ??= StaticWndProc;

        IntPtr instance = NativeMethods.GetModuleHandleW(null);
        var windowClass = new NativeMethods.WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WndClassEx>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProcDelegate),
            hInstance = instance,
            lpszClassName = _className,
        };

        ushort atom = NativeMethods.RegisterClassExW(ref windowClass);
        if (atom == 0)
        {
            int error = Marshal.GetLastWin32Error();
            if (error != NativeMethods.ErrorClassAlreadyExists)
            {
                throw new Win32Exception(error, "Could not register the message window class.");
            }
        }

        // A hidden *top-level* window (not HWND_MESSAGE): only top-level windows receive
        // broadcast messages such as WM_DISPLAYCHANGE / WM_DEVICECHANGE, and a foreground
        // window is required for native popup-menu dismissal.
        _handle = NativeMethods.CreateWindowExW(
            0,
            _className,
            windowName,
            0,
            0,
            0,
            0,
            0,
            IntPtr.Zero,
            IntPtr.Zero,
            instance,
            IntPtr.Zero);

        if (_handle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the message window.");
        }

        s_active = this;
        Log.Info($"Message window created (class '{_className}').");
    }

    public string WindowName { get; }

    public IntPtr Handle => _handle;

    public event EventHandler? DisplayChanged;

    public event EventHandler? DeviceChanged;

    public event EventHandler? PowerResumed;

    public event EventHandler? SessionEnding;

    /// <summary>Raised with the raw mouse message from the notification-area callback.</summary>
    public event EventHandler<int>? TrayMessage;

    /// <summary>Raised when another instance asks this one to show its window.</summary>
    public event EventHandler? ShowRequested;

    /// <summary>Raised with the hotkey id registered through <see cref="GlobalHotKey"/>.</summary>
    public event EventHandler<int>? HotKeyPressed;

    public static IntPtr FindExisting(string className = DefaultClassName)
    {
        return NativeMethods.FindWindowW(className, null);
    }

    public static bool RequestShow(string className = DefaultClassName)
    {
        IntPtr handle = FindExisting(className);
        return handle != IntPtr.Zero && NativeMethods.PostMessageW(handle, NativeMethods.WmShowRequested, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool RequestShowCrossProcess(string className, uint messageId)
    {
        IntPtr handle = FindExisting(className);
        return handle != IntPtr.Zero && NativeMethods.PostMessageW(handle, messageId, IntPtr.Zero, IntPtr.Zero);
    }

    private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        HiddenMessageWindow? instance = s_active;
        if (instance is not null && instance._handle == hWnd && !instance._disposed)
        {
            return instance.WndProc(hWnd, msg, wParam, lParam);
        }

        return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case NativeMethods.WmDisplayChange:
                DisplayChanged?.Invoke(this, EventArgs.Empty);
                break;

            case NativeMethods.WmDeviceChange:
                if ((int)wParam == NativeMethods.DbtDevNodesChanged)
                {
                    DeviceChanged?.Invoke(this, EventArgs.Empty);
                }

                break;

            case NativeMethods.WmPowerBroadcast:
                if ((int)wParam is NativeMethods.PbtApmResumeAutomatic or NativeMethods.PbtApmResumeSuspend)
                {
                    PowerResumed?.Invoke(this, EventArgs.Empty);
                }

                break;

            case NativeMethods.WmQueryEndSession:
            case NativeMethods.WmEndSession:
                SessionEnding?.Invoke(this, EventArgs.Empty);
                return (IntPtr)1;

            case NativeMethods.WmTrayCallback:
                TrayMessage?.Invoke(this, (int)lParam);
                break;

            case NativeMethods.WmShowRequested:
                ShowRequested?.Invoke(this, EventArgs.Empty);
                break;

            case NativeMethods.WmHotKey:
                HotKeyPressed?.Invoke(this, (int)wParam);
                break;

            case NativeMethods.WmClose:
                if (_handle != IntPtr.Zero)
                {
                    NativeMethods.DestroyWindow(_handle);
                    _handle = IntPtr.Zero;
                }

                return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (s_active == this)
        {
            s_active = null;
        }

        if (_handle != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_handle);
            _handle = IntPtr.Zero;
        }
    }
}
