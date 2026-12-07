using System.Runtime.Versioning;
using NvVibranceGamma.Core.Logging;

namespace NvVibranceGamma.Core.Platform;

/// <summary>
/// Ensures a single running instance. The first instance owns a named mutex; later instances
/// forward activation to the existing message window and exit.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex? _mutex;
    private bool _disposed;

    public SingleInstance(string applicationId)
    {
        if (string.IsNullOrWhiteSpace(applicationId))
        {
            throw new ArgumentException("Application id is required.", nameof(applicationId));
        }

        string name = @"Local\NvVibranceGamma." + applicationId;
        _mutex = new Mutex(initiallyOwned: true, name, out bool createdNew);
        IsFirstInstance = createdNew;

        if (!createdNew)
        {
            Log.Info("Another instance is already running; forwarding activation.");
        }
    }

    public bool IsFirstInstance { get; }

    /// <summary>Asks the running instance to show its window. Returns false when it cannot be found.</summary>
    public static bool ForwardActivation(string messageWindowClass)
    {
        IntPtr existing = HiddenMessageWindow.FindExisting(messageWindowClass);
        if (existing == IntPtr.Zero)
        {
            return false;
        }

        return HiddenMessageWindow.RequestShow(messageWindowClass);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (IsFirstInstance && _mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Mutex was not owned (shutdown race); nothing to release.
            }
        }

        _mutex?.Dispose();
    }
}
