using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NvVibranceGamma.App.Services;
using NvVibranceGamma.App.ViewModels;
using NvVibranceGamma.Core.Gamma;
using NvVibranceGamma.Core.Logging;
using NvVibranceGamma.Core.Monitoring;
using NvVibranceGamma.Core.Platform;
using NvVibranceGamma.Core.Profiles;
using WinRT.Interop;

namespace NvVibranceGamma.App.Views;

public sealed partial class GamesPage : Page
{
    private AutomationService? _automation;
    private bool _suppressToggle;
    private bool _reloading;
    private DateTimeOffset _suppressToggleUntil;

    public GamesPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public ObservableCollection<GameProfileItem> Items { get; } = new();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _automation = App.Automation;
        if (_automation is null)
        {
            return;
        }

        _automation.ProfilesReloadedExternally += OnProfilesReloadedExternally;
        Reload();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_automation is not null)
        {
            _automation.ProfilesReloadedExternally -= OnProfilesReloadedExternally;
        }
    }

    private void OnProfilesReloadedExternally(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(Reload);
    }

    private void Reload()
    {
        if (_automation is null || _reloading)
        {
            return;
        }

        _reloading = true;
        _suppressToggle = true;
        try
        {
            Items.Clear();
            foreach (GameProfile profile in _automation.Profiles)
            {
                Items.Add(new GameProfileItem(profile));
            }
        }
        finally
        {
            _suppressToggle = false;
            _reloading = false;
            // Container realisation fires Toggled after the list is rebuilt; ignore those.
            _suppressToggleUntil = DateTimeOffset.UtcNow.AddMilliseconds(400);
        }

        bool empty = Items.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ProfileList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ShowAddDialogAsync();
        }
        catch (Exception exception)
        {
            Log.Error("Add game dialog failed.", exception);
            await ShowErrorAsync("添加游戏失败", exception.Message);
        }
    }

    private async Task ShowAddDialogAsync()
    {
        if (_automation is null)
        {
            return;
        }

        List<ProcessOption> options = ProcessQuery.EnumerateProcesses()
            .Where(process => !string.Equals(process.ExecutablePath, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            .Select(process => new ProcessOption(process))
            .ToList();

        var list = new ListView
        {
            ItemsSource = options,
            DisplayMemberPath = nameof(ProcessOption.Display),
            SelectionMode = ListViewSelectionMode.Single,
            MaxHeight = 360,
            MinWidth = 520,
        };

        var browseButton = new Button { Content = "浏览 exe…", HorizontalAlignment = HorizontalAlignment.Left };
        var hint = new TextBlock
        {
            Text = "先启动游戏，再在下面的列表中选择它的进程；或者直接选择一个 exe 文件。",
            TextWrapping = TextWrapping.Wrap,
        };

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(hint);
        panel.Children.Add(list);
        panel.Children.Add(browseButton);

        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "添加游戏",
            Content = panel,
            PrimaryButtonText = "添加",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
        };

        string? pickedPath = null;
        browseButton.Click += (_, _) =>
        {
            try
            {
                string? path = FileDialog.PickExecutable(WindowNative.GetWindowHandle(App.HostWindow));
                if (!string.IsNullOrEmpty(path))
                {
                    pickedPath = path;
                    dialog.Hide();
                }
            }
            catch (Exception exception)
            {
                Log.Error("Executable picker failed.", exception);
            }
        };

        ContentDialogResult result = await dialog.ShowAsync();
        if (!string.IsNullOrEmpty(pickedPath))
        {
            AddProfile(pickedPath);
            return;
        }

        if (result == ContentDialogResult.Primary && list.SelectedItem is ProcessOption selected)
        {
            AddProfile(selected.Process.ExecutablePath);
        }
    }

    private void AddProfile(string executablePath)
    {
        if (_automation is null || string.IsNullOrWhiteSpace(executablePath))
        {
            return;
        }

        if (_automation.Profiles.Any(profile =>
                string.Equals(profile.ExecutablePath, executablePath, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        string name = Path.GetFileNameWithoutExtension(executablePath);
        _automation.SaveProfile(new GameProfile
        {
            Name = name,
            ExecutablePath = executablePath,
            ProcessName = name,
            VibrancePercent = 50,
            Enabled = true,
        });

        // If the game is already in the foreground, apply the new profile immediately.
        _automation.Reevaluate();
        Reload();
    }

    private void Enabled_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressToggle || _reloading || DateTimeOffset.UtcNow < _suppressToggleUntil || _automation is null)
        {
            return;
        }

        if (sender is not ToggleSwitch { DataContext: GameProfileItem item } toggle)
        {
            return;
        }

        // The binding can raise Toggled while the list is being (re)created; ignoring
        // no-op transitions prevents a save -> reload -> Toggled recursion.
        if (item.Profile.Enabled == toggle.IsOn)
        {
            return;
        }

        try
        {
            item.Profile.Enabled = toggle.IsOn;
            _automation.SaveProfile(item.Profile);
            Log.Info($"Profile '{item.Profile.Name}' enabled={toggle.IsOn}.");
        }
        catch (Exception exception)
        {
            Log.Error("Enabling/disabling a profile failed.", exception);
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ShowEditDialogAsync(sender);
        }
        catch (Exception exception)
        {
            Log.Error("Edit game dialog failed.", exception);
            await ShowErrorAsync("编辑游戏失败", exception.Message);
        }
    }

    private async Task ShowEditDialogAsync(object sender)
    {
        if (_automation is null || sender is not FrameworkElement { DataContext: GameProfileItem item })
        {
            return;
        }

        GameProfile profile = item.Profile.Clone();

        var nameBox = new TextBox { Header = "名称", Text = profile.Name };
        var vibrance = BuildSliderWithNumber(
            "游戏内数字振动（%）",
            minimum: 50,
            maximum: 100,
            step: 1,
            value: profile.VibrancePercent,
            decimals: 0);

        var enabled = new ToggleSwitch { Header = "启用", IsOn = profile.Enabled };
        var gammaToggle = new ToggleSwitch { Header = "覆盖伽马（否则使用桌面伽马）", IsOn = profile.Gamma is not null };
        var gamma = BuildSliderWithNumber(
            "伽马",
            minimum: 0.5,
            maximum: 3,
            step: 0.01,
            value: profile.Gamma?.Gamma ?? 1.0,
            decimals: 2);
        gamma.Slider.IsEnabled = profile.Gamma is not null;
        gammaToggle.Toggled += (_, _) => gamma.Slider.IsEnabled = gammaToggle.IsOn;

        var panel = new StackPanel { Spacing = 12, MinWidth = 400 };
        panel.Children.Add(nameBox);
        panel.Children.Add(new TextBlock { Text = profile.ExecutablePath, TextWrapping = TextWrapping.Wrap, Opacity = 0.7 });
        panel.Children.Add(enabled);
        panel.Children.Add(vibrance.Row);
        panel.Children.Add(gammaToggle);
        panel.Children.Add(gamma.Row);

        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "编辑游戏配置",
            Content = panel,
            PrimaryButtonText = "保存",
            SecondaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
        };

        ContentDialogResult result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary)
        {
            _automation.DeleteProfile(profile.Id);
            return;
        }

        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        profile.Name = string.IsNullOrWhiteSpace(nameBox.Text)
            ? Path.GetFileNameWithoutExtension(profile.ExecutablePath)
            : nameBox.Text.Trim();
        profile.VibrancePercent = vibrance.Slider.Value;
        profile.Enabled = enabled.IsOn;
        profile.Gamma = gammaToggle.IsOn
            ? new GammaSettings { Gamma = Math.Round(gamma.Slider.Value, 2) }
            : null;

        _automation.SaveProfile(profile);
        Reload();
    }

    private async Task ShowErrorAsync(string title, string message)
    {
        if (Content?.XamlRoot is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "确定",
        };
        await dialog.ShowAsync();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_automation is null || sender is not FrameworkElement { DataContext: GameProfileItem item })
        {
            return;
        }

        _automation.DeleteProfile(item.Profile.Id);
        Reload();
    }

    private sealed record SliderRow(Slider Slider, NumberBox Box, Grid Row);

    /// <summary>A slider paired with a number box so exact values can be typed.</summary>
    private static SliderRow BuildSliderWithNumber(
        string header,
        double minimum,
        double maximum,
        double step,
        double value,
        int decimals)
    {
        var slider = new Slider
        {
            Header = header,
            Minimum = minimum,
            Maximum = maximum,
            StepFrequency = step,
            Value = value,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var box = new NumberBox
        {
            Minimum = minimum,
            Maximum = maximum,
            SmallChange = step,
            Value = value,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Width = 104,
            VerticalAlignment = VerticalAlignment.Center,
        };

        bool syncing = false;
        slider.ValueChanged += (_, _) =>
        {
            if (syncing)
            {
                return;
            }

            syncing = true;
            box.Value = Math.Round(slider.Value, decimals);
            syncing = false;
        };

        box.ValueChanged += (_, _) =>
        {
            if (syncing || double.IsNaN(box.Value))
            {
                return;
            }

            syncing = true;
            slider.Value = Math.Clamp(box.Value, minimum, maximum);
            syncing = false;
        };

        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(slider, 0);
        Grid.SetColumn(box, 1);
        row.Children.Add(slider);
        row.Children.Add(box);

        return new SliderRow(slider, box, row);
    }

    private sealed class ProcessOption
    {
        public ProcessOption(ProcessInfo process)
        {
            Process = process;
        }

        public ProcessInfo Process { get; }

        public string Display => $"{Process.ProcessName}  —  {Process.ExecutablePath}";
    }
}
