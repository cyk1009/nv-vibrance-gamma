using VibranceStudio.Core.Monitoring;
using Xunit;

namespace VibranceStudio.Core.Tests;

public class RestorePolicyTests
{
    [Fact]
    public void LegacyModeRestoresOnForegroundLoss()
    {
        Assert.True(RestorePolicy.ShouldRestoreOnForegroundLoss(false, hasActiveProfile: true, activeProcessAlive: true));
    }

    [Fact]
    public void KeepModeDoesNotRestoreWhileGameIsRunning()
    {
        Assert.False(RestorePolicy.ShouldRestoreOnForegroundLoss(true, hasActiveProfile: true, activeProcessAlive: true));
    }

    [Fact]
    public void KeepModeRestoresAfterProcessExit()
    {
        Assert.True(RestorePolicy.ShouldRestoreOnForegroundLoss(true, hasActiveProfile: true, activeProcessAlive: false));
    }

    [Fact]
    public void NoActiveProfileNeverRestores()
    {
        Assert.False(RestorePolicy.ShouldRestoreOnForegroundLoss(false, hasActiveProfile: false, activeProcessAlive: false));
        Assert.False(RestorePolicy.ShouldRestoreOnForegroundLoss(true, hasActiveProfile: false, activeProcessAlive: true));
    }

    [Fact]
    public void NewProcessForSameProfileIsDetected()
    {
        Assert.True(RestorePolicy.ShouldReapplyForNewProcess(1234, 5678));
        Assert.False(RestorePolicy.ShouldReapplyForNewProcess(1234, 1234));
        Assert.False(RestorePolicy.ShouldReapplyForNewProcess(0, 5678));
        Assert.False(RestorePolicy.ShouldReapplyForNewProcess(1234, 0));
    }
}
