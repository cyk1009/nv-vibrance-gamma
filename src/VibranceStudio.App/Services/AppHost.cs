using VibranceStudio.Core;
using VibranceStudio.Core.Profiles;

namespace VibranceStudio.App.Services;

/// <summary>
/// Composition root for the shell. Later phases add the display, gamma, vibrance and
/// profile services here instead of spreading them across pages.
/// </summary>
public sealed class AppHost
{
    private readonly SettingsStore _settingsStore = new();

    public AppHost()
    {
        Settings = _settingsStore.Load();
    }

    public AppSettings Settings { get; }

    public string DataDirectory => AppPaths.DataDirectory;

    public bool Save() => _settingsStore.Save(Settings);
}
