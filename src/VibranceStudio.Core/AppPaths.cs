namespace VibranceStudio.Core;

/// <summary>
/// Well-known file system locations used by the application. Everything the app owns lives
/// under <c>%LOCALAPPDATA%\VibranceStudio</c>; the legacy vibranceGUI folder is read-only and
/// only touched by the optional importer.
/// </summary>
public static class AppPaths
{
    public const string ProductName = "Vibrance Studio";
    public const string FolderName = "VibranceStudio";
    public const string ExecutableName = "VibranceStudio.exe";

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName);

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public static string ProfilesFile => Path.Combine(DataDirectory, "profiles.json");

    public static string GammaBaselineFile => Path.Combine(DataDirectory, "gamma-baseline.json");

    public static string LogsDirectory => Path.Combine(DataDirectory, "logs");

    public static string LogFile => Path.Combine(LogsDirectory, "app.log");

    /// <summary>Folder used by the original vibranceGUI/vibranceGUIx. Never written by this app.</summary>
    public static string LegacyDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "vibranceGUI");

    public static void EnsureDataDirectory()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
