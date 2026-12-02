using System.Text;
using VibranceStudio.Core;
using VibranceStudio.Core.Displays;
using VibranceStudio.Core.Gamma;
using VibranceStudio.Core.Logging;
using VibranceStudio.Core.Vibrance;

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

        string[] supported = { "--list-displays", "--gamma-test", "--gamma-info", "--vibrance-test", "--vibrance-probe", "--vibrance-info", "--vibrance-set", "--restore-baseline", "--nvgamma-test", "--all" };
        for (int index = 0; index < args.Length; index++)
        {
            string argument = args[index];
            if (argument.Equals("--vibrance-set", StringComparison.OrdinalIgnoreCase))
            {
                index++; // Skip the percentage value.
                continue;
            }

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

        if (HasFlag(args, "--gamma-info"))
        {
            failures += GammaInfo();
        }

        if (HasFlag(args, "--gamma-test") || HasFlag(args, "--all"))
        {
            failures += GammaTest();
        }

        if (HasFlag(args, "--vibrance-test"))
        {
            failures += VibranceTest();
        }

        if (HasFlag(args, "--vibrance-info"))
        {
            failures += VibranceInfo();
        }

        if (HasFlag(args, "--vibrance-probe"))
        {
            failures += VibranceProbe();
        }

        int setIndex = Array.FindIndex(args, a => a.Equals("--vibrance-set", StringComparison.OrdinalIgnoreCase));
        if (setIndex >= 0)
        {
            if (setIndex + 1 >= args.Length || !double.TryParse(args[setIndex + 1], out double percent))
            {
                Console.Error.WriteLine("--vibrance-set requires a percentage, e.g. --vibrance-set 90");
                return 2;
            }

            failures += VibranceSet(percent);
        }

        if (HasFlag(args, "--restore-baseline"))
        {
            failures += RestoreBaseline();
        }

        if (HasFlag(args, "--nvgamma-test"))
        {
            failures += NvGammaTest();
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

    /// <summary>Read-only snapshot of the current gamma ramp mid-tones.</summary>
    private static int GammaInfo()
    {
        Console.WriteLine();
        Console.WriteLine("== gamma info ==");
        IReadOnlyList<DisplayInfo> displays = new DisplayService().Refresh();
        using var access = new GdiGammaRampAccess();

        foreach (DisplayInfo display in displays)
        {
            GammaRamp? ramp = access.Read(display.DeviceName);
            if (ramp is null)
            {
                Console.WriteLine($"  {display.DeviceName}: unreadable");
                continue;
            }

            Console.WriteLine(
                $"  {display.DeviceName}: identity={ramp.IsIdentity()} " +
                $"midtone R={ramp[0, 128] / 257.0:0.0}% G={ramp[1, 128] / 257.0:0.0}% B={ramp[2, 128] / 257.0:0.0}%");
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

    private static int NvGammaTest()
    {
        Console.WriteLine("== NVIDIA gamma (NvAPI_DISP_SetTargetGammaCorrection) ==");
        using var nv = new NvApiGammaAccess();
        if (!nv.IsAvailable)
        {
            Console.WriteLine($"FAIL: {nv.ErrorMessage}");
            return 1;
        }

        IReadOnlyList<DisplayInfo> displays = new DisplayService().Refresh();
        int failures = 0;
        foreach (DisplayInfo display in displays)
        {
            bool applied = nv.TryWrite(display.DeviceName, new GammaSettings { Gamma = 1.5 });
            Console.WriteLine($"  {display.DeviceName}: write 1.5 -> {applied}");
            if (!applied)
            {
                failures++;
            }
        }

        Thread.Sleep(1000);
        foreach (DisplayInfo display in displays)
        {
            bool restored = nv.TryWrite(display.DeviceName, new GammaSettings());
            Console.WriteLine($"  {display.DeviceName}: restore neutral -> {restored}");
            if (!restored)
            {
                failures++;
            }
        }

        return failures;
    }

    private static int VibranceTest()
    {
        Console.WriteLine();
        Console.WriteLine("== vibrance test (screen colors change briefly) ==");

        using var backend = new NvApiVibranceBackend();
        if (!backend.IsAvailable)
        {
            Console.WriteLine($"SKIP: NVIDIA backend unavailable — {backend.ErrorMessage}");
            return 0;
        }

        Console.WriteLine($"  GPU     : {backend.GpuName}");
        Console.WriteLine($"  driver  : {backend.DriverVersion}");

        const double testPercent = 80;
        int failures = 0;

        foreach (VibranceDisplay display in backend.Displays)
        {
            Console.Write($"  {display.DeviceName} [{display.RangeLabel}]: ");
            int original = backend.GetCurrentLevel(display);
            int target = display.PercentToLevel(testPercent);

            bool applied = backend.SetLevel(display, target);
            int appliedLevel = backend.GetCurrentLevel(display);

            bool restored = backend.SetLevel(display, original);
            int restoredLevel = backend.GetCurrentLevel(display);

            if (applied && appliedLevel == target && restored && restoredLevel == original)
            {
                Console.WriteLine($"PASS (level {original} → {target} → {original})");
            }
            else
            {
                Console.WriteLine($"FAIL (applied={applied}, read={appliedLevel}, target={target}, restored={restored}, after={restoredLevel})");
                failures++;
            }
        }

        return failures;
    }

    /// <summary>Read-only snapshot of the NVIDIA vibrance state.</summary>
    private static int VibranceInfo()
    {
        Console.WriteLine();
        Console.WriteLine("== vibrance info ==");

        using var backend = new NvApiVibranceBackend();
        if (!backend.IsAvailable)
        {
            Console.WriteLine($"SKIP: {backend.ErrorMessage}");
            return 0;
        }

        Console.WriteLine($"  GPU    : {backend.GpuName}");
        Console.WriteLine($"  driver : {backend.DriverVersion}");
        foreach (VibranceDisplay display in backend.Displays)
        {
            int level = backend.GetCurrentLevel(display);
            double percent = level < 0 ? double.NaN : display.LevelToPercent(level);
            Console.WriteLine($"  {display.DeviceName}: level={level} ≈{percent:0.0}%  ({display.RangeLabel})");
        }

        return 0;
    }

    private static int VibranceSet(double percent)
    {
        Console.WriteLine();
        Console.WriteLine($"== set vibrance to {percent:0}% ==");

        using var backend = new NvApiVibranceBackend();
        if (!backend.IsAvailable)
        {
            Console.WriteLine($"SKIP: {backend.ErrorMessage}");
            return 1;
        }

        int failures = 0;
        foreach (VibranceDisplay display in backend.Displays)
        {
            int target = display.PercentToLevel(percent);
            bool ok = backend.SetLevel(display, target);
            Thread.Sleep(200);
            int current = backend.GetCurrentLevel(display);
            double actual = display.LevelToPercent(current);
            Console.WriteLine($"  {display.DeviceName}: level {target} -> {current}, ≈{actual:0.0}% (set={ok})");
            if (!ok || Math.Abs(actual - percent) > 1.5)
            {
                failures++;
            }
        }

        return failures;
    }

    private static int VibranceProbe()
    {
        Console.WriteLine();
        Console.WriteLine("== vibrance probe ==");

        using var backend = new NvApiVibranceBackend();
        if (!backend.IsAvailable)
        {
            Console.WriteLine($"SKIP: {backend.ErrorMessage}");
            return 0;
        }

        foreach (VibranceDisplay display in backend.Displays)
        {
            int original = backend.GetCurrentLevel(display);
            Console.WriteLine($"  {display.DeviceName}: range {display.RangeLabel}, current {original}");

            foreach (double percent in new[] { 50.0, 55.0, 60.0, 70.0, 80.0, 90.0, 95.0, 100.0 })
            {
                int target = display.PercentToLevel(percent);
                bool ok = backend.SetLevel(display, target);
                Thread.Sleep(250);
                int current = backend.GetCurrentLevel(display);
                Console.WriteLine($"    {percent,5:0}% -> level {target,3}, set={ok}, read-back {current}");
                Console.WriteLine($"        {backend.DumpInfo(display)}");
            }

            backend.SetLevel(display, original);
            Thread.Sleep(250);
            Console.WriteLine($"    restored: {backend.GetCurrentLevel(display)} (expected {original})");
        }

        return 0;
    }

    /// <summary>Crash recovery: writes the stored Windows baselines back to every display.</summary>
    private static int RestoreBaseline()
    {
        Console.WriteLine();
        Console.WriteLine("== restore stored baselines ==");

        IReadOnlyDictionary<string, GammaBaseline> baselines = new JsonGammaBaselineStore().Load();
        if (baselines.Count == 0)
        {
            Console.WriteLine("FAIL: no stored baselines (start the app once, or apply gamma first).");
            return 1;
        }

        using var access = new GdiGammaRampAccess();
        int failures = 0;

        foreach ((string deviceName, GammaBaseline baseline) in baselines)
        {
            Console.Write($"  {deviceName}: ");
            if (!access.TryWrite(deviceName, baseline.Ramp))
            {
                Console.WriteLine("FAIL (write rejected)");
                failures++;
                continue;
            }

            GammaRamp? readBack = access.Read(deviceName);
            if (readBack is null || readBack.MaxDelta(baseline.Ramp) != 0)
            {
                Console.WriteLine("FAIL (read-back mismatch)");
                failures++;
                continue;
            }

            Console.WriteLine("PASS");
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
        Console.WriteLine("  --gamma-info      Read-only gamma ramp snapshot");
        Console.WriteLine("  --vibrance-test   Read NVIDIA DVC info, set 80%, verify, restore");
        Console.WriteLine("  --vibrance-probe  Step through percentages and print read-back values");
        Console.WriteLine("  --vibrance-info   Read-only vibrance snapshot");
        Console.WriteLine("  --vibrance-set N  Set digital vibrance to N% (50-100) on every NVIDIA display");
        Console.WriteLine("  --restore-baseline  Write the stored Windows baselines back (crash recovery)");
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
