namespace VibranceStudio.Core.Gamma;

/// <summary>Pure gamma curve math. Kept free of Win32 so it can be exhaustively unit tested.</summary>
public static class GammaCurve
{
    /// <summary>Evaluates the normalized transfer function for a channel. Input and output are 0..1.</summary>
    public static double Evaluate(GammaSettings settings, int channel, double x)
    {
        ArgumentNullException.ThrowIfNull(settings);
        GammaSettings normalized = settings.Normalized();

        double contrast = normalized.Contrast / 100.0;
        double brightness = normalized.Brightness / 100.0 * 0.5;
        double gamma = normalized.ChannelGamma(channel);

        double y = Math.Clamp((x - 0.5) * contrast + 0.5 + brightness, 0.0, 1.0);
        return Math.Clamp(Math.Pow(y, 1.0 / gamma), 0.0, 1.0);
    }

    /// <summary>Builds the 3x1024 float ramp used by NvAPI_DISP_SetTargetGammaCorrection.</summary>
    public static float[] BuildNvidia(GammaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var values = new float[GammaRamp.Channels * 1024];
        for (int channel = 0; channel < GammaRamp.Channels; channel++)
        {
            int offset = channel * 1024;
            for (int index = 0; index < 1024; index++)
            {
                double x = index / 1023.0;
                values[offset + index] = (float)Evaluate(settings, channel, x);
            }
        }

        return values;
    }

    /// <summary>Builds the 256-entry ramp that is handed to the graphics driver.</summary>
    public static GammaRamp Build(GammaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        GammaSettings normalized = settings.Normalized();

        double contrast = normalized.Contrast / 100.0;
        double brightness = normalized.Brightness / 100.0 * 0.5;
        var values = new ushort[GammaRamp.ValueCount];

        for (int channel = 0; channel < GammaRamp.Channels; channel++)
        {
            double inverseGamma = 1.0 / normalized.ChannelGamma(channel);
            int offset = channel * GammaRamp.Entries;

            for (int index = 0; index < GammaRamp.Entries; index++)
            {
                double x = index / (double)(GammaRamp.Entries - 1);
                double y = Math.Clamp((x - 0.5) * contrast + 0.5 + brightness, 0.0, 1.0);
                double mapped = Math.Clamp(Math.Pow(y, inverseGamma), 0.0, 1.0);
                values[offset + index] = (ushort)Math.Round(mapped * ushort.MaxValue, MidpointRounding.AwayFromZero);
            }
        }

        return GammaRamp.FromValues(values);
    }
}
