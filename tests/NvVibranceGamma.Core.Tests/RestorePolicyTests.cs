using NvVibranceGamma.Core.Monitoring;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class RestorePolicyTests
{
    [Fact]
    public void NewProcessForSameProfileIsDetected()
    {
        Assert.True(RestorePolicy.ShouldReapplyForNewProcess(1234, 5678));
        Assert.False(RestorePolicy.ShouldReapplyForNewProcess(1234, 1234));
        Assert.False(RestorePolicy.ShouldReapplyForNewProcess(0, 5678));
        Assert.False(RestorePolicy.ShouldReapplyForNewProcess(1234, 0));
    }
}
