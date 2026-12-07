using System.Runtime.Versioning;

namespace NvVibranceGamma.Core.Displays;

/// <summary>Raw flags reported by DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO.</summary>
[Flags]
public enum AdvancedColorFlags
{
    None = 0,
    Supported = 1 << 0,
    Enabled = 1 << 1,
    WideColorEnforced = 1 << 2,
    ForceDisabled = 1 << 3,
}

public sealed record HdrState(AdvancedColorFlags Flags)
{
    public static HdrState Unsupported { get; } = new(AdvancedColorFlags.None);

    public bool IsSupported => Flags.HasFlag(AdvancedColorFlags.Supported);

    /// <summary>
    /// True when the display runs HDR or Windows 11 auto color management. In both cases the
    /// GDI gamma ramp is unreliable, so writes are gated by the caller.
    /// </summary>
    public bool IsAdvancedColorEnabled => Flags.HasFlag(AdvancedColorFlags.Enabled);

    public bool IsWideColorEnforced => Flags.HasFlag(AdvancedColorFlags.WideColorEnforced);

    public string Describe()
    {
        if (!IsSupported)
        {
            return "SDR";
        }

        if (!IsAdvancedColorEnabled)
        {
            return "SDR（支持高级颜色）";
        }

        return IsWideColorEnforced ? "HDR / 广色域" : "高级颜色（ACM/HDR）";
    }
}

/// <summary>One display as seen by the app. Immutable; refresh produces new instances.</summary>
public sealed record DisplayInfo
{
    public required string DeviceName { get; init; }

    public string FriendlyName { get; init; } = string.Empty;

    /// <summary>Stable-ish monitor interface path from DISPLAYCONFIG_TARGET_DEVICE_NAME.</summary>
    public string MonitorPath { get; init; } = string.Empty;

    public bool IsPrimary { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public int RefreshHz { get; init; }

    public HdrState Hdr { get; init; } = HdrState.Unsupported;

    /// <summary>Native gamma advertised by the monitor EDID, or null when unavailable.</summary>
    public double? EdidGamma { get; init; }

    public string DisplayLabel =>
        string.IsNullOrWhiteSpace(FriendlyName) ? DeviceName : FriendlyName;

    public string ResolutionLabel =>
        Width > 0 && Height > 0 ? $"{Width}×{Height} @ {RefreshHz} Hz" : "未知分辨率";
}
