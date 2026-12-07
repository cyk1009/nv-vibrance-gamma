using NvVibranceGamma.Core.Displays;
using NvVibranceGamma.Core.Gamma;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

internal sealed class InMemoryBaselineStore : IGammaBaselineStore
{
    public Dictionary<string, GammaBaseline> Items { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, GammaBaseline> Load() => new Dictionary<string, GammaBaseline>(Items, StringComparer.OrdinalIgnoreCase);

    public void Save(IReadOnlyDictionary<string, GammaBaseline> baselines) =>
        Items = new Dictionary<string, GammaBaseline>(baselines, StringComparer.OrdinalIgnoreCase);
}

internal sealed class FakeRampAccess : IRampAccess
{
    public Dictionary<string, GammaRamp> Ramps { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> SilentlyIgnoreWrites { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> RejectWrites { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool FailReads { get; set; }

    public int WriteCount { get; private set; }

    public List<string> Released { get; } = new();

    public GammaRamp? Read(string deviceName)
    {
        if (FailReads)
        {
            return null;
        }

        return Ramps.TryGetValue(deviceName, out GammaRamp? ramp) ? ramp : null;
    }

    public bool TryWrite(string deviceName, GammaRamp ramp)
    {
        if (FailReads || !Ramps.ContainsKey(deviceName) || RejectWrites.Contains(deviceName))
        {
            return false;
        }

        WriteCount++;
        if (!SilentlyIgnoreWrites.Contains(deviceName))
        {
            Ramps[deviceName] = ramp;
        }

        return true;
    }

    public void Release(string deviceName) => Released.Add(deviceName);

    public void Dispose()
    {
    }
}

public class GammaServiceTests
{
    private const string Device = @"\\.\DISPLAY1";

    private static (FakeRampAccess Access, InMemoryBaselineStore Store, GammaService Service) CreateService(
        GammaRamp? baseline = null)
    {
        var access = new FakeRampAccess();
        access.Ramps[Device] = baseline ?? GammaRamp.Identity();
        var store = new InMemoryBaselineStore();
        return (access, store, new GammaService(access, store));
    }

    private static DisplayInfo Display(bool advancedColor = false) => new()
    {
        DeviceName = Device,
        FriendlyName = "Test Monitor",
        Width = 2560,
        Height = 1440,
        RefreshHz = 144,
        Hdr = advancedColor
            ? new HdrState(AdvancedColorFlags.Supported | AdvancedColorFlags.Enabled)
            : new HdrState(AdvancedColorFlags.Supported),
    };

    [Fact]
    public void FirstApplyCapturesBaselineAndWritesExpectedRamp()
    {
        var baseline = GammaRamp.Identity();
        (FakeRampAccess access, InMemoryBaselineStore store, GammaService service) = CreateService(baseline);
        var settings = new GammaSettings { Gamma = 1.4, Brightness = 6 };

        GammaApplyResult result = service.Apply(Display(), settings);

        Assert.Equal(GammaApplyStatus.Applied, result.Status);
        Assert.True(access.Ramps[Device].ContentEquals(GammaCurve.Build(settings)));
        Assert.True(store.Items.ContainsKey(Device));
        Assert.True(store.Items[Device].Ramp.ContentEquals(baseline));
        Assert.Equal("Test Monitor", store.Items[Device].FriendlyName);
    }

    [Fact]
    public void NeutralSettingsRestoreBaseline()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();
        service.Apply(Display(), new GammaSettings { Gamma = 1.6 });
        Assert.False(access.Ramps[Device].IsIdentity());

        GammaApplyResult result = service.Apply(Display(), GammaSettings.Default);

        Assert.Equal(GammaApplyStatus.Neutral, result.Status);
        Assert.True(access.Ramps[Device].IsIdentity());
    }

    [Fact]
    public void DisabledSettingsRestoreBaseline()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();
        service.Apply(Display(), new GammaSettings { Contrast = 120 });

        GammaApplyResult result = service.Apply(Display(), new GammaSettings { Enabled = false });

        Assert.Equal(GammaApplyStatus.SkippedDisabled, result.Status);
        Assert.True(access.Ramps[Device].IsIdentity());
    }

    [Fact]
    public void AdvancedColorDisplayIsSkippedUnlessForced()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();

        GammaApplyResult skipped = service.Apply(Display(advancedColor: true), new GammaSettings { Gamma = 1.3 });
        Assert.Equal(GammaApplyStatus.SkippedAdvancedColor, skipped.Status);
        Assert.Equal(0, access.WriteCount);

        GammaApplyResult forced = service.Apply(
            Display(advancedColor: true),
            new GammaSettings { Gamma = 1.3 },
            allowAdvancedColor: true);
        Assert.Equal(GammaApplyStatus.Applied, forced.Status);
        Assert.Equal(1, access.WriteCount);
    }

    [Fact]
    public void VerificationFailureRollsBackToBaseline()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();
        access.SilentlyIgnoreWrites.Add(Device);

        GammaApplyResult result = service.Apply(Display(), new GammaSettings { Gamma = 2.0 });

        Assert.Equal(GammaApplyStatus.FailedVerification, result.Status);
        Assert.True(access.Ramps[Device].IsIdentity(), "The ramp must be restored after a failed verification.");
    }

    [Fact]
    public void RejectedWriteReturnsFailedWrite()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();
        access.RejectWrites.Add(Device);

        GammaApplyResult result = service.Apply(Display(), new GammaSettings { Gamma = 2.0 });

        Assert.Equal(GammaApplyStatus.FailedWrite, result.Status);
    }

    [Fact]
    public void ReadFailureReturnsFailedRead()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();
        access.FailReads = true;

        GammaApplyResult result = service.Apply(Display(), new GammaSettings { Gamma = 1.2 });

        Assert.Equal(GammaApplyStatus.FailedRead, result.Status);
    }

    [Fact]
    public void BaselinesAreReusedAcrossServiceInstances()
    {
        var access = new FakeRampAccess();
        var storedBaseline = GammaRamp.FromValues(Enumerable.Repeat((ushort)1234, GammaRamp.ValueCount).ToArray());
        access.Ramps[Device] = storedBaseline;

        var store = new InMemoryBaselineStore();
        using (var first = new GammaService(access, store))
        {
            Assert.Equal(GammaApplyStatus.Applied, first.Apply(Display(), new GammaSettings { Gamma = 1.5 }).Status);
        }

        // Simulate a restart: the ramp is still the applied one, but the baseline is loaded from disk.
        using var second = new GammaService(access, store);
        Assert.Equal(GammaApplyStatus.Neutral, second.Restore(Display()).Status);
        Assert.True(access.Ramps[Device].ContentEquals(storedBaseline));
    }

    [Fact]
    public void RestoreAllWritesEveryCapturedBaseline()
    {
        var access = new FakeRampAccess();
        access.Ramps[@"\\.\DISPLAY1"] = GammaRamp.Identity();
        access.Ramps[@"\\.\DISPLAY2"] = GammaRamp.Identity();
        var store = new InMemoryBaselineStore();
        using var service = new GammaService(access, store);

        service.Apply(new DisplayInfo { DeviceName = @"\\.\DISPLAY1" }, new GammaSettings { Gamma = 1.2 });
        service.Apply(new DisplayInfo { DeviceName = @"\\.\DISPLAY2" }, new GammaSettings { Gamma = 1.8 });
        service.RestoreAll();

        Assert.True(access.Ramps[@"\\.\DISPLAY1"].IsIdentity());
        Assert.True(access.Ramps[@"\\.\DISPLAY2"].IsIdentity());
    }

    [Fact]
    public void ReleaseForwardsToRampAccess()
    {
        (FakeRampAccess access, _, GammaService service) = CreateService();
        service.Release(Device);
        Assert.Contains(Device, access.Released);
    }
}
