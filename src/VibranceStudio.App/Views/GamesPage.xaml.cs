using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using VibranceStudio.App.Services;
using VibranceStudio.App.ViewModels;
using VibranceStudio.Core.Gamma;
using VibranceStudio.Core.Monitoring;
using VibranceStudio.Core.Profiles;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace VibranceStudio.App.Views;

public sealed partial class GamesPage : Page
{
    private AutomationService? _automation;
    private bool _suppressToggle;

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

        _automation.StateChanged += OnAutomationStateChanged;
        Reload();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_automation is not null)
        {
            _automation.StateChanged -= OnAutomationStateChanged;
        }
    }

    private void OnAutomationStateChanged(object? sender, EventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            Reload();
        }
        else
        {
            DispatcherQueue.TryEnqueue(Reload);
        }
    }

    private void Reload()
    {
        if (_automation is null)
        {
            return;
        }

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
        }

        bool empty = Items.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ProfileList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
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
        browseButton.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.HostWindow));
            picker.FileTypeFilter.Add(".exe");
            Windows.Storage.StorageFile? file = await picker.PickSingleFileAsync();
            if (file is not null)
            {
                pickedPath = file.Path;
                dialog.Hide();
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
            VibrancePercent = 100,
            Enabled = true,
        });
    }

    private void Enabled_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressToggle || _automation is null)
        {
            return;
        }

        if (sender is ToggleSwitch { DataContext: GameProfileItem item } toggle)
        {
            item.Profile.Enabled = toggle.IsOn;
            _automation.SaveProfile(item.Profile);
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_automation is null || sender is not FrameworkElement { DataContext: GameProfileItem item })
        {
            return;
        }

        GameProfile profile = item.Profile.Clone();

        var nameBox = new TextBox { Header = "名称", Text = profile.Name };
        var vibrance = new Slider
        {
            Header = $"游戏内数字振动（{profile.VibrancePercent:0}%）",
            Minimum = 50,
            Maximum = 100,
            StepFrequency = 1,
            Value = profile.VibrancePercent,
        };
        vibrance.ValueChanged += (_, _) =>
            vibrance.Header = $"游戏内数字振动（{vibrance.Value:0}%）";

        var enabled = new ToggleSwitch { Header = "启用", IsOn = profile.Enabled };
        var gammaToggle = new ToggleSwitch { Header = "覆盖伽马（否则使用桌面伽马）", IsOn = profile.Gamma is not null };
        var gammaSlider = new Slider
        {
            Header = "伽马",
            Minimum = 0.5,
            Maximum = 3.0,
            StepFrequency = 0.01,
            Value = profile.Gamma?.Gamma ?? 1.0,
            IsEnabled = profile.Gamma is not null,
        };
        gammaToggle.Toggled += (_, _) => gammaSlider.IsEnabled = gammaToggle.IsOn;

        var panel = new StackPanel { Spacing = 12, MinWidth = 400 };
        panel.Children.Add(nameBox);
        panel.Children.Add(new TextBlock { Text = profile.ExecutablePath, TextWrapping = TextWrapping.Wrap, Opacity = 0.7 });
        panel.Children.Add(enabled);
        panel.Children.Add(vibrance);
        panel.Children.Add(gammaToggle);
        panel.Children.Add(gammaSlider);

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
        profile.VibrancePercent = vibrance.Value;
        profile.Enabled = enabled.IsOn;
        profile.Gamma = gammaToggle.IsOn
            ? new GammaSettings { Gamma = gammaSlider.Value }
            : null;

        _automation.SaveProfile(profile);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_automation is null || sender is not FrameworkElement { DataContext: GameProfileItem item })
        {
            return;
        }

        _automation.DeleteProfile(item.Profile.Id);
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
