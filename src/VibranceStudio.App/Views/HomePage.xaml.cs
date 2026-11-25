using Microsoft.UI.Xaml.Controls;
using VibranceStudio.App.Services;
using VibranceStudio.Core.Displays;

namespace VibranceStudio.App.Views;

public sealed partial class HomePage : Page
{
    public HomePage()
    {
        InitializeComponent();

        if (App.Host is { } host)
        {
            host.DisplaysChanged += OnDisplaysChanged;
        }

        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) =>
        {
            if (App.Host is { } current)
            {
                current.DisplaysChanged -= OnDisplaysChanged;
            }
        };
    }

    private void OnDisplaysChanged(object? sender, IReadOnlyList<DisplayInfo> displays)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            Refresh();
        }
        else
        {
            DispatcherQueue.TryEnqueue(Refresh);
        }
    }

    private void Refresh()
    {
        AppHost? host = App.Host;
        if (host is null)
        {
            return;
        }

        BackendText.Text = "NVIDIA · P3 阶段接入";
        DisplaysText.Text = host.Displays.Count == 0
            ? "未检测到显示器"
            : string.Join("；", host.Displays.Select(display => $"{display.DisplayLabel} · {display.ResolutionLabel}"));

        VibranceText.Text = $"{host.Settings.DesktopVibrance:0}%（50% = 驱动默认）";

        var gamma = host.Settings.DesktopGamma;
        GammaText.Text = gamma.IsNeutral
            ? "中性（未写入 ramp）"
            : $"γ {gamma.Gamma:0.00} · 对比度 {gamma.Contrast:0}%";

        HdrText.Text = host.Displays.Any(display => display.Hdr.IsAdvancedColorEnabled)
            ? "有显示器处于 HDR / 高级颜色"
            : "全部 SDR";
    }
}
