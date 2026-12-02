using Microsoft.UI.Dispatching;
using VibranceStudio.Core;
using VibranceStudio.Core.Displays;
using VibranceStudio.Core.Gamma;
using VibranceStudio.Core.Logging;
using VibranceStudio.Core.Profiles;

namespace VibranceStudio.App.Services;

/// <summary>
/// Composition root. Owns the settings store, display service and gamma engine, and exposes
/// the small surface the pages bind against. Later phases add the vibrance backend and the
/// profile coordinator here.
/// </summary>
public sealed class AppHost : IDisposable
{
    private readonly SettingsStore _settingsStore = new();
    private readonly DisplayService _displayService = new();
    private readonly GdiGammaRampAccess _rampAccess = new();
    private readonly NvApiGammaAccess _nvGammaAccess = new();
    private readonly GammaService _gammaService;
    private DispatcherQueueTimer? _repairTimer;
    private bool _disposed;

    public AppHost()
    {
        Settings = _settingsStore.Load();
        _gammaService = new GammaService(_rampAccess, new JsonGammaBaselineStore(), _nvGammaAccess);
        RefreshDisplays();

        if (Settings.AutoRepairGamma)
        {
            SetAutoRepair(true);
        }
    }

    public AppSettings Settings { get; private set; }

    public IReadOnlyList<DisplayInfo> Displays { get; private set; } = Array.Empty<DisplayInfo>();

    public event EventHandler<IReadOnlyList<DisplayInfo>>? DisplaysChanged;

    public string DataDirectory => AppPaths.DataDirectory;

    public IReadOnlyList<DisplayInfo> RefreshDisplays()
    {
        try
        {
            Displays = _displayService.Refresh();
        }
        catch (Exception exception)
        {
            Log.Error("Display enumeration failed.", exception);
            Displays = Array.Empty<DisplayInfo>();
        }

        DisplaysChanged?.Invoke(this, Displays);
        return Displays;
    }

    public GammaApplyResult ApplyGamma(DisplayInfo display, GammaSettings settings) =>
        _gammaService.Apply(display, settings, Settings.ApplyGammaInHdr);

    public GammaApplyResult RestoreGamma(DisplayInfo display) => _gammaService.Restore(display);

    public GammaRamp? GetBaseline(string deviceName) =>
        _gammaService.TryGetBaseline(deviceName, out GammaRamp ramp) ? ramp : null;

    public DisplayInfo? DisplayForWindow(IntPtr hwnd) => _displayService.FromWindowHandle(hwnd);

    /// <summary>Applies gamma to every display, or only to one when a device name is given.</summary>
    public GammaApplyResult ApplyGammaTo(GammaSettings settings, string? onlyDeviceName = null)
    {
        GammaApplyResult result = new(GammaApplyStatus.Neutral, onlyDeviceName ?? string.Empty);
        foreach (DisplayInfo display in Displays)
        {
            if (onlyDeviceName is not null &&
                !string.Equals(display.DeviceName, onlyDeviceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            result = ApplyGamma(display, settings);
        }

        return result;
    }

    public void RestoreAllGamma() => _gammaService.RestoreAll();

    /// <summary>
    /// Re-applies saved desktop gamma. <paramref name="restoreNeutral"/> writes the captured
    /// Windows baseline back when the desktop setting is neutral; use it when leaving a game
    /// profile so an override cannot linger. At startup it stays false to avoid fighting Night Light.
    /// </summary>
    public void ApplyDesktopGammaToAll(bool restoreNeutral = false)
    {
        foreach (DisplayInfo display in Displays)
        {
            GammaSettings settings = Settings.GammaFor(display.DeviceName);
            if (!settings.Enabled || (settings.IsNeutral && restoreNeutral))
            {
                _gammaService.Restore(display);
                continue;
            }

            // A neutral ramp is left untouched so the app does not fight Windows Night Light.
            if (settings.IsNeutral)
            {
                continue;
            }

            GammaApplyResult result = _gammaService.Apply(display, settings, Settings.ApplyGammaInHdr);
            if (!result.Succeeded)
            {
                Log.Warn($"Desktop gamma not applied: {result}");
            }
        }
    }

    /// <summary>Persists gamma for one display, either globally or as a per-display override.</summary>
    public void SaveGamma(string deviceName, GammaSettings settings)
    {
        if (settings.ApplyToAllDisplays)
        {
            Settings.DesktopGamma = settings;
            Settings.PerDisplayGamma.Clear();
        }
        else
        {
            Settings.PerDisplayGamma[deviceName] = settings;
        }

        Save();
    }

    public bool Save() => _settingsStore.Save(Settings);

    /// <summary>Periodic check that re-applies the gamma ramp if another program replaced it.</summary>
    public void SetAutoRepair(bool enabled)
    {
        Settings.AutoRepairGamma = enabled;
        Save();

        if (!enabled)
        {
            if (_repairTimer is not null)
            {
                _repairTimer.Stop();
            }

            return;
        }

        if (_repairTimer is null)
        {
            DispatcherQueue? queue = DispatcherQueue.GetForCurrentThread();
            if (queue is null)
            {
                return;
            }

            _repairTimer = queue.CreateTimer();
            _repairTimer.Interval = TimeSpan.FromSeconds(5);
            _repairTimer.IsRepeating = true;
            _repairTimer.Tick += OnRepairTick;
        }

        _repairTimer.Start();
    }

    public void ResetSettings()
    {
        Settings = new AppSettings();
        Save();
    }

    private void OnRepairTick(DispatcherQueueTimer sender, object args)
    {
        foreach (DisplayInfo display in Displays)
        {
            _gammaService.RepairIfDrifted(display);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _gammaService.RestoreAll();
        _nvGammaAccess.Dispose();
        }
        catch (Exception exception)
        {
            Log.Error("Could not restore gamma during shutdown.", exception);
        }

        if (_repairTimer is not null)
        {
            _repairTimer.Stop();
            _repairTimer.Tick -= OnRepairTick;
        }

        _gammaService.Dispose();
    }
}
