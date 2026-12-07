using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using NvVibranceGamma.App.Services;
using NvVibranceGamma.Core.Gamma;

namespace NvVibranceGamma.App.ViewModels;

/// <summary>
/// Drives the gamma page: maps the six parameters to the selected display, debounces writes,
/// persists per-display overrides, and surfaces hardware errors.
/// </summary>
public sealed partial class GammaViewModel : ObservableObject, IDisposable
{
    private readonly AppHost _host;
    private readonly DispatcherQueueTimer? _debounceTimer;
    private bool _suppressApply;
    private bool _disposed;

    // Partial properties: the MVVM toolkit source generator provides the implementation and
    // raises INotifyPropertyChanged (the field-based form is not WinRT/AOT friendly).
    [ObservableProperty]
    public partial DisplayOption? SelectedDisplay { get; set; }

    [ObservableProperty]
    public partial double Brightness { get; set; }

    [ObservableProperty]
    public partial double Contrast { get; set; }

    [ObservableProperty]
    public partial double Gamma { get; set; }

    [ObservableProperty]
    public partial double RedGamma { get; set; }

    [ObservableProperty]
    public partial double GreenGamma { get; set; }

    [ObservableProperty]
    public partial double BlueGamma { get; set; }

    [ObservableProperty]
    public partial bool ApplyToAllDisplays { get; set; }

    [ObservableProperty]
    public partial bool IsAdvancedColor { get; set; }

    [ObservableProperty]
    public partial string AdvancedColorText { get; set; }

    [ObservableProperty]
    public partial bool HasDisplays { get; set; }

    [ObservableProperty]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    public partial string ErrorText { get; set; }

    public GammaViewModel(AppHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));

        DispatcherQueue? queue = DispatcherQueue.GetForCurrentThread();
        if (queue is not null)
        {
            _debounceTimer = queue.CreateTimer();
            _debounceTimer.Interval = TimeSpan.FromMilliseconds(80);
            _debounceTimer.IsRepeating = false;
            _debounceTimer.Tick += OnDebounceTick;
        }

        // Defaults (partial properties cannot declare initializers).
        _suppressApply = true;
        Contrast = 100;
        Gamma = 1;
        RedGamma = 1;
        GreenGamma = 1;
        BlueGamma = 1;
        ApplyToAllDisplays = true;
        AdvancedColorText = string.Empty;
        ErrorText = string.Empty;
        _suppressApply = false;

        _host.DisplaysChanged += OnDisplaysChanged;
        ReloadDisplays();
    }

    public ObservableCollection<DisplayOption> Displays { get; } = new();

    /// <summary>Raised whenever the curve/preview inputs change (including programmatic loads).</summary>
    public event EventHandler? SettingsEdited;

    public string BrightnessText => $"{Brightness:+0;-0;0}";

    public string ContrastText => $"{Contrast:0}%";

    public string GammaText => Gamma.ToString("0.00");

    public string RedGammaText => RedGamma.ToString("0.00");

    public string GreenGammaText => GreenGamma.ToString("0.00");

    public string BlueGammaText => BlueGamma.ToString("0.00");

    public GammaSettings CurrentSettings => new GammaSettings
    {
        Enabled = true,
        ApplyToAllDisplays = ApplyToAllDisplays,
        Brightness = Brightness,
        Contrast = Contrast,
        Gamma = Gamma,
        RedGamma = RedGamma,
        GreenGamma = GreenGamma,
        BlueGamma = BlueGamma,
    }.Normalized();

    public bool IsSelectedDisplayAdvancedColor => IsAdvancedColor;

    /// <summary>Captured Windows ramp shown as the "before" strip.</summary>
    public GammaRamp BaselineRamp =>
        SelectedDisplay is null ? GammaRamp.Identity() : _host.GetBaseline(SelectedDisplay.DeviceName) ?? GammaRamp.Identity();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _host.DisplaysChanged -= OnDisplaysChanged;
        if (_debounceTimer is not null)
        {
            _debounceTimer.Stop();
            _debounceTimer.Tick -= OnDebounceTick;
        }
    }

    /// <summary>Writes the current parameters immediately (no debounce).</summary>
    public void ApplyNow()
    {
        DisplayOption? option = SelectedDisplay;
        if (option is null)
        {
            return;
        }

        GammaSettings settings = CurrentSettings;
        GammaApplyResult result = _host.ApplyGamma(option.Display, settings);

        if (result.Succeeded)
        {
            _host.SaveGamma(option.DeviceName, settings);
            HasError = false;
            ErrorText = string.Empty;
        }
        else
        {
            HasError = true;
            ErrorText = result.Status == GammaApplyStatus.SkippedAdvancedColor
                ? result.Detail + " 可在「设置」中开启「HDR 下仍然尝试」。"
                : result.Detail ?? result.Status.ToString();
        }
    }

    /// <summary>Writes the captured Windows baseline back and resets the sliders to neutral.</summary>
    public void RestoreWindowsDefault()
    {
        DisplayOption? option = SelectedDisplay;
        if (option is null)
        {
            return;
        }

        _host.RestoreGamma(option.Display);

        _suppressApply = true;
        try
        {
            Brightness = 0;
            Contrast = 100;
            Gamma = 1;
            RedGamma = 1;
            GreenGamma = 1;
            BlueGamma = 1;
        }
        finally
        {
            _suppressApply = false;
        }

        _host.SaveGamma(option.DeviceName, CurrentSettings);
        HasError = false;
        ErrorText = string.Empty;
        SettingsEdited?.Invoke(this, EventArgs.Empty);
    }

    private void OnDisplaysChanged(object? sender, IReadOnlyList<Core.Displays.DisplayInfo> displays) => ReloadDisplays();

    private void ReloadDisplays()
    {
        string? previousDevice = SelectedDisplay?.DeviceName;
        _suppressApply = true;
        try
        {
            Displays.Clear();
            foreach (Core.Displays.DisplayInfo display in _host.Displays)
            {
                Displays.Add(new DisplayOption(display));
            }

            HasDisplays = Displays.Count > 0;
            SelectedDisplay = Displays.FirstOrDefault(option => option.DeviceName == previousDevice)
                ?? Displays.FirstOrDefault(option => option.Display.IsPrimary)
                ?? Displays.FirstOrDefault();
        }
        finally
        {
            _suppressApply = false;
        }

        LoadSelectedSettings(raiseEvent: true);
    }

    private void LoadSelectedSettings(bool raiseEvent)
    {
        DisplayOption? option = SelectedDisplay;
        if (option is null)
        {
            IsAdvancedColor = false;
            AdvancedColorText = string.Empty;
            return;
        }

        GammaSettings settings = _host.Settings.GammaFor(option.DeviceName);
        bool wasSuppressed = _suppressApply;
        _suppressApply = true;
        try
        {
            Brightness = settings.Brightness;
            Contrast = settings.Contrast;
            Gamma = settings.Gamma;
            RedGamma = settings.RedGamma;
            GreenGamma = settings.GreenGamma;
            BlueGamma = settings.BlueGamma;
            ApplyToAllDisplays = settings.ApplyToAllDisplays;
            IsAdvancedColor = option.Display.Hdr.IsAdvancedColorEnabled;
            AdvancedColorText = option.Display.Hdr.IsAdvancedColorEnabled
                ? $"{option.Display.DisplayLabel} 处于 {option.Display.Hdr.Describe()} 状态，Windows 的 GDI 伽马在该状态下行为未定义。"
                : string.Empty;
        }
        finally
        {
            _suppressApply = wasSuppressed;
        }

        if (raiseEvent)
        {
            SettingsEdited?.Invoke(this, EventArgs.Empty);
        }
    }

    partial void OnSelectedDisplayChanged(DisplayOption? value)
    {
        LoadSelectedSettings(raiseEvent: true);
        if (!_suppressApply)
        {
            ScheduleApply();
        }
    }

    partial void OnBrightnessChanged(double value) => Edited();
    partial void OnContrastChanged(double value) => Edited();
    partial void OnGammaChanged(double value) => Edited();
    partial void OnRedGammaChanged(double value) => Edited();
    partial void OnGreenGammaChanged(double value) => Edited();
    partial void OnBlueGammaChanged(double value) => Edited();
    partial void OnApplyToAllDisplaysChanged(bool value) => Edited();

    private void Edited()
    {
        OnPropertyChanged(nameof(BrightnessText));
        OnPropertyChanged(nameof(ContrastText));
        OnPropertyChanged(nameof(GammaText));
        OnPropertyChanged(nameof(RedGammaText));
        OnPropertyChanged(nameof(GreenGammaText));
        OnPropertyChanged(nameof(BlueGammaText));

        if (_suppressApply)
        {
            return;
        }

        SettingsEdited?.Invoke(this, EventArgs.Empty);
        ScheduleApply();
    }

    private void ScheduleApply()
    {
        if (_debounceTimer is null)
        {
            ApplyNow();
            return;
        }

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnDebounceTick(DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        ApplyNow();
    }
}
