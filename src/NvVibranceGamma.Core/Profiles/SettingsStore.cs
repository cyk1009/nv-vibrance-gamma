namespace NvVibranceGamma.Core.Profiles;

/// <summary>Loads and saves <see cref="AppSettings"/> with schema-version validation.</summary>
public sealed class SettingsStore
{
    private readonly IJsonFileStore _store;
    private readonly string _path;

    public SettingsStore()
        : this(new JsonFileStore(), AppPaths.SettingsFile)
    {
    }

    public SettingsStore(IJsonFileStore store, string path)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _path = string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("Path is required.", nameof(path)) : path;
    }

    public string Path => _path;

    public AppSettings Load()
    {
        AppSettings settings = _store.Load(_path, static () => new AppSettings());
        return Normalize(settings);
    }

    public bool Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        return _store.Save(_path, settings);
    }

    public static AppSettings Normalize(AppSettings settings)
    {
        settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        settings.DesktopVibrance = Math.Clamp(settings.DesktopVibrance, 50, 100);
        settings.DesktopGamma = (settings.DesktopGamma ?? Gamma.GammaSettings.Default).Normalized();
        settings.Automation ??= new AutomationSettings();
        settings.PerDisplayGamma = new Dictionary<string, Gamma.GammaSettings>(
            settings.PerDisplayGamma ?? new Dictionary<string, Gamma.GammaSettings>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (string key in settings.PerDisplayGamma.Keys.ToList())
        {
            settings.PerDisplayGamma[key] = (settings.PerDisplayGamma[key] ?? Gamma.GammaSettings.Default).Normalized();
        }

        return settings;
    }
}
