using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NvVibranceGamma.App.Services;
using NvVibranceGamma.App.Views;
using NvVibranceGamma.Core;
using NvVibranceGamma.Core.Logging;
using NvVibranceGamma.Core.Platform;
using NvVibranceGamma.Core.Profiles;
using Windows.Graphics;

namespace NvVibranceGamma.App;

public sealed partial class MainWindow : Window
{
    private readonly AppHost _host = new();
    private TrayService? _tray;
    private VibranceService? _vibrance;
    private AutomationService? _automation;
    private GlobalHotKey? _pauseHotKey;
    private bool _forceClose;
    private bool _syncingPause;

    public MainWindow()
    {
        App.Host = _host;
        InitializeComponent();

        Title = AppPaths.ProductName;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        TryApplyBackdrop();
        ConfigureTitleBar();
        ConfigureWindowSize();
        WireNavigation();

        AppWindow.Closing += OnWindowClosing;
    }

    public void Start(bool startMinimized)
    {
        VersionText.Text = "v" + typeof(App).Assembly.GetName().Version?.ToString(3);

        _tray = new TrayService(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        _tray.OpenRequested += (_, _) => ShowFromTray();
        _tray.ExitRequested += (_, _) => ExitApplication();
        _tray.PauseChanged += (_, _) => ApplyPause(!_tray.IsPaused);

        _tray.MessageWindow.DisplayChanged += OnDisplayTopologyChanged;
        _tray.MessageWindow.DeviceChanged += OnDisplayTopologyChanged;
        _tray.MessageWindow.PowerResumed += OnDisplayTopologyChanged;

        var startupRegistration = new StartupRegistration();
        if (startupRegistration.CleanupLegacy() && _host.Settings.LaunchAtStartup)
        {
            startupRegistration.Enable(Environment.ProcessPath ?? AppPaths.ExecutableName);
        }

        WarnIfLegacyInstanceRunning();

        _vibrance = new VibranceService(_host.Settings.Backend);
        App.Vibrance = _vibrance;
        _automation = new AutomationService(_host, _vibrance);
        _automation.StateChanged += OnAutomationStateChanged;
        App.Automation = _automation;

        AutomationToggle.IsOn = !_automation.IsPaused;
        _tray.SetPaused(_automation.IsPaused);
        UpdateAutomationStatus();
        ApplyThemeSetting();

        _tray.MessageWindow.HotKeyPressed += OnHotKeyPressed;
        RegisterHotKeyFromSettings();
        if (!_vibrance.IsAvailable)
        {
            _tray.ShowBalloon("数字振动不可用", _vibrance.ErrorMessage, error: true);
        }

        if (startMinimized)
        {
            AppWindow.Hide();
            Log.Info("Started minimized to the notification area.");
        }
        else
        {
            Activate();
        }
    }

    private void TryApplyBackdrop()
    {
        try
        {
            SystemBackdrop = new MicaBackdrop
            {
                Kind = MicaKind.BaseAlt,
            };
        }
        catch (Exception exception)
        {
            Log.Warn("Mica backdrop is not available; falling back to the default background.", exception);
        }
    }

    private void ConfigureTitleBar()
    {
        try
        {
            if (!AppWindowTitleBar.IsCustomizationSupported())
            {
                return;
            }

            AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
            AppWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        }
        catch (Exception exception)
        {
            Log.Warn("Could not customize the title bar.", exception);
        }
    }

    private void ConfigureWindowSize()
    {
        try
        {
            AppWindow.Resize(new SizeInt32(1120, 760));
        }
        catch (Exception exception)
        {
            Log.Warn("Could not resize the main window.", exception);
        }
    }

    private void WireNavigation()
    {
        Nav.SelectedItem = Nav.MenuItems[0];
        ContentFrame.Navigate(typeof(HomePage));
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        Type? pageType = tag switch
        {
            "home" => typeof(HomePage),
            "gamma" => typeof(GammaPage),
            "games" => typeof(GamesPage),
            "settings" => typeof(SettingsPage),
            "about" => typeof(AboutPage),
            _ => null,
        };

        if (pageType is not null && ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType);
        }
    }

    private void ApplyPause(bool enabled)
    {
        if (_syncingPause)
        {
            return;
        }

        if (_automation is not null)
        {
            _automation.SetPaused(!enabled);
        }
        else
        {
            _host.Settings.Automation.Enabled = enabled;
            _host.Save();
            _tray?.SetPaused(!enabled);
        }

        UpdateAutomationStatus();
    }

    private void OnAutomationStateChanged(object? sender, EventArgs e)
    {
        if (_automation is not null)
        {
            _syncingPause = true;
            try
            {
                if (AutomationToggle.IsOn != !_automation.IsPaused)
                {
                    AutomationToggle.IsOn = !_automation.IsPaused;
                }

                _tray?.SetPaused(_automation.IsPaused);
            }
            finally
            {
                _syncingPause = false;
            }
        }

        UpdateAutomationStatus();
    }

    public void ReloadHotKey() => RegisterHotKeyFromSettings();

    private void RegisterHotKeyFromSettings()
    {
        _pauseHotKey?.Dispose();
        _pauseHotKey = null;

        if (_tray is null || _host.Settings.Hotkey == HotkeyPreset.None)
        {
            return;
        }

        uint virtualKey = _host.Settings.Hotkey == HotkeyPreset.CtrlAltG ? 0x47u : 0x56u;
        _pauseHotKey = new GlobalHotKey(
            _tray.MessageWindow.Handle,
            1,
            GlobalHotKey.ModControl | GlobalHotKey.ModAlt,
            virtualKey);
    }

    private void OnHotKeyPressed(object? sender, int id)
    {
        if (id == 1)
        {
            AutomationToggle.IsOn = !AutomationToggle.IsOn;
        }
    }

    private void ApplyThemeSetting()
    {
        if (Content is not FrameworkElement root)
        {
            return;
        }

        root.RequestedTheme = _host.Settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
    }

    private void UpdateAutomationStatus()
    {
        if (_automation is null)
        {
            return;
        }

        string state = _automation.ActiveProfile is { } profile
            ? $"游戏 · {profile.Name}"
            : _automation.IsPaused ? "默认色彩" : "桌面";

        StatusText.Text = _host.Displays.Count > 0
            ? $"{_host.Displays.Count} 台显示器 · {state}"
            : "未检测到显示器";
    }

    private void AutomationToggle_Toggled(object sender, RoutedEventArgs e)
    {
        ApplyPause(AutomationToggle.IsOn);
    }

    private void WarnIfLegacyInstanceRunning()
    {
        try
        {
            Process? legacy = Process.GetProcessesByName(
                    Path.GetFileNameWithoutExtension(AppPaths.LegacyExecutableName))
                .FirstOrDefault(process => process.Id != Environment.ProcessId);
            if (legacy is not null)
            {
                _tray?.ShowBalloon(
                    "旧版本仍在运行",
                    "请退出 VibranceStudio.exe，避免新旧版本同时写入颜色。",
                    error: false);
            }
        }
        catch (Exception exception)
        {
            Log.Warn("Could not check for a legacy instance.", exception);
        }
    }

    private void ShowFromTray()
    {
        AppWindow.Show();
        Activate();
        UpdateAutomationStatus();
    }

    private void ExitApplication()
    {
        _forceClose = true;

        if (_tray is not null)
        {
            _tray.MessageWindow.DisplayChanged -= OnDisplayTopologyChanged;
            _tray.MessageWindow.DeviceChanged -= OnDisplayTopologyChanged;
            _tray.MessageWindow.PowerResumed -= OnDisplayTopologyChanged;
        }

        try
        {
            _host.Save();
        }
        catch (Exception exception)
        {
            Log.Error("Could not persist settings during shutdown.", exception);
        }

        if (_automation is not null)
        {
            _automation.StateChanged -= OnAutomationStateChanged;
            _automation.Dispose();
            _automation = null;
        }

        _vibrance?.Dispose();
        _vibrance = null;
        App.Automation = null;
        App.Vibrance = null;

        _host.RestoreAllGamma();
        _host.Dispose();
        App.Host = null;

        _pauseHotKey?.Dispose();
        _pauseHotKey = null;
        _tray?.Dispose();
        _tray = null;
        AppWindow.Closing -= OnWindowClosing;
        Close();
        Application.Current.Exit();
    }

    private void OnDisplayTopologyChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _host.RefreshDisplays();
            if (_automation is not null)
            {
                // Re-applies the active profile (or the desktop values) with refreshed
                // NVIDIA handles and a fresh GDI ramp.
                _automation.ReapplyCurrentState();
            }
            else
            {
                _host.ApplyDesktopGammaToAll();
            }

            UpdateAutomationStatus();
        });
    }

    private void OnWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_forceClose)
        {
            return;
        }

        if (_host.Settings.CloseToTray)
        {
            args.Cancel = true;
            AppWindow.Hide();
        }
    }
}
