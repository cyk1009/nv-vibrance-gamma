using NvVibranceGamma.Core.Profiles;

namespace NvVibranceGamma.Core.Gamma;

public sealed record GammaBaseline(string DeviceName, string FriendlyName, GammaRamp Ramp, DateTimeOffset CapturedUtc);

public interface IGammaBaselineStore
{
    IReadOnlyDictionary<string, GammaBaseline> Load();

    void Save(IReadOnlyDictionary<string, GammaBaseline> baselines);
}

/// <summary>Persists captured ramps so the app can restore Windows defaults after a crash.</summary>
public sealed class JsonGammaBaselineStore : IGammaBaselineStore
{
    private const int CurrentSchemaVersion = 1;

    private readonly IJsonFileStore _store;
    private readonly string _path;

    public JsonGammaBaselineStore()
        : this(new JsonFileStore(), AppPaths.GammaBaselineFile)
    {
    }

    public JsonGammaBaselineStore(IJsonFileStore store, string path)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _path = string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("Path is required.", nameof(path)) : path;
    }

    public IReadOnlyDictionary<string, GammaBaseline> Load()
    {
        BaselineFile file = _store.Load(_path, static () => new BaselineFile());
        var result = new Dictionary<string, GammaBaseline>(StringComparer.OrdinalIgnoreCase);

        foreach ((string key, BaselineEntry entry) in file.Displays)
        {
            try
            {
                GammaRamp ramp = GammaRamp.FromBase64(entry.Ramp);
                result[key] = new GammaBaseline(entry.DeviceName, entry.FriendlyName, ramp, entry.CapturedUtc);
            }
            catch (Exception exception) when (exception is FormatException or ArgumentException)
            {
                // Skip an individual unreadable entry rather than losing every baseline.
            }
        }

        return result;
    }

    public void Save(IReadOnlyDictionary<string, GammaBaseline> baselines)
    {
        ArgumentNullException.ThrowIfNull(baselines);

        var file = new BaselineFile { SchemaVersion = CurrentSchemaVersion };
        foreach ((string key, GammaBaseline baseline) in baselines)
        {
            file.Displays[key] = new BaselineEntry
            {
                DeviceName = baseline.DeviceName,
                FriendlyName = baseline.FriendlyName,
                Ramp = baseline.Ramp.ToBase64(),
                CapturedUtc = baseline.CapturedUtc,
            };
        }

        _store.Save(_path, file);
    }

    private sealed class BaselineFile
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        public Dictionary<string, BaselineEntry> Displays { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class BaselineEntry
    {
        public string DeviceName { get; set; } = string.Empty;

        public string FriendlyName { get; set; } = string.Empty;

        public string Ramp { get; set; } = string.Empty;

        public DateTimeOffset CapturedUtc { get; set; }
    }
}
