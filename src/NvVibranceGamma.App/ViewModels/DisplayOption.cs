using NvVibranceGamma.Core.Displays;

namespace NvVibranceGamma.App.ViewModels;

/// <summary>Bindable wrapper for one monitor in the display selector.</summary>
public sealed class DisplayOption
{
    public DisplayOption(DisplayInfo display)
    {
        Display = display;
    }

    public DisplayInfo Display { get; }

    public string Title => Display.IsPrimary ? $"{Display.DisplayLabel}（主显示器）" : Display.DisplayLabel;

    public string Subtitle =>
        Display.EdidGamma is { } gamma
            ? $"{Display.ResolutionLabel} · {Display.Hdr.Describe()} · 原生伽马 {gamma:0.00}（EDID）"
            : $"{Display.ResolutionLabel} · {Display.Hdr.Describe()}";

    public string DeviceName => Display.DeviceName;

    public override string ToString() => Title;
}
