using NvVibranceGamma.Core.Gamma;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class GammaSettingsTests
{
    [Fact]
    public void DefaultIsNeutral()
    {
        Assert.True(GammaSettings.Default.IsNeutral);
    }

    [Fact]
    public void NonDefaultValuesAreNotNeutral()
    {
        Assert.False((GammaSettings.Default with { Brightness = 3 }).IsNeutral);
        Assert.False((GammaSettings.Default with { Contrast = 101 }).IsNeutral);
        Assert.False((GammaSettings.Default with { Gamma = 1.05 }).IsNeutral);
        Assert.False((GammaSettings.Default with { BlueGamma = 1.2 }).IsNeutral);
    }

    [Fact]
    public void NormalizationClampsEveryValue()
    {
        var settings = new GammaSettings
        {
            Brightness = 500,
            Contrast = -5,
            Gamma = 0.01,
            RedGamma = 9,
            GreenGamma = double.NaN,
            BlueGamma = 1.0001,
        }.Normalized();

        Assert.Equal(GammaSettings.MaxBrightness, settings.Brightness);
        Assert.Equal(GammaSettings.MinContrast, settings.Contrast);
        Assert.Equal(GammaSettings.MinGamma, settings.Gamma);
        Assert.Equal(GammaSettings.MaxGamma, settings.RedGamma);
        Assert.Equal(1, settings.GreenGamma);
        Assert.Equal(1.0001, settings.BlueGamma);
    }

    [Fact]
    public void ChannelGammaMultipliesMasterGamma()
    {
        var settings = new GammaSettings { Gamma = 1.5, RedGamma = 1.5 };
        Assert.Equal(2.25, settings.ChannelGamma(0), 6);
        Assert.Equal(1.5, settings.ChannelGamma(1), 6);
    }

    [Fact]
    public void EffectiveGammaIsClamped()
    {
        var settings = new GammaSettings { Gamma = 3, RedGamma = 3, BlueGamma = 0.5 };
        Assert.Equal(GammaSettings.MaxEffectiveGamma, settings.ChannelGamma(0), 6);
        Assert.Equal(1.5, settings.ChannelGamma(2), 6);
        Assert.Equal(GammaSettings.MinEffectiveGamma, new GammaSettings { Gamma = 0.5, GreenGamma = 0.3 }.ChannelGamma(1), 6);
    }

    [Fact]
    public void WithChannelReplacesOnlyRequestedChannel()
    {
        GammaSettings updated = GammaSettings.Default.WithChannel(2, 1.4);
        Assert.Equal(1.4, updated.BlueGamma);
        Assert.Equal(1, updated.RedGamma);
        Assert.Equal(1, updated.GreenGamma);
        Assert.Throws<ArgumentOutOfRangeException>(() => GammaSettings.Default.WithChannel(3, 1));
    }
}
