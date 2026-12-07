using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NvVibranceGamma.Core.Interop;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Displays;

/// <summary>Enumerates monitors, current modes and HDR/advanced-color state.</summary>
[SupportedOSPlatform("windows")]
public sealed class DisplayService
{
    private const int EnumCurrentSettings = -1;
    private const int MonitorDefaultToNearest = 2;
    private const int MonitorInfoPrimary = 0x00000001;

    private readonly MonitorEnumProc _monitorProc;
    private List<DisplayInfo> _displays = new();

    public DisplayService()
    {
        _monitorProc = OnMonitor;
    }

    public IReadOnlyList<DisplayInfo> Displays => _displays;

    public DisplayInfo? Primary => _displays.FirstOrDefault(display => display.IsPrimary) ?? _displays.FirstOrDefault();

    /// <summary>Re-enumerates monitors. Safe to call from the UI thread.</summary>
    public IReadOnlyList<DisplayInfo> Refresh()
    {
        IReadOnlyList<DisplayConfigInterop.ActiveTarget> targets;
        try
        {
            targets = DisplayConfigInterop.QueryActiveTargets();
        }
        catch (Exception exception)
        {
            Log.Warn("DisplayConfig enumeration failed; falling back to GDI monitors.", exception);
            targets = Array.Empty<DisplayConfigInterop.ActiveTarget>();
        }

        var targetsByName = new Dictionary<string, DisplayConfigInterop.ActiveTarget>(StringComparer.OrdinalIgnoreCase);
        foreach (DisplayConfigInterop.ActiveTarget target in targets)
        {
            targetsByName[target.GdiDeviceName] = target;
        }

        var displays = new List<DisplayInfo>();
        _monitorBuffer.Clear();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, _monitorProc, IntPtr.Zero);
        foreach ((string deviceName, bool isPrimary) in _monitorBuffer)
        {
            targetsByName.TryGetValue(deviceName, out DisplayConfigInterop.ActiveTarget? target);
            (uint width, uint height, uint refresh) = GetCurrentMode(deviceName);

            displays.Add(new DisplayInfo
            {
                DeviceName = deviceName,
                FriendlyName = target?.FriendlyName ?? string.Empty,
                MonitorPath = target?.MonitorPath ?? string.Empty,
                IsPrimary = isPrimary,
                Width = (int)width,
                Height = (int)height,
                RefreshHz = (int)refresh,
                Hdr = target?.Hdr ?? HdrState.Unsupported,
                EdidGamma = TryReadEdidGamma(target?.MonitorPath ?? string.Empty),
            });
        }

        _displays = displays;
        return displays;
    }

    /// <summary>Finds the display that currently hosts a window (used for profile switching).</summary>
    public DisplayInfo? FromWindowHandle(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return null;
        }

        var info = new MonitorInfoEx { cbSize = (uint)Marshal.SizeOf<MonitorInfoEx>() };
        if (!GetMonitorInfoW(monitor, ref info))
        {
            return null;
        }

        string deviceName = info.szDevice;
        return _displays.FirstOrDefault(display => string.Equals(display.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
    }

    private const uint KeyRead = 0x20019;
    private const uint RegBinary = 3;
    private static readonly IntPtr HkeyLocalMachine = new(unchecked((int)0x80000002));

    /// <summary>Reads the EDID gamma byte (0x17) through the monitor's registry key.</summary>
    private static double? TryReadEdidGamma(string monitorPath)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(monitorPath))
        {
            return null;
        }

        string path = monitorPath;
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        int guidSeparator = path.LastIndexOf('#');
        if (guidSeparator > 0)
        {
            path = path[..guidSeparator];
        }

        string keyPath = @"SYSTEM\CurrentControlSet\Enum\" + path.Replace('#', '\\') + @"\Device Parameters";
        if (RegOpenKeyExW(HkeyLocalMachine, keyPath, 0, KeyRead, out IntPtr key) != 0)
        {
            return null;
        }

        try
        {
            uint type = 0;
            uint size = 0;
            int status = RegQueryValueExW(key, "EDID", IntPtr.Zero, out type, null, ref size);
            const int ErrorMoreData = 234;
            if ((status != 0 && status != ErrorMoreData) || type != RegBinary || size < 128)
            {
                return null;
            }

            var data = new byte[size];
            if (RegQueryValueExW(key, "EDID", IntPtr.Zero, out type, data, ref size) != 0)
            {
                return null;
            }

            byte gammaByte = data[0x17];
            return gammaByte is 0 or 0xFF ? null : (gammaByte + 100) / 100.0;
        }
        finally
        {
            RegCloseKey(key);
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int RegOpenKeyExW(IntPtr hKey, string subKey, uint options, uint samDesired, out IntPtr result);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int RegQueryValueExW(IntPtr hKey, string valueName, IntPtr reserved, out uint type, byte[]? data, ref uint dataSize);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern int RegCloseKey(IntPtr hKey);

    private bool OnMonitor(IntPtr hMonitor, IntPtr hdc, ref Rect rect, IntPtr data)
    {
        var info = new MonitorInfoEx { cbSize = (uint)Marshal.SizeOf<MonitorInfoEx>() };
        if (GetMonitorInfoW(hMonitor, ref info))
        {
            bool isPrimary = (info.dwFlags & MonitorInfoPrimary) != 0;
            _monitorBuffer.Add((info.szDevice, isPrimary));
        }

        return true;
    }

    private readonly List<(string DeviceName, bool IsPrimary)> _monitorBuffer = new();

    private (uint Width, uint Height, uint Refresh) GetCurrentMode(string deviceName)
    {
        var mode = new DevModeW { dmSize = (ushort)Marshal.SizeOf<DevModeW>() };
        if (!EnumDisplaySettingsExW(deviceName, EnumCurrentSettings, ref mode, 0))
        {
            return (0, 0, 0);
        }

        return (mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public uint cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    /// <summary>DEVMODEW subset via documented offsets (total size 220 on 64-bit).</summary>
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DevModeW
    {
        [FieldOffset(68)]
        public ushort dmSize;

        [FieldOffset(72)]
        public uint dmFields;

        [FieldOffset(168)]
        public uint dmBitsPerPel;

        [FieldOffset(172)]
        public uint dmPelsWidth;

        [FieldOffset(176)]
        public uint dmPelsHeight;

        [FieldOffset(184)]
        public uint dmDisplayFrequency;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref Rect rect, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clipRect, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MonitorInfoEx info);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsExW(string deviceName, int modeNum, ref DevModeW devMode, uint flags);
}
