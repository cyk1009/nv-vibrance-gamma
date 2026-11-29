using System.Text.Json.Serialization;
using VibranceStudio.Core.Gamma;

namespace VibranceStudio.Core.Profiles;

public enum BackendPreference
{
    Auto = 0,
    Nvidia = 1,
}

public enum AppLanguage
{
    System = 0,
    ZhCn = 1,
    EnUs = 2,
}

public enum AppTheme
{
    System = 0,
    Light = 1,
    Dark = 2,
}

public enum HotkeyPreset
{
    None = 0,
    CtrlAltV = 1,
    CtrlAltG = 2,
}

/// <summary>Automatic game-profile switching options.</summary>
public sealed class AutomationSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>When true only the display hosting the game gets the game levels.</summary>
    public bool PrimaryDisplayOnly { get; set; }

    /// <summary>
    /// When true, losing the foreground does not restore the desktop; game colours stay
    /// applied until the matched game process exits.
    /// </summary>
    public bool RestoreOnGameExit { get; set; }
}

/// <summary>Persisted in <c>settings.json</c>.</summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public BackendPreference Backend { get; set; } = BackendPreference.Auto;

    public bool LaunchAtStartup { get; set; }

    public bool StartMinimized { get; set; } = true;

    public bool CloseToTray { get; set; } = true;

    /// <summary>Periodically re-applies the gamma ramp when another program overwrites it.</summary>
    public bool AutoRepairGamma { get; set; }

    /// <summary>Allow writing a gamma ramp on displays that report HDR/advanced color.</summary>
    public bool ApplyGammaInHdr { get; set; }

    public AppLanguage Language { get; set; } = AppLanguage.System;

    public AppTheme Theme { get; set; } = AppTheme.System;

    /// <summary>Shortcut that toggles automation; change applies immediately.</summary>
    public HotkeyPreset Hotkey { get; set; } = HotkeyPreset.CtrlAltV;

    public AutomationSettings Automation { get; set; } = new();

    /// <summary>Desktop vibrance in percent (50 = driver default, 100 = maximum).</summary>
    public double DesktopVibrance { get; set; } = 50;

    /// <summary>Set after the current driver level has been adopted as the desktop value.</summary>
    public bool VibranceInitialized { get; set; }

    public GammaSettings DesktopGamma { get; set; } = GammaSettings.Default;

    /// <summary>Per-display overrides keyed by GDI device name (e.g. <c>\\.\DISPLAY1</c>).</summary>
    public Dictionary<string, GammaSettings> PerDisplayGamma { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool HasPerDisplayOverrides => PerDisplayGamma.Count > 0;

    public GammaSettings GammaFor(string deviceName)
    {
        if (!string.IsNullOrEmpty(deviceName) && PerDisplayGamma.TryGetValue(deviceName, out GammaSettings? perDisplay))
        {
            return perDisplay;
        }

        return DesktopGamma;
    }
}
