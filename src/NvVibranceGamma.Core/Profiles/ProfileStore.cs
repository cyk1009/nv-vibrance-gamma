namespace NvVibranceGamma.Core.Profiles;

/// <summary>Persists the game profile list, de-duplicated by executable path.</summary>
public sealed class ProfileStore
{
    private readonly IJsonFileStore _store;
    private readonly string _path;

    public ProfileStore()
        : this(new JsonFileStore(), AppPaths.ProfilesFile)
    {
    }

    public ProfileStore(IJsonFileStore store, string path)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _path = string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("Path is required.", nameof(path)) : path;
    }

    public IReadOnlyList<GameProfile> Load()
    {
        List<GameProfile> profiles = _store.Load(_path, static () => new List<GameProfile>());
        return Sanitize(profiles);
    }

    public bool Save(IEnumerable<GameProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        return _store.Save(_path, Sanitize(profiles.ToList()).ToList());
    }

    public static IReadOnlyList<GameProfile> Sanitize(IEnumerable<GameProfile> profiles)
    {
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenIds = new HashSet<Guid>();
        var result = new List<GameProfile>();

        foreach (GameProfile profile in profiles)
        {
            if (profile is null)
            {
                continue;
            }

            profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "(未命名)" : profile.Name.Trim();
            profile.ExecutablePath = (profile.ExecutablePath ?? string.Empty).Trim();
            profile.ProcessName = (profile.ProcessName ?? string.Empty).Trim();
            profile.VibrancePercent = Math.Clamp(profile.VibrancePercent, 50, 100);
            if (profile.Gamma is not null)
            {
                profile.Gamma = profile.Gamma.Normalized();
            }

            if (profile.Id == Guid.Empty || !seenIds.Add(profile.Id))
            {
                profile.Id = Guid.NewGuid();
                seenIds.Add(profile.Id);
            }

            if (profile.ExecutablePath.Length > 0 && !seenPaths.Add(profile.ExecutablePath))
            {
                continue;
            }

            if (profile.ExecutablePath.Length == 0 && profile.ProcessName.Length == 0)
            {
                continue;
            }

            result.Add(profile);
        }

        return result;
    }
}
