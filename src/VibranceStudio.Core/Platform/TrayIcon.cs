using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using VibranceStudio.Core.Interop;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.Core.Platform;

public enum TrayCommand
{
    None = 0,
    Open = 1,
    TogglePause = 2,
    Exit = 3,
}

/// <summary>
/// Notification-area icon implemented directly on <c>Shell_NotifyIcon</c>. Owns no window;
/// callbacks are delivered to the supplied <see cref="HiddenMessageWindow"/>.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TrayIcon : IDisposable
{
    private readonly IntPtr _owner;
    private readonly uint _id = 1;
    private NativeMethods.NotifyIconData _data;
    private bool _added;
    private bool _disposed;

    public TrayIcon(IntPtr ownerWindow, string tooltip, string? iconPath = null)
    {
        if (ownerWindow == IntPtr.Zero)
        {
            throw new ArgumentException("An owner window is required.", nameof(ownerWindow));
        }

        _owner = ownerWindow;
        IntPtr icon = LoadIcon(iconPath);

        _data = new NativeMethods.NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NotifyIconData>(),
            hWnd = ownerWindow,
            uID = _id,
            uFlags = NativeMethods.NifMessage | NativeMethods.NifIcon | NativeMethods.NifTip,
            uCallbackMessage = NativeMethods.WmTrayCallback,
            hIcon = icon,
            szTip = Truncate(tooltip, 127),
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
        };

        _added = NativeMethods.Shell_NotifyIconW(NativeMethods.NimAdd, ref _data);
        if (!_added)
        {
            Log.Warn("Could not add the notification-area icon.");
        }
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? PauseToggled;

    public event EventHandler? ExitRequested;

    public bool IsPaused { get; private set; }

    public string Tooltip { get; private set; } = string.Empty;

    public void Update(string tooltip, bool paused)
    {
        IsPaused = paused;
        Tooltip = tooltip;
        if (!_added)
        {
            return;
        }

        _data.szTip = Truncate(tooltip, 127);
        _data.uFlags = NativeMethods.NifMessage | NativeMethods.NifIcon | NativeMethods.NifTip;
        NativeMethods.Shell_NotifyIconW(NativeMethods.NimModify, ref _data);
    }

    public void ShowBalloon(string title, string text, bool error = false)
    {
        if (!_added)
        {
            return;
        }

        _data.szInfoTitle = Truncate(title, 63);
        _data.szInfo = Truncate(text, 255);
        _data.dwInfoFlags = error ? NativeMethods.NiifError : NativeMethods.NiifInfo;
        _data.uFlags = NativeMethods.NifInfo;
        NativeMethods.Shell_NotifyIconW(NativeMethods.NimModify, ref _data);
        _data.uFlags = NativeMethods.NifMessage | NativeMethods.NifIcon | NativeMethods.NifTip;
    }

    /// <summary>Handles the mouse message forwarded by the hidden window.</summary>
    public void HandleMessage(int message)
    {
        switch (message)
        {
            case NativeMethods.WmLButtonUp:
            case NativeMethods.WmLButtonDoubleClick:
            case NativeMethods.NinSelect:
            case NativeMethods.NinKeySelect:
                OpenRequested?.Invoke(this, EventArgs.Empty);
                break;
            case NativeMethods.WmRButtonUp:
            case NativeMethods.WmContextMenu:
                ShowMenu();
                break;
        }
    }

    private void ShowMenu()
    {
        IntPtr menu = NativeMethods.CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            NativeMethods.AppendMenuW(menu, NativeMethods.MfString | NativeMethods.MfDefault, (IntPtr)TrayCommand.Open, "打开 Vibrance Studio");
            NativeMethods.AppendMenuW(menu, NativeMethods.MfSeparator, IntPtr.Zero, null);
            NativeMethods.AppendMenuW(
                menu,
                NativeMethods.MfString | (IsPaused ? NativeMethods.MfChecked : 0),
                (IntPtr)TrayCommand.TogglePause,
                "关闭色彩效果（恢复默认）");
            NativeMethods.AppendMenuW(menu, NativeMethods.MfSeparator, IntPtr.Zero, null);
            NativeMethods.AppendMenuW(menu, NativeMethods.MfString, (IntPtr)TrayCommand.Exit, "退出");

            if (!NativeMethods.GetCursorPos(out NativeMethods.Point point))
            {
                return;
            }

            // Required so the menu closes when the user clicks elsewhere.
            NativeMethods.SetForegroundWindow(_owner);
            uint command = NativeMethods.TrackPopupMenuEx(
                menu,
                NativeMethods.TpmLeftAlign | NativeMethods.TpmRightButton | NativeMethods.TpmNonotify | NativeMethods.TpmReturnCmd,
                point.X,
                point.Y,
                _owner,
                IntPtr.Zero);
            NativeMethods.PostMessageW(_owner, NativeMethods.WmNull, IntPtr.Zero, IntPtr.Zero);

            switch ((TrayCommand)command)
            {
                case TrayCommand.Open:
                    OpenRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case TrayCommand.TogglePause:
                    IsPaused = !IsPaused;
                    PauseToggled?.Invoke(this, EventArgs.Empty);
                    break;
                case TrayCommand.Exit:
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        catch (Exception exception)
        {
            Log.Error("Tray menu failed.", exception);
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    private static IntPtr LoadIcon(string? iconPath)
    {
        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
        {
            const uint imageIcon = 1;
            const uint lrLoadFromFile = 0x00000010;
            const uint lrDefaultSize = 0x00000040;
            IntPtr loaded = NativeMethods.LoadImageW(IntPtr.Zero, iconPath, imageIcon, 0, 0, lrLoadFromFile | lrDefaultSize);
            if (loaded != IntPtr.Zero)
            {
                return loaded;
            }
        }

        return NativeMethods.LoadIconW(IntPtr.Zero, (IntPtr)NativeMethods.IdiApplication);
    }

    private static string Truncate(string value, int maxLength) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Length <= maxLength ? value : value[..maxLength];

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_added)
        {
            NativeMethods.Shell_NotifyIconW(NativeMethods.NimDelete, ref _data);
            _added = false;
        }
    }
}
