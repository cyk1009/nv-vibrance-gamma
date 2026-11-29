using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using VibranceStudio.App.Services;
using VibranceStudio.Core;
using VibranceStudio.Core.Platform;
using VibranceStudio.Core.Profiles;

namespace VibranceStudio.App.Views;

public sealed partial class SettingsPage : Page
{
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => LoadSettings();
    }

    private AppHost? Host => App.Host;

    private void LoadSettings()
    {
        AppHost? host = Host;
        if (host is null)
        {
            return;
        }

        AppSettings settings = host.Settings;
        _loading = true;
        try
        {
            BackendCombo.SelectedIndex = (int)settings.Backend;
            StartupToggle.IsOn = new StartupRegistration().IsRegistered;
            StartMinimizedToggle.IsOn = settings.StartMinimized;
            CloseToTrayToggle.IsOn = settings.CloseToTray;
            AutoRepairToggle.IsOn = settings.AutoRepairGamma;
            HdrToggle.IsOn = settings.ApplyGammaInHdr;
            ThemeCombo.SelectedIndex = (int)settings.Theme;
            HotkeyCombo.SelectedIndex = (int)settings.Hotkey;
            AutoSwitchToggle.IsOn = settings.Automation.Enabled;
            RestoreOnExitToggle.IsOn = settings.Automation.RestoreOnGameExit;
            DataPathText.Text = $"配置与日志：{AppPaths.DataDirectory}";
        }
        finally
        {
            _loading = false;
        }

        StatusBar.IsOpen = false;
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private void BackendCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.Backend = (BackendPreference)BackendCombo.SelectedIndex;
        host.Save();
        ShowStatus("后端偏好已保存，重启应用后生效。", InfoBarSeverity.Informational);
    }

    private void StartupToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        var registration = new StartupRegistration();
        string executable = Environment.ProcessPath ?? AppPaths.ExecutableName;
        bool success = StartupToggle.IsOn
            ? registration.Enable(executable)
            : registration.Disable();

        if (!success)
        {
            _loading = true;
            StartupToggle.IsOn = registration.IsRegistered;
            _loading = false;
            ShowStatus("无法修改开机自启，请检查注册表权限。", InfoBarSeverity.Error);
            return;
        }

        host.Settings.LaunchAtStartup = StartupToggle.IsOn;
        host.Save();
        ShowStatus(StartupToggle.IsOn ? "已启用开机自启（登录后最小化到托盘）。" : "已关闭开机自启。", InfoBarSeverity.Success);
    }

    private void StartMinimizedToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.StartMinimized = StartMinimizedToggle.IsOn;
        host.Save();
    }

    private void CloseToTrayToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.CloseToTray = CloseToTrayToggle.IsOn;
        host.Save();
    }

    private void AutoRepairToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.SetAutoRepair(AutoRepairToggle.IsOn);
        ShowStatus(AutoRepairToggle.IsOn
            ? "已开启伽马自动修复（每 5 秒校验）。"
            : "已关闭伽马自动修复。", InfoBarSeverity.Informational);
    }

    private void HdrToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.ApplyGammaInHdr = HdrToggle.IsOn;
        host.Save();
    }

    private void AutoSwitchToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        if (App.Automation is { } automation)
        {
            automation.SetPaused(!AutoSwitchToggle.IsOn);
        }
        else
        {
            host.Settings.Automation.Enabled = AutoSwitchToggle.IsOn;
            host.Save();
        }

        ShowStatus(AutoSwitchToggle.IsOn
            ? "已开启切屏自动调整。"
            : "已暂停自动切换，仅保留桌面设置。", InfoBarSeverity.Informational);
    }

    private void RestoreOnExitToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.Automation.RestoreOnGameExit = RestoreOnExitToggle.IsOn;
        host.Save();
        App.Automation?.Reevaluate();
        ShowStatus(RestoreOnExitToggle.IsOn
            ? "切到桌面时将保持游戏颜色，直到游戏进程退出。"
            : "已恢复：切出游戏立即恢复桌面颜色。", InfoBarSeverity.Informational);
    }

    private void HotkeyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.Hotkey = (HotkeyPreset)HotkeyCombo.SelectedIndex;
        host.Save();
        App.HostWindow?.ReloadHotKey();
        ShowStatus(HotkeyCombo.SelectedIndex == 0
            ? "已关闭暂停快捷键。"
            : $"暂停快捷键已设为 {((ComboBoxItem)HotkeyCombo.SelectedItem).Content}。", InfoBarSeverity.Success);
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Host is not { } host)
        {
            return;
        }

        host.Settings.Theme = (AppTheme)ThemeCombo.SelectedIndex;
        host.Save();
        ApplyTheme(host.Settings.Theme);
    }

    private static void ApplyTheme(AppTheme theme)
    {
        if (App.HostWindow?.Content is FrameworkElement root)
        {
            root.RequestedTheme = theme switch
            {
                AppTheme.Light => ElementTheme.Light,
                AppTheme.Dark => ElementTheme.Dark,
                _ => ElementTheme.Default,
            };
        }
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.LogsDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.LogsDirectory) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            ShowStatus($"无法打开日志文件夹：{exception.Message}", InfoBarSeverity.Error);
        }
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        AppHost? host = Host;
        if (host is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "重置全部设置？",
            Content = "桌面振动、伽马、游戏档案与启动选项都会恢复默认。Windows 伽马基线会保留。",
            PrimaryButtonText = "重置",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        host.ResetSettings();
        ApplyTheme(host.Settings.Theme);
        LoadSettings();
        ShowStatus("设置已重置，建议重启应用以恢复默认振动/伽马。", InfoBarSeverity.Warning);
    }
}
