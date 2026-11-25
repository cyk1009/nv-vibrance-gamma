using System.Text;
using VibranceStudio.Core;
using VibranceStudio.Core.Displays;
using VibranceStudio.Core.Gamma;
using VibranceStudio.Core.Logging;

namespace VibranceStudio.SmokeTest;

/// <summary>
/// Hardware/self-check console for the parts that cannot be exercised by unit tests:
/// display enumeration and real gamma ramps. Run on Windows.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        TrySetUtf8();
        AppPaths.EnsureDataDirectory();
        Log.Initialize(AppPaths.LogFile);

        Console.WriteLine($"{AppPaths.ProductName} smoke test");
        Console.WriteLine($"  OS         : {Environment.OSVersion}");
        Console.WriteLine($"  64-bit     : {Environment.Is64BitOperatingSystem}");
        Console.WriteLine($"  Data folder: {AppPaths.DataDirectory}");
        Console.WriteLine($"  Log        : {AppPaths.LogFile}");
        Console.WriteLine();

        if (args.Length == 0 || HasFlag(args, "--help"))
        {
            PrintUsage();
            return 0;
        }

        string[] supported = { "--list-displays", "--gamma-test", "--all" };
        foreach (string argument in args)
        {
            if (!supported.Contains(argument, StringComparer.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine($"Unknown command '{argument}'.");
                PrintUsage();
                return 2;
            }
        }

        int failures = 0;
        if (HasFlag(args, "--list-displays") || HasFlag(args, "--all"))
        {
            failures += ListDisplays();
        }

        if (HasFlag(args, "--gamma-test") || HasFlag(args, "--all"))
        {
            failures += GammaTest();
        }

        return failures == 0 ? 0 : 1;
    }

    private static int ListDisplays()
    {
        Console.WriteLine("== displays ==");
        IReadOnlyList<DisplayInfo> displays;
        try
        {
            displays = new DisplayService().Refresh();
        }
        catch (Exception exception)
        {
            Console.WriteLine($"FAIL: display enumeration threw {exception.GetType().Name}: {exception.Message}");
            return 1;
        }

        if (displays.Count == 0)
        {
            Console.WriteLine("FAIL: no displays detected.");
            return 1;
        }

        for (int index = 0; index < displays.Count; index++)
        {
            DisplayInfo display = displays[index];
            string primary = display.IsPrimary ? " [primary]" : string.Empty;
            Console.WriteLine($"  [{index}] {display.DeviceName}{primary}");
            Console.WriteLine($"      name      : {display.DisplayLabel}");
            Console.WriteLine($"      mode      : {display.ResolutionLabel}");
            Console.WriteLine($"      advanced  : {display.Hdr.Describe()}");
            if (!string.IsNullOrEmpty(display.MonitorPath))
            {
                Console.WriteLine($"      path      : {display.MonitorPath}");
            }
        }

        return 0;
    }

    private static int GammaTest()
    {
        Console.WriteLine();
        Console.WriteLine("== gamma test (screen colors change briefly) ==");

        IReadOnlyList<DisplayInfo> displays = new DisplayService().Refresh();
        if (displays.Count == 0)
        {
            Console.WriteLine("FAIL: no displays detected.");
            return 1;
        }

        using var access = new GdiGammaRampAccess();
        using var service = new GammaService(access, new JsonGammaBaselineStore());

        var settings = new GammaSettings { Gamma = 1.2, Brightness = 5 };
        GammaRamp expected = GammaCurve.Build(settings);
        int failures = 0;

        foreach (DisplayInfo display in displays)
        {
            Console.Write($"  {display.DeviceName} ({display.DisplayLabel}): ");

            if (display.Hdr.IsAdvancedColorEnabled)
            {
                Console.WriteLine($"SKIP ({display.Hdr.Describe()})");
                continue;
            }

            GammaRamp? baseline = access.Read(display.DeviceName);
            if (baseline is null)
            {
                Console.WriteLine("FAIL (baseline read failed)");
                failures++;
                continue;
            }

            GammaApplyResult applied = service.Apply(display, settings);
            GammaRamp? afterApply = access.Read(display.DeviceName);
            bool applyOk = applied.Status == GammaApplyStatus.Applied
                && afterApply is not null
                && afterApply.MaxDelta(expected) == 0;

            GammaApplyResult restored = service.Restore(display);
            GammaRamp? afterRestore = access.Read(display.DeviceName);
            bool restoreOk = restored.Status == GammaApplyStatus.Neutral
                && afterRestore is not null
                && afterRestore.MaxDelta(baseline) == 0;

            if (applyOk && restoreOk)
            {
                Console.WriteLine("PASS");
            }
            else
            {
                Console.WriteLine($"FAIL (apply={applied.Status}, restore={restored.Status})");
                failures++;
            }
        }

        if (failures == 0)
        {
            Console.WriteLine("gamma test: PASS");
        }

        return failures;
    }

    private static bool HasFlag(string[] args, string flag) =>
        args.Contains(flag, StringComparer.OrdinalIgnoreCase);

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: VibranceStudio.SmokeTest [command]");
        Console.WriteLine();
        Console.WriteLine("  --list-displays   Enumerate monitors, modes and HDR/ACM state");
        Console.WriteLine("  --gamma-test      Apply a test ramp, verify read-back, restore baseline");
        Console.WriteLine("  --all             Run every check");
        Console.WriteLine("  --help            Show this help");
    }

    private static void TrySetUtf8()
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
            // Redirected output without a console; keep the default encoding.
        }
    }
}
