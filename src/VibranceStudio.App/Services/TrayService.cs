using VibranceStudio.Core.Logging;
using VibranceStudio.Core.Platform;

namespace VibranceStudio.App.Services;

/// <summary>Owns the hidden message window and the notification-area icon.</summary>
public sealed class TrayService : IDisposable
{
    private readonly HiddenMessageWindow _window;
    private readonly TrayIcon _tray;
    private bool _disposed;

    public TrayService(string? iconPath)
    {
        _window = new HiddenMessageWindow();
        _tray = new TrayIcon(_window.Handle, AppTitle(false), iconPath);

        _window.TrayMessage += OnTrayMessage;
        _window.ShowRequested += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        _tray.OpenRequested += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _tray.ExitRequested += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);
        _tray.PauseToggled += (_, _) => PauseChanged?.Invoke(this, EventArgs.Empty);

        Log.Info("Tray icon initialized.");
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public event EventHandler? PauseChanged;

    public bool IsPaused => _tray.IsPaused;

    /// <summary>Message window used for display/device/power notifications in later phases.</summary>
    public HiddenMessageWindow MessageWindow => _window;

    public void SetPaused(bool paused) => _tray.Update(AppTitle(paused), paused);

    public void ShowBalloon(string title, string text, bool error = false) => _tray.ShowBalloon(title, text, error);

    private void OnTrayMessage(object? sender, int message) => _tray.HandleMessage(message);

    private static string AppTitle(bool paused) => paused ? "Vibrance Studio（已暂停）" : "Vibrance Studio";

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _window.TrayMessage -= OnTrayMessage;
        _tray.Dispose();
        _window.Dispose();
    }
}
