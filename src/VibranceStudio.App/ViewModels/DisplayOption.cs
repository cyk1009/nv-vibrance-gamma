using VibranceStudio.Core.Displays;

namespace VibranceStudio.App.ViewModels;

/// <summary>Bindable wrapper for one monitor in the display selector.</summary>
public sealed class DisplayOption
{
    public DisplayOption(DisplayInfo display)
    {
        Display = display;
    }

    public DisplayInfo Display { get; }

    public string Title => Display.IsPrimary ? $"{Display.DisplayLabel}（主显示器）" : Display.DisplayLabel;

    public string Subtitle => $"{Display.ResolutionLabel} · {Display.Hdr.Describe()}";

    public string DeviceName => Display.DeviceName;

    public override string ToString() => Title;
}
