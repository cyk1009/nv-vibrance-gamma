using NvVibranceGamma.Core.Gamma;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class GammaRampTests
{
    [Fact]
    public void IdentityRampIsDetected()
    {
        Assert.True(GammaRamp.Identity().IsIdentity());
    }

    [Fact]
    public void MismatchedPayloadLengthIsRejected()
    {
        Assert.Throws<ArgumentException>(() => GammaRamp.FromValues(new ushort[10]));
    }

    [Fact]
    public void Base64RoundTripPreservesValues()
    {
        var values = new ushort[GammaRamp.ValueCount];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = (ushort)(i * 7 % 65536);
        }

        GammaRamp original = GammaRamp.FromValues(values);
        GammaRamp restored = GammaRamp.FromBase64(original.ToBase64());

        Assert.True(original.ContentEquals(restored));
        Assert.Equal(0, original.MaxDelta(restored));
    }

    [Fact]
    public void InvalidBase64PayloadIsRejected()
    {
        string tooShort = Convert.ToBase64String(new byte[4]);
        Assert.Throws<FormatException>(() => GammaRamp.FromBase64(tooShort));
    }

    [Fact]
    public void MaxDeltaFindsLargestDifference()
    {
        GammaRamp identity = GammaRamp.Identity();
        ushort[] values = identity.ToArray();
        values[42] += 17;
        values[500] += 3;
        GammaRamp modified = GammaRamp.FromValues(values);

        Assert.Equal(17, identity.MaxDelta(modified));
        Assert.False(identity.ContentEquals(modified));
    }

    [Fact]
    public void IndexerValidatesChannelAndIndex()
    {
        GammaRamp ramp = GammaRamp.Identity();
        Assert.Throws<ArgumentOutOfRangeException>(() => ramp.Get(3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ramp.Get(0, 256));
        Assert.Throws<ArgumentOutOfRangeException>(() => ramp.Get(-1, 0));
    }
}
