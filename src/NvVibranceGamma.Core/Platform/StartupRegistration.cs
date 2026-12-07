using System.Runtime.Versioning;
using Microsoft.Win32;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Platform;

/// <summary>Per-user "launch at sign-in" registration under HKCU\...\Run.</summary>
[SupportedOSPlatform("windows")]
public sealed class StartupRegistration
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "NvVibranceGamma";
    public const string LegacyValueName = "VibranceStudio";
    public const string MinimizedArgument = "-minimized";

    public bool IsRegistered
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(ValueName) is string value && value.Length > 0;
            }
            catch (Exception exception)
            {
                Log.Warn("Could not read the startup registration.", exception);
                return false;
            }
        }
    }

    public string? RegisteredCommand
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(ValueName) as string;
            }
            catch (Exception exception)
            {
                Log.Warn("Could not read the startup command.", exception);
                return null;
            }
        }
    }

    public static string BuildCommand(string executablePath) =>
        "\"" + executablePath + "\" " + MinimizedArgument;

    public bool MatchesCurrentExecutable(string executablePath) =>
        string.Equals(RegisteredCommand, BuildCommand(executablePath), StringComparison.OrdinalIgnoreCase);

    public bool Enable(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            key.SetValue(ValueName, BuildCommand(executablePath), RegistryValueKind.String);
            Log.Info("Launch-at-sign-in enabled.");
            return true;
        }
        catch (Exception exception)
        {
            Log.Error("Could not enable launch-at-sign-in.", exception);
            return false;
        }
    }

    /// <summary>Removes the pre-rename Run value when it points at the old executable.</summary>
    public bool CleanupLegacy()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(LegacyValueName) is not string command ||
                !command.Contains(AppPaths.LegacyExecutableName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
            Log.Info("Removed the legacy launch-at-sign-in entry.");
            return true;
        }
        catch (Exception exception)
        {
            Log.Warn("Could not remove the legacy startup entry.", exception);
            return false;
        }
    }

    public bool Disable()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
            Log.Info("Launch-at-sign-in disabled.");
            return true;
        }
        catch (Exception exception)
        {
            Log.Error("Could not disable launch-at-sign-in.", exception);
            return false;
        }
    }
}
