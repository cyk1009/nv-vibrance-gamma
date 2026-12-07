using Microsoft.UI.Xaml;
using NvVibranceGamma.App.Services;
using NvVibranceGamma.Core;
using NvVibranceGamma.Core.Logging;
using NvVibranceGamma.Core.Platform;

namespace NvVibranceGamma.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;

    public App()
    {
        try
        {
            InitializeComponent();
        }
        catch (Exception exception)
        {
            WriteFatal("App.InitializeComponent", exception);
            throw;
        }

        UnhandledException += (_, e) =>
        {
            WriteFatal("Application.UnhandledException: " + e.Message, e.Exception);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            WriteFatal("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        };
    }

    public static MainWindow? HostWindow { get; private set; }

    /// <summary>Shared composition root created by the main window.</summary>
    public static AppHost? Host { get; internal set; }

    public static AutomationService? Automation { get; internal set; }

    public static VibranceService? Vibrance { get; internal set; }

    private static void WriteFatal(string stage, Exception? exception)
    {
        try
        {
            AppPaths.EnsureDataDirectory();
            string path = Path.Combine(AppPaths.DataDirectory, "fatal.log");
            string text = $"{DateTimeOffset.Now:O} {stage}{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 80)}{Environment.NewLine}";
            File.AppendAllText(path, text);
        }
        catch
        {
            // Diagnostics must never mask the original failure.
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppPaths.EnsureDataDirectory();
        Log.Initialize(AppPaths.LogFile);
        AppPaths.MigrateLegacyData();
        Log.Info($"Starting {AppPaths.ProductName}.");

        _singleInstance = new SingleInstance("Main");
        if (!_singleInstance.IsFirstInstance)
        {
            SingleInstance.ForwardActivation(HiddenMessageWindow.DefaultClassName);
            _singleInstance.Dispose();
            _singleInstance = null;
            Exit();
            return;
        }

        bool startMinimized = Environment.GetCommandLineArgs()
            .Any(argument => argument.Equals("-minimized", StringComparison.OrdinalIgnoreCase));

        try
        {
            HostWindow = new MainWindow();
            HostWindow.Start(startMinimized);
        }
        catch (Exception exception)
        {
            WriteFatal("MainWindow startup", exception);
            throw;
        }
    }
}
