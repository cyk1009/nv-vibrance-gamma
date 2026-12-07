using System.Runtime.Versioning;

namespace NvVibranceGamma.Core.Vibrance;

/// <summary>One controllable display exposed by a driver backend.</summary>
public sealed record VibranceDisplay(
    string DeviceName,
    IntPtr Handle,
    int MinLevel,
    int MaxLevel,
    int DefaultLevel)
{
    /// <summary>NVIDIA shows 50% (driver default) to 100% (maximum).</summary>
    public double LevelToPercent(int level)
    {
        if (MaxLevel <= MinLevel)
        {
            return 50;
        }

        int clamped = Math.Clamp(level, MinLevel, MaxLevel);
        return 50.0 + (clamped - MinLevel) * 50.0 / (MaxLevel - MinLevel);
    }

    public int PercentToLevel(double percent)
    {
        if (MaxLevel <= MinLevel)
        {
            return MinLevel;
        }

        double clamped = Math.Clamp(percent, 50, 100);
        return (int)Math.Round(MinLevel + (clamped - 50.0) / 50.0 * (MaxLevel - MinLevel), MidpointRounding.AwayFromZero);
    }

    public string RangeLabel => $"{LevelToPercent(MinLevel):0}%–{LevelToPercent(MaxLevel):0}%（原始 {MinLevel}–{MaxLevel}）";
}

/// <summary>
/// Driver-level "digital vibrance" / saturation backend. Only NVIDIA is implemented; the
/// interface keeps the coordinator independent from the vendor API.
/// </summary>
[SupportedOSPlatform("windows")]
public interface IVibranceBackend : IDisposable
{
    string Name { get; }

    bool IsAvailable { get; }

    string ErrorMessage { get; }

    string GpuName { get; }

    string DriverVersion { get; }

    IReadOnlyList<VibranceDisplay> Displays { get; }

    int GetCurrentLevel(VibranceDisplay display);

    bool SetLevel(VibranceDisplay display, int level);

    /// <summary>Finds the backend display that maps to a GDI device name.</summary>
    VibranceDisplay? FindDisplay(string deviceName);

    /// <summary>
    /// Re-enumerates displays after a mode/topology change. Handles can become stale when
    /// monitors are reconnected, so both the device mapping and driver handles are refreshed.
    /// </summary>
    void RefreshDisplays();
}

/// <summary>Backend used when the vendor API is unavailable; every call is a no-op.</summary>
[SupportedOSPlatform("windows")]
public sealed class NullVibranceBackend : IVibranceBackend
{
    public NullVibranceBackend(string errorMessage)
    {
        ErrorMessage = errorMessage;
    }

    public string Name => "不可用";

    public bool IsAvailable => false;

    public string ErrorMessage { get; }

    public string GpuName => string.Empty;

    public string DriverVersion => string.Empty;

    public IReadOnlyList<VibranceDisplay> Displays => Array.Empty<VibranceDisplay>();

    public int GetCurrentLevel(VibranceDisplay display) => 0;

    public bool SetLevel(VibranceDisplay display, int level) => false;

    public VibranceDisplay? FindDisplay(string deviceName) => null;

    public void RefreshDisplays()
    {
    }

    public void Dispose()
    {
    }
}
