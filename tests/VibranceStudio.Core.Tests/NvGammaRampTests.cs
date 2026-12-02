using VibranceStudio.Core.Gamma;
using Xunit;

namespace VibranceStudio.Core.Tests;

public class NvGammaRampTests
{
    [Fact]
    public void NeutralSettingsProduceLinearFloatRamp()
    {
        float[] ramp = GammaCurve.BuildNvidia(new GammaSettings());

        Assert.Equal(3 * 1024, ramp.Length);
        for (int channel = 0; channel < 3; channel++)
        {
            int offset = channel * 1024;
            Assert.Equal(0.0f, ramp[offset], 3);
            Assert.Equal(1.0f, ramp[offset + 1023], 3);
            Assert.Equal(0.5f, ramp[offset + 512], 2);
        }
    }

    [Fact]
    public void GammaAboveOneRaisesMidtones()
    {
        float[] linear = GammaCurve.BuildNvidia(new GammaSettings());
        float[] bright = GammaCurve.BuildNvidia(new GammaSettings { Gamma = 1.5 });

        Assert.True(bright[512] > linear[512]);
    }

    [Fact]
    public void GdiIdentityResamplesToIdentityFloatRamp()
    {
        float[] ramp = GammaRamp.Identity().ToNvidia();

        Assert.Equal(3 * 1024, ramp.Length);
        Assert.Equal(0.0f, ramp[0], 3);
        Assert.Equal(1.0f, ramp[1023], 3);
        Assert.Equal(0.5f, ramp[512], 2);
    }
}
