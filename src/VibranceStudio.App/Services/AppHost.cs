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
    private readonly GammaService _gammaService;
    private bool _disposed;

    public AppHost()
    {
        Settings = _settingsStore.Load();
        _gammaService = new GammaService(_rampAccess, new JsonGammaBaselineStore());
        RefreshDisplays();
    }

    public AppSettings Settings { get; }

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

    public void RestoreAllGamma() => _gammaService.RestoreAll();

    /// <summary>Re-applies saved desktop gamma, e.g. after a display change or at startup.</summary>
    public void ApplyDesktopGammaToAll()
    {
        foreach (DisplayInfo display in Displays)
        {
            GammaSettings settings = Settings.GammaFor(display.DeviceName);
            if (!settings.Enabled)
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
        }
        catch (Exception exception)
        {
            Log.Error("Could not restore gamma during shutdown.", exception);
        }

        _gammaService.Dispose();
    }
}
