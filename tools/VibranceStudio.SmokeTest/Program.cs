using VibranceStudio.Core;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.SmokeTest;

/// <summary>
/// Hardware/self-check console used to verify the pieces that cannot be exercised by
/// unit tests (display enumeration, gamma ramps, NVAPI). Commands are added per phase.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        AppPaths.EnsureDataDirectory();
        Log.Initialize(AppPaths.LogFile);

        Console.WriteLine($"{AppPaths.ProductName} smoke test");
        Console.WriteLine($"  OS           : {Environment.OSVersion}");
        Console.WriteLine($"  64-bit       : {Environment.Is64BitOperatingSystem}");
        Console.WriteLine($"  Data folder  : {AppPaths.DataDirectory}");
        Console.WriteLine($"  Settings     : {AppPaths.SettingsFile}");
        Console.WriteLine($"  Log          : {AppPaths.LogFile}");
        Console.WriteLine();

        var settingsStore = new Core.Profiles.SettingsStore();
        Core.Profiles.AppSettings settings = settingsStore.Load();
        Console.WriteLine($"  Settings loaded (schema {settings.SchemaVersion}, backend {settings.Backend}).");

        if (args.Length == 0)
        {
            Console.WriteLine();
            Console.WriteLine("Available commands (added in later phases): --list-displays, --gamma-test, --vibrance-test");
            return 0;
        }

        Console.Error.WriteLine($"Unknown command '{args[0]}'. This build only supports no arguments (P0).");
        return 2;
    }
}
