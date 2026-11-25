using System.Runtime.Versioning;
using VibranceStudio.Core.Interop.NvApi;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.Core.Vibrance;

/// <summary>NVIDIA digital vibrance backend built on the managed NVAPI binding.</summary>
[SupportedOSPlatform("windows")]
public sealed class NvApiVibranceBackend : IVibranceBackend
{
    private readonly NvApiNative _api = new();
    private readonly List<VibranceDisplay> _displays = new();
    private bool _disposed;

    public NvApiVibranceBackend()
    {
        if (_api.TryInitialize(out string error))
        {
            foreach (NvApiNative.NativeDisplay display in _api.Displays)
            {
                _displays.Add(new VibranceDisplay(
                    display.DeviceName,
                    display.Handle,
                    display.MinLevel,
                    display.MaxLevel,
                    display.DefaultLevel));
            }

            return;
        }

        ErrorMessage = error;
        Log.Warn($"NVIDIA vibrance backend unavailable: {error}");
    }

    public string Name => "NVIDIA";

    public bool IsAvailable => _api.IsInitialized && _displays.Count > 0;

    public string ErrorMessage { get; } = string.Empty;

    public string GpuName => _api.GpuName;

    public string DriverVersion => _api.DriverVersion;

    public IReadOnlyList<VibranceDisplay> Displays => _displays;

    public int GetCurrentLevel(VibranceDisplay display)
    {
        ArgumentNullException.ThrowIfNull(display);
        return _api.GetCurrentLevel(display.Handle);
    }

    public bool SetLevel(VibranceDisplay display, int level)
    {
        ArgumentNullException.ThrowIfNull(display);
        int clamped = Math.Clamp(level, display.MinLevel, display.MaxLevel);
        return _api.SetLevel(display.Handle, clamped);
    }

    /// <summary>Diagnostics helper used by the smoke-test probe.</summary>
    public string DumpInfo(VibranceDisplay display) => _api.DumpDvcInfo(display.Handle);

    public VibranceDisplay? FindDisplay(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return null;
        }

        return _displays.FirstOrDefault(display =>
            string.Equals(display.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _api.Dispose();
    }
}
