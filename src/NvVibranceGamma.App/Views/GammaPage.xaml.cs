using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NvVibranceGamma.App.Services;
using NvVibranceGamma.App.ViewModels;
using NvVibranceGamma.Core.Gamma;

namespace NvVibranceGamma.App.Views;

public sealed partial class GammaPage : Page
{
    public GammaPage()
    {
        AppHost host = App.Host ?? throw new InvalidOperationException("The application host is not initialized.");
        ViewModel = new GammaViewModel(host);
        InitializeComponent();

        ViewModel.SettingsEdited += OnSettingsEdited;
        Loaded += (_, _) => Redraw();
        Unloaded += OnUnloaded;
    }

    public GammaViewModel ViewModel { get; }

    private void OnSettingsEdited(object? sender, EventArgs e) => Redraw();

    private void Redraw()
    {
        GammaSettings settings = ViewModel.CurrentSettings;
        Curve.SetSettings(settings);
        Preview.SetRamps(ViewModel.BaselineRamp, GammaCurve.Build(settings));
    }

    private void ApplyNow_Click(object sender, RoutedEventArgs e) => ViewModel.ApplyNow();

    private void RestoreDefault_Click(object sender, RoutedEventArgs e) => ViewModel.RestoreWindowsDefault();

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.SettingsEdited -= OnSettingsEdited;
        ViewModel.Dispose();
    }
}
