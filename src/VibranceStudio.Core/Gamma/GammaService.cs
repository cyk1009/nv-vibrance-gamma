using VibranceStudio.Core.Displays;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.Core.Gamma;

public enum GammaApplyStatus
{
    Applied,
    Neutral,
    SkippedDisabled,
    SkippedAdvancedColor,
    FailedRead,
    FailedWrite,
    FailedVerification,
}

public sealed record GammaApplyResult(GammaApplyStatus Status, string DeviceName, string? Detail = null)
{
    public bool Succeeded => Status is GammaApplyStatus.Applied or GammaApplyStatus.Neutral or GammaApplyStatus.SkippedDisabled;

    public override string ToString() =>
        Detail is null ? $"{Status} ({DeviceName})" : $"{Status} ({DeviceName}): {Detail}";
}

/// <summary>
/// Applies gamma ramps, verifies them by reading back, and owns the per-display baseline
/// needed to restore the Windows defaults.
/// </summary>
public sealed class GammaService : IDisposable
{
    private readonly IRampAccess _access;
    private readonly NvApiGammaAccess? _nvGamma;
    private readonly IGammaBaselineStore _baselineStore;
    private readonly Dictionary<string, GammaRamp> _baselines = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _baselineNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GammaRamp> _lastApplied = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private bool _disposed;

    public GammaService(IRampAccess access, IGammaBaselineStore baselineStore, NvApiGammaAccess? nvGamma = null)
    {
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _nvGamma = nvGamma;
        _baselineStore = baselineStore ?? throw new ArgumentNullException(nameof(baselineStore));

        if (OperatingSystem.IsWindows() && _nvGamma?.IsAvailable == true)
        {
            Log.Info("Gamma backend: NVIDIA NVAPI (NvAPI_DISP_SetTargetGammaCorrection).");
        }

        try
        {
            foreach ((string key, GammaBaseline baseline) in _baselineStore.Load())
            {
                _baselines[key] = baseline.Ramp;
                _baselineNames[key] = baseline.FriendlyName;
            }
        }
        catch (Exception exception)
        {
            Log.Warn("Could not load stored gamma baselines.", exception);
        }
    }

    public IReadOnlyDictionary<string, GammaRamp> Baselines
    {
        get
        {
            lock (_gate)
            {
                return new Dictionary<string, GammaRamp>(_baselines, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>Reads and persists the current ramp as the display's baseline. True on success.</summary>
    public bool CaptureBaseline(DisplayInfo display)
    {
        ArgumentNullException.ThrowIfNull(display);

        lock (_gate)
        {
            GammaRamp? current = _access.Read(display.DeviceName);
            if (current is null)
            {
                Log.Warn($"Could not capture the gamma baseline for '{display.DeviceName}'.");
                return false;
            }

            _baselines[display.DeviceName] = current;
            _baselineNames[display.DeviceName] = display.FriendlyName;
            PersistBaselines();
            Log.Info($"Captured gamma baseline for '{display.DeviceName}'.");
            return true;
        }
    }

    public bool HasBaseline(string deviceName) => TryGetBaseline(deviceName, out _);

    public bool TryGetBaseline(string deviceName, out GammaRamp ramp)
    {
        lock (_gate)
        {
            if (_baselines.TryGetValue(deviceName, out GammaRamp? value))
            {
                ramp = value;
                return true;
            }
        }

        ramp = GammaRamp.Identity();
        return false;
    }

    public GammaApplyResult Apply(DisplayInfo display, GammaSettings settings, bool allowAdvancedColor = false)
    {
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(settings);

        if (!settings.Enabled)
        {
            return RestoreCore(display, GammaApplyStatus.SkippedDisabled);
        }

        if (display.Hdr.IsAdvancedColorEnabled && !allowAdvancedColor)
        {
            return new GammaApplyResult(
                GammaApplyStatus.SkippedAdvancedColor,
                display.DeviceName,
                "显示器处于 HDR/ACM 状态，GDI 伽马行为未定义。");
        }

        lock (_gate)
        {
            if (!EnsureBaseline(display))
            {
                return new GammaApplyResult(GammaApplyStatus.FailedRead, display.DeviceName, "无法读取当前伽马 ramp。");
            }

            if (settings.IsNeutral)
            {
                return WriteVerified(
                    display,
                    _baselines[display.DeviceName],
                    GammaApplyStatus.Neutral,
                    previousFallback: null);
            }

            GammaRamp target = GammaCurve.Build(settings);
            return WriteVerified(display, target, GammaApplyStatus.Applied, previousFallback: null);
        }
    }

    public GammaApplyResult Restore(DisplayInfo display) => RestoreCore(display, GammaApplyStatus.Neutral);

    private GammaApplyResult RestoreCore(DisplayInfo display, GammaApplyStatus successStatus)
    {
        lock (_gate)
        {
            if (!EnsureBaseline(display))
            {
                return new GammaApplyResult(GammaApplyStatus.FailedRead, display.DeviceName, "无法读取当前伽马基线。");
            }

            return WriteVerified(display, _baselines[display.DeviceName], successStatus, previousFallback: null);
        }
    }

    /// <summary>Restores every display that has a captured baseline.</summary>
    public void RestoreAll()
    {
        lock (_gate)
        {
            foreach ((string deviceName, GammaRamp ramp) in _baselines)
            {
                var display = new DisplayInfo { DeviceName = deviceName };
                WriteVerified(display, ramp, GammaApplyStatus.Neutral, previousFallback: null);
            }
        }
    }

    /// <summary>Re-applies the last ramp when another program overwrote it. True if repaired.</summary>
    public bool RepairIfDrifted(DisplayInfo display)
    {
        ArgumentNullException.ThrowIfNull(display);

        lock (_gate)
        {
            if (!_lastApplied.TryGetValue(display.DeviceName, out GammaRamp? expected))
            {
                return false;
            }

            if (OperatingSystem.IsWindows() && _nvGamma?.IsAvailable == true)
            {
                // The NVAPI path has no read-back; repairs happen on display/foreground events.
                return false;
            }

            GammaRamp? current = _access.Read(display.DeviceName);
            if (current is null || current.MaxDelta(expected) == 0)
            {
                return false;
            }

            if (!_access.TryWrite(display.DeviceName, expected))
            {
                return false;
            }

            Log.Warn($"Gamma ramp of '{display.DeviceName}' was overwritten; re-applied.");
            return true;
        }
    }

    public void Release(string deviceName)
    {
        lock (_gate)
        {
            _lastApplied.Remove(deviceName);
            _access.Release(deviceName);
        }
    }

    private bool EnsureBaseline(DisplayInfo display)
    {
        if (_baselines.ContainsKey(display.DeviceName))
        {
            return true;
        }

        GammaRamp? current = _access.Read(display.DeviceName);
        if (current is null)
        {
            if (OperatingSystem.IsWindows() && _nvGamma?.IsAvailable == true)
            {
                // NVAPI has no public getter; use identity as the restore baseline.
                current = GammaRamp.Identity();
            }
            else
            {
                return false;
            }
        }

        _baselines[display.DeviceName] = current;
        _baselineNames[display.DeviceName] = display.FriendlyName;
        PersistBaselines();
        return true;
    }

    private GammaApplyResult WriteVerified(
        DisplayInfo display,
        GammaRamp target,
        GammaApplyStatus successStatus,
        GammaRamp? previousFallback)
    {
        string deviceName = display.DeviceName;
        GammaRamp? previous = _lastApplied.TryGetValue(deviceName, out GammaRamp? applied) ? applied : previousFallback;

        if (OperatingSystem.IsWindows() && _nvGamma?.IsAvailable == true && _nvGamma.TryWriteRamp(deviceName, target))
        {
            _lastApplied[deviceName] = target;
            Log.Info($"Applied gamma through NVAPI ({deviceName}).");
            return new GammaApplyResult(successStatus, deviceName);
        }

        if (!_access.TryWrite(deviceName, target))
        {
            return new GammaApplyResult(GammaApplyStatus.FailedWrite, deviceName, "SetDeviceGammaRamp 被拒绝。");
        }

        GammaRamp? readBack = _access.Read(deviceName);
        if (readBack is null)
        {
            AttemptRollback(deviceName, previous);
            return new GammaApplyResult(GammaApplyStatus.FailedRead, deviceName, "写入后无法读回伽马 ramp。");
        }

        int delta = readBack.MaxDelta(target);
        if (delta != 0)
        {
            AttemptRollback(deviceName, previous);
            return new GammaApplyResult(
                GammaApplyStatus.FailedVerification,
                deviceName,
                $"写入未生效（读回偏差 {delta}），该显示器可能不支持硬件伽马。");
        }

        _lastApplied[deviceName] = target;
        return new GammaApplyResult(successStatus, deviceName);
    }

    private void AttemptRollback(string deviceName, GammaRamp? previous)
    {
        GammaRamp? fallback = previous;
        if (fallback is null && _baselines.TryGetValue(deviceName, out GammaRamp? baseline))
        {
            fallback = baseline;
        }

        if (fallback is null)
        {
            return;
        }

        if (_access.TryWrite(deviceName, fallback))
        {
            _lastApplied[deviceName] = fallback;
        }
    }

    private void PersistBaselines()
    {
        try
        {
            _baselineStore.Save(_baselines.ToDictionary(
                pair => pair.Key,
                pair => new GammaBaseline(
                    pair.Key,
                    _baselineNames.TryGetValue(pair.Key, out string? name) ? name : string.Empty,
                    pair.Value,
                    DateTimeOffset.UtcNow),
                StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception exception)
        {
            Log.Warn("Could not persist gamma baselines.", exception);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _access.Dispose();
    }
}
