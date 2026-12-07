using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Gamma;

/// <summary>GDI implementation of <see cref="IRampAccess"/>: one cached DC per display.</summary>
[SupportedOSPlatform("windows")]
public sealed class GdiGammaRampAccess : IRampAccess
{
    private readonly Dictionary<string, IntPtr> _deviceContexts = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public GammaRamp? Read(string deviceName)
    {
        IntPtr dc = GetDeviceContext(deviceName);
        if (dc == IntPtr.Zero)
        {
            return null;
        }

        var values = new ushort[GammaRamp.ValueCount];
        if (!GetDeviceGammaRamp(dc, values))
        {
            Log.Warn($"GetDeviceGammaRamp failed for '{deviceName}' (error {Marshal.GetLastWin32Error()}).");
            return null;
        }

        return GammaRamp.FromValues(values);
    }

    public bool TryWrite(string deviceName, GammaRamp ramp)
    {
        ArgumentNullException.ThrowIfNull(ramp);

        IntPtr dc = GetDeviceContext(deviceName);
        if (dc == IntPtr.Zero)
        {
            return false;
        }

        bool result = SetDeviceGammaRamp(dc, ramp.ToArray());
        if (!result)
        {
            Log.Warn($"SetDeviceGammaRamp failed for '{deviceName}' (error {Marshal.GetLastWin32Error()}).");
        }

        return result;
    }

    public void Release(string deviceName)
    {
        if (_deviceContexts.Remove(deviceName, out IntPtr dc))
        {
            DeleteDC(dc);
        }
    }

    private IntPtr GetDeviceContext(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return IntPtr.Zero;
        }

        if (_deviceContexts.TryGetValue(deviceName, out IntPtr existing))
        {
            return existing;
        }

        IntPtr dc = CreateDCW("DISPLAY", deviceName, null, IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            Log.Warn($"CreateDC failed for '{deviceName}' (error {Marshal.GetLastWin32Error()}).");
            return IntPtr.Zero;
        }

        _deviceContexts[deviceName] = dc;
        return dc;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (IntPtr dc in _deviceContexts.Values)
        {
            DeleteDC(dc);
        }

        _deviceContexts.Clear();
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDCW(string? driver, string device, string? port, IntPtr devMode);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] ramp);
}
