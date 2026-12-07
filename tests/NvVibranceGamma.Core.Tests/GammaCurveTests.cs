using NvVibranceGamma.Core.Gamma;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class GammaCurveTests
{
    [Fact]
    public void DefaultSettingsProduceIdentityRamp()
    {
        GammaRamp ramp = GammaCurve.Build(GammaSettings.Default);
        Assert.True(ramp.IsIdentity());
        for (int channel = 0; channel < GammaRamp.Channels; channel++)
        {
            for (int index = 0; index < GammaRamp.Entries; index++)
            {
                Assert.Equal(index * 257, ramp[channel, index]);
            }
        }
    }

    [Fact]
    public void RampIsMonotonicForAllChannels()
    {
        var settings = new GammaSettings
        {
            Brightness = 12,
            Contrast = 140,
            Gamma = 1.8,
            RedGamma = 1.2,
            GreenGamma = 0.9,
            BlueGamma = 1.4,
        };

        GammaRamp ramp = GammaCurve.Build(settings);
        for (int channel = 0; channel < GammaRamp.Channels; channel++)
        {
            for (int index = 1; index < GammaRamp.Entries; index++)
            {
                Assert.True(
                    ramp[channel, index] >= ramp[channel, index - 1],
                    $"Channel {channel} is not monotonic at index {index}.");
            }
        }
    }

    [Theory]
    [InlineData(2.2)]
    [InlineData(3.0)]
    public void GammaAboveOneBrightensMidtones(double gamma)
    {
        GammaRamp ramp = GammaCurve.Build(new GammaSettings { Gamma = gamma });
        Assert.True(ramp[0, 128] > 32768, $"Expected midtone to brighten for gamma {gamma}.");
        Assert.Equal(0, ramp[0, 0]);
        Assert.Equal(65535, ramp[0, 255]);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(0.8)]
    public void GammaBelowOneDarkensMidtones(double gamma)
    {
        GammaRamp ramp = GammaCurve.Build(new GammaSettings { Gamma = gamma });
        Assert.True(ramp[0, 128] < 32768, $"Expected midtone to darken for gamma {gamma}.");
    }

    [Fact]
    public void PerChannelGammaOnlyAffectsItsOwnChannel()
    {
        GammaRamp baseline = GammaCurve.Build(GammaSettings.Default);
        GammaRamp reddish = GammaCurve.Build(new GammaSettings { RedGamma = 1.6 });

        Assert.True(reddish[0, 128] > baseline[0, 128]);
        Assert.Equal(baseline[1, 128], reddish[1, 128]);
        Assert.Equal(baseline[2, 128], reddish[2, 128]);
    }

    [Fact]
    public void ZeroContrastCollapsesEverythingToMidGray()
    {
        GammaRamp ramp = GammaCurve.Build(new GammaSettings { Contrast = 0 });
        ushort expected = (ushort)Math.Round(0.5 * ushort.MaxValue, MidpointRounding.AwayFromZero);

        for (int channel = 0; channel < GammaRamp.Channels; channel++)
        {
            for (int index = 0; index < GammaRamp.Entries; index++)
            {
                Assert.Equal(expected, ramp[channel, index]);
            }
        }
    }

    [Fact]
    public void BrightnessRaisesDarkTonesAndClipsHighlights()
    {
        GammaRamp bright = GammaCurve.Build(new GammaSettings { Brightness = 25 });
        Assert.True(bright[0, 0] > 0);
        Assert.Equal(65535, bright[0, 255]);
    }

    [Fact]
    public void NegativeBrightnessLowersHighTones()
    {
        GammaRamp dark = GammaCurve.Build(new GammaSettings { Brightness = -25 });
        Assert.Equal(0, dark[0, 0]);
        Assert.True(dark[0, 255] < 65535);
    }

    [Fact]
    public void ExtremeSettingsStayWithinRampBounds()
    {
        var settings = new GammaSettings
        {
            Brightness = -1000,
            Contrast = 1000,
            Gamma = 99,
            RedGamma = 0.001,
            GreenGamma = 12,
            BlueGamma = double.NaN,
        };

        GammaRamp ramp = GammaCurve.Build(settings);
        for (int channel = 0; channel < GammaRamp.Channels; channel++)
        {
            for (int index = 0; index < GammaRamp.Entries; index++)
            {
                Assert.InRange(ramp[channel, index], 0, 65535);
            }
        }
    }

    [Fact]
    public void EvaluateMatchesBuiltRamp()
    {
        var settings = new GammaSettings { Brightness = 5, Contrast = 120, Gamma = 1.7 };
        GammaRamp ramp = GammaCurve.Build(settings);

        for (int index = 0; index < GammaRamp.Entries; index++)
        {
            double x = index / (double)(GammaRamp.Entries - 1);
            double expected = GammaCurve.Evaluate(settings, 0, x) * ushort.MaxValue;
            Assert.InRange(Math.Abs(expected - ramp[0, index]), 0, 1.0);
        }
    }

    [Fact]
    public void ClampedSettingsKeepIdentityWhenInputsAreInvalid()
    {
        var settings = new GammaSettings { Brightness = double.NaN, Contrast = double.NaN, Gamma = double.NaN };
        GammaSettings normalized = settings.Normalized();

        Assert.Equal(0, normalized.Brightness);
        Assert.Equal(100, normalized.Contrast);
        Assert.Equal(1, normalized.Gamma);
        Assert.True(GammaCurve.Build(settings).IsIdentity());
    }
}
