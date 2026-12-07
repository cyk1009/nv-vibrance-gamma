using NvVibranceGamma.Core.Profiles;
using NvVibranceGamma.Core.Vibrance;

namespace NvVibranceGamma.App.Services;

/// <summary>Wallet around the vendor backend: selects it according to the saved preference.</summary>
public sealed class VibranceService : IDisposable
{
    private readonly IVibranceBackend _backend;

    public VibranceService(BackendPreference preference)
    {
        // Only NVIDIA is implemented. An explicit NVIDIA preference must not silently fall
        // back to another vendor; Auto simply tries the available backend.
        var nvidia = new NvApiVibranceBackend();
        if (nvidia.IsAvailable)
        {
            _backend = nvidia;
        }
        else
        {
            _backend = new NullVibranceBackend(nvidia.ErrorMessage);
            nvidia.Dispose();
        }
    }

    public bool IsAvailable => _backend.IsAvailable;

    public string Name => _backend.Name;

    public string GpuName => _backend.GpuName;

    public string DriverVersion => _backend.DriverVersion;

    public string ErrorMessage => _backend.ErrorMessage;

    public IReadOnlyList<VibranceDisplay> Displays => _backend.Displays;

    /// <summary>Restores every display to the driver's default DVC level (50%).</summary>
    public bool ResetToDefault()
    {
        if (!_backend.IsAvailable)
        {
            return false;
        }

        bool success = true;
        foreach (VibranceDisplay display in _backend.Displays)
        {
            success &= _backend.SetLevel(display, display.DefaultLevel);
        }

        return success;
    }

    public void RefreshDisplays()
    {
        if (_backend.IsAvailable)
        {
            _backend.RefreshDisplays();
        }
    }

    public int CurrentLevel(VibranceDisplay display) => _backend.GetCurrentLevel(display);

    public double CurrentPercent(VibranceDisplay display)
    {
        int level = CurrentLevel(display);
        return level < 0 ? double.NaN : display.LevelToPercent(level);
    }

    /// <summary>Sets every display, or only <paramref name="onlyDeviceName"/> when specified.</summary>
    public bool SetPercent(double percent, string? onlyDeviceName = null)
    {
        if (!_backend.IsAvailable)
        {
            return false;
        }

        bool success = true;
        foreach (VibranceDisplay display in _backend.Displays)
        {
            if (onlyDeviceName is not null &&
                !string.Equals(display.DeviceName, onlyDeviceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            success &= _backend.SetLevel(display, display.PercentToLevel(percent));
        }

        return success;
    }

    public void Dispose() => _backend.Dispose();
}
