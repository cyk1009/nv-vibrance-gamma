using Microsoft.UI.Xaml;
using VibranceStudio.App.Services;
using VibranceStudio.Core;
using VibranceStudio.Core.Logging;
using VibranceStudio.Core.Platform;

namespace VibranceStudio.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;

    public App()
    {
        InitializeComponent();
    }

    public static MainWindow? HostWindow { get; private set; }

    /// <summary>Shared composition root created by the main window.</summary>
    public static AppHost? Host { get; internal set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppPaths.EnsureDataDirectory();
        Log.Initialize(AppPaths.LogFile);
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

        HostWindow = new MainWindow();
        HostWindow.Start(startMinimized);
    }
}
