using System.Text.Json.Serialization;

namespace NvVibranceGamma.Core.Gamma;

/// <summary>
/// User-facing gamma parameters. Brightness is an offset in percent of half the range,
/// contrast is a percentage around the mid point, and the RGB channel values multiply the
/// master gamma. All values are normalized before use.
/// </summary>
public sealed record GammaSettings
{
    public const double MinGamma = 0.5;
    public const double MaxGamma = 3.0;
    public const double MinBrightness = -50;
    public const double MaxBrightness = 50;
    public const double MinContrast = 0;
    public const double MaxContrast = 200;
    public const double MinEffectiveGamma = 0.2;
    public const double MaxEffectiveGamma = 9.0;

    public bool Enabled { get; init; } = true;

    public bool ApplyToAllDisplays { get; init; } = true;

    public double Brightness { get; init; }

    public double Contrast { get; init; } = 100;

    public double Gamma { get; init; } = 1.0;

    public double RedGamma { get; init; } = 1.0;

    public double GreenGamma { get; init; } = 1.0;

    public double BlueGamma { get; init; } = 1.0;

    public static GammaSettings Default { get; } = new();

    [JsonIgnore]
    public bool IsNeutral =>
        Math.Abs(Brightness) < 0.001 &&
        Math.Abs(Contrast - 100) < 0.001 &&
        Math.Abs(Gamma - 1) < 0.001 &&
        Math.Abs(RedGamma - 1) < 0.001 &&
        Math.Abs(GreenGamma - 1) < 0.001 &&
        Math.Abs(BlueGamma - 1) < 0.001;

    public double ChannelGamma(int channel)
    {
        double perChannel = channel switch
        {
            0 => RedGamma,
            1 => GreenGamma,
            2 => BlueGamma,
            _ => throw new ArgumentOutOfRangeException(nameof(channel)),
        };

        return Math.Clamp(Gamma * perChannel, MinEffectiveGamma, MaxEffectiveGamma);
    }

    public GammaSettings WithChannel(int channel, double value) => channel switch
    {
        0 => this with { RedGamma = value },
        1 => this with { GreenGamma = value },
        2 => this with { BlueGamma = value },
        _ => throw new ArgumentOutOfRangeException(nameof(channel)),
    };

    /// <summary>Clamps every value into its supported range and replaces NaN with the default.</summary>
    public GammaSettings Normalized() => this with
    {
        Brightness = ClampOr(Brightness, MinBrightness, MaxBrightness, 0),
        Contrast = ClampOr(Contrast, MinContrast, MaxContrast, 100),
        Gamma = ClampOr(Gamma, MinGamma, MaxGamma, 1),
        RedGamma = ClampOr(RedGamma, MinGamma, MaxGamma, 1),
        GreenGamma = ClampOr(GreenGamma, MinGamma, MaxGamma, 1),
        BlueGamma = ClampOr(BlueGamma, MinGamma, MaxGamma, 1),
    };

    private static double ClampOr(double value, double min, double max, double fallback) =>
        double.IsNaN(value) ? fallback : Math.Clamp(value, min, max);
}
