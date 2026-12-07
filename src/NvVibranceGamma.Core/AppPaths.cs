namespace NvVibranceGamma.Core;

/// <summary>
/// Well-known file system locations used by the application. Everything the app owns lives
/// under <c>%LOCALAPPDATA%\NvVibranceGamma</c>; the legacy vibranceGUI folder is read-only and
/// only touched by the optional importer.
/// </summary>
public static class AppPaths
{
    public const string ProductName = "NV数字亮丽+伽马值调整";
    public const string FolderName = "NvVibranceGamma";
    public const string ExecutableName = "NvVibranceGamma.exe";

    /// <summary>Name of the pre-rename product, used only for one-time migration.</summary>
    public const string LegacyFolderName = "VibranceStudio";
    public const string LegacyExecutableName = "VibranceStudio.exe";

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

    /// <summary>
    /// Copies the pre-rename settings, profiles and gamma baseline into the new data folder.
    /// Existing files are never overwritten and the old folder is left untouched.
    /// </summary>
    public static void MigrateLegacyData()
    {
        string legacyDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            LegacyFolderName);

        if (string.Equals(legacyDirectory, DataDirectory, StringComparison.OrdinalIgnoreCase) ||
            !Directory.Exists(legacyDirectory))
        {
            return;
        }

        string[] files = { "settings.json", "profiles.json", "gamma-baseline.json" };
        foreach (string file in files)
        {
            string source = Path.Combine(legacyDirectory, file);
            string destination = Path.Combine(DataDirectory, file);
            if (!File.Exists(source) || File.Exists(destination))
            {
                continue;
            }

            try
            {
                File.Copy(source, destination);
                Logging.Log.Info($"Migrated legacy data file '{file}' from {legacyDirectory}.");
            }
            catch (Exception exception)
            {
                Logging.Log.Warn($"Could not migrate legacy data file '{file}'.", exception);
            }
        }
    }
}
