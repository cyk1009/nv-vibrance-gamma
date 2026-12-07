using Microsoft.UI.Xaml.Controls;
using NvVibranceGamma.App.Services;
using NvVibranceGamma.Core.Displays;

namespace NvVibranceGamma.App.Views;

public sealed partial class HomePage : Page
{
    public HomePage()
    {
        InitializeComponent();

        if (App.Host is { } host)
        {
            host.DisplaysChanged += OnDisplaysChanged;
        }

        if (App.Automation is { } automation)
        {
            automation.StateChanged += OnAutomationChanged;
        }

        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) =>
        {
            if (App.Host is { } current)
            {
                current.DisplaysChanged -= OnDisplaysChanged;
            }

            if (App.Automation is { } automation)
            {
                automation.StateChanged -= OnAutomationChanged;
            }
        };
    }

    private void OnAutomationChanged(object? sender, EventArgs e)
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

        if (App.Vibrance is { } vibrance)
        {
            BackendText.Text = vibrance.IsAvailable
                ? $"{vibrance.GpuName} · 驱动 {vibrance.DriverVersion}"
                : $"不可用 — {vibrance.ErrorMessage}";
        }
        else
        {
            BackendText.Text = "检测中…";
        }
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

        ActiveProfileText.Text = App.Automation?.ActiveProfile is { } profile
            ? $"{profile.Name}（振动 {profile.VibrancePercent:0}%）"
            : App.Automation?.IsPaused == true ? "默认色彩（效果关闭）" : "桌面设置";
    }
}
