using NvVibranceGamma.Core.Profiles;

namespace NvVibranceGamma.Core.Monitoring;

/// <summary>
/// Pure matching rules for game profiles: exact executable path first, then process name.
/// Kept separate from Win32 so it can be unit tested.
/// </summary>
public static class ProfileMatcher
{
    public static GameProfile? Find(
        IReadOnlyList<GameProfile> profiles,
        string? executablePath,
        string? processName,
        string? windowTitle = null)
    {
        ArgumentNullException.ThrowIfNull(profiles);

        string path = NormalizePath(executablePath);
        if (path.Length > 0)
        {
            GameProfile? byPath = profiles.FirstOrDefault(profile =>
                profile.Enabled &&
                profile.ExecutablePath.Length > 0 &&
                string.Equals(NormalizePath(profile.ExecutablePath), path, StringComparison.OrdinalIgnoreCase));

            if (byPath is not null)
            {
                return byPath;
            }
        }

        string name = StripExtension(processName);
        if (name.Length > 0)
        {
            GameProfile? byName = profiles.FirstOrDefault(profile =>
                profile.Enabled &&
                StripExtension(profile.ProcessName).Length > 0 &&
                string.Equals(StripExtension(profile.ProcessName), name, StringComparison.OrdinalIgnoreCase));
            if (byName is not null)
            {
                return byName;
            }
        }

        // Elevated games (anti-cheat) sometimes deny path/process queries. The window title is
        // readable without privileges, so use it as a last resort.
        string title = (windowTitle ?? string.Empty).Trim();
        if (title.Length > 0)
        {
            return profiles.FirstOrDefault(profile =>
                profile.Enabled &&
                (MatchesTitle(title, profile.ProcessName) || MatchesTitle(title, profile.Name)));
        }

        return null;
    }

    private static bool MatchesTitle(string title, string? candidate)
    {
        string value = StripExtension(candidate);
        return value.Length >= 3 && title.Contains(value, StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        return path.Trim().Trim('"');
    }

    public static string StripExtension(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }
}
