using System.Globalization;
using System.Text;

namespace NvVibranceGamma.Core.Logging;

/// <summary>
/// Minimal, dependency-free file logger with simple size-based rotation. Never throws:
/// logging must not be able to crash the app while it is recovering from another failure.
/// </summary>
public static class Log
{
    private const long MaxFileBytes = 1024 * 1024;
    private const int MaxBackups = 5;

    private static readonly object Gate = new();
    private static string? _file;
    private static bool _initialized;

    public static bool IsInitialized
    {
        get { lock (Gate) { return _initialized; } }
    }

    public static void Initialize(string filePath)
    {
        lock (Gate)
        {
            try
            {
                string? directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                _file = filePath;
                _initialized = true;
            }
            catch
            {
                _file = null;
                _initialized = false;
            }
        }
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Warn(string message, Exception exception) => Write("WARN", message, exception);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        lock (Gate)
        {
            string? file = _file;
            if (file is null)
            {
                return;
            }

            try
            {
                RotateIfNeeded(file);

                var builder = new StringBuilder(256);
                builder.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
                    .Append(' ')
                    .Append(level)
                    .Append(' ')
                    .Append(message);

                if (exception is not null)
                {
                    builder.AppendLine().Append(exception);
                }

                File.AppendAllText(file, builder.AppendLine().ToString(), Encoding.UTF8);
            }
            catch
            {
                // Swallow: logging is best-effort.
            }
        }
    }

    private static void RotateIfNeeded(string file)
    {
        if (!File.Exists(file) || new FileInfo(file).Length < MaxFileBytes)
        {
            return;
        }

        for (int index = MaxBackups - 1; index >= 1; index--)
        {
            string source = $"{file}.{index}";
            string destination = $"{file}.{index + 1}";
            if (File.Exists(source))
            {
                File.Move(source, destination, overwrite: true);
            }
        }

        File.Move(file, $"{file}.1", overwrite: true);
    }
}
