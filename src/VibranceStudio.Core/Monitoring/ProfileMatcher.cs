using VibranceStudio.Core.Profiles;

namespace VibranceStudio.Core.Monitoring;

/// <summary>
/// Pure matching rules for game profiles: exact executable path first, then process name.
/// Kept separate from Win32 so it can be unit tested.
/// </summary>
public static class ProfileMatcher
{
    public static GameProfile? Find(IReadOnlyList<GameProfile> profiles, string? executablePath, string? processName)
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
            return profiles.FirstOrDefault(profile =>
                profile.Enabled &&
                StripExtension(profile.ProcessName).Length > 0 &&
                string.Equals(StripExtension(profile.ProcessName), name, StringComparison.OrdinalIgnoreCase));
        }

        return null;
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
