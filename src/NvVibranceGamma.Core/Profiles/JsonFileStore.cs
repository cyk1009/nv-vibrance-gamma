using System.Text.Json;
using System.Text.Json.Serialization;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Profiles;

public interface IJsonFileStore
{
    T Load<T>(string path, Func<T> defaultFactory) where T : class;

    bool Save<T>(string path, T value) where T : class;
}

/// <summary>
/// JSON persistence with atomic replacement and corrupt-file quarantine. A malformed settings
/// file must never prevent the application from starting.
/// </summary>
public sealed class JsonFileStore : IJsonFileStore
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    public T Load<T>(string path, Func<T> defaultFactory) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(defaultFactory);

        try
        {
            if (!File.Exists(path))
            {
                return defaultFactory();
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return defaultFactory();
            }

            T? value = JsonSerializer.Deserialize<T>(json, Options);
            return value ?? defaultFactory();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warn($"Could not read '{path}'. Falling back to defaults.", exception);
            QuarantineCorruptFile(path);
            return defaultFactory();
        }
    }

    public bool Save<T>(string path, T value) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(value);

        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temp, path, path + ".bak", ignoreMetadataErrors: true);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Move(temp, path, overwrite: true);
                }
                catch (IOException)
                {
                    File.Move(temp, path, overwrite: true);
                }
            }
            else
            {
                File.Move(temp, path, overwrite: true);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            Log.Error($"Could not save '{path}'.", exception);
            return false;
        }
    }

    private static void QuarantineCorruptFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return;
            }

            string quarantine = $"{path}.corrupt-{DateTimeOffset.Now:yyyyMMdd-HHmmss}";
            File.Move(path, quarantine, overwrite: false);
            Log.Warn($"Moved unreadable settings file to '{quarantine}'.");
        }
        catch (Exception exception)
        {
            Log.Warn($"Could not quarantine '{path}'.", exception);
        }
    }
}
