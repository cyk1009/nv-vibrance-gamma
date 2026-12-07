using NvVibranceGamma.Core.Displays;
using NvVibranceGamma.Core.Gamma;
using NvVibranceGamma.Core.Profiles;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class GammaBaselineStoreTests
{
    [Fact]
    public void SaveThenLoadRoundTripsRamp()
    {
        using var temp = new TempDirectory();
        var store = new JsonGammaBaselineStore(new JsonFileStore(), temp.File("gamma-baseline.json"));
        GammaRamp ramp = GammaCurve.Build(new GammaSettings { Gamma = 1.7, Brightness = -4 });

        store.Save(new Dictionary<string, GammaBaseline>
        {
            [@"\\.\DISPLAY1"] = new(@"\\.\DISPLAY1", "Dell", ramp, DateTimeOffset.UnixEpoch),
        });

        IReadOnlyDictionary<string, GammaBaseline> loaded = store.Load();
        Assert.True(loaded.ContainsKey(@"\\.\DISPLAY1"));
        Assert.Equal("Dell", loaded[@"\\.\DISPLAY1"].FriendlyName);
        Assert.True(loaded[@"\\.\DISPLAY1"].Ramp.ContentEquals(ramp));
    }

    [Fact]
    public void MissingFileYieldsEmptySet()
    {
        using var temp = new TempDirectory();
        var store = new JsonGammaBaselineStore(new JsonFileStore(), temp.File("gamma-baseline.json"));
        Assert.Empty(store.Load());
    }

    [Fact]
    public void InvalidRampEntriesAreSkippedIndividually()
    {
        using var temp = new TempDirectory();
        string path = temp.File("gamma-baseline.json");
        File.WriteAllText(path, """
        {
          "schemaVersion": 1,
          "displays": {
            "\\\\.\\DISPLAY1": { "deviceName": "\\\\.\\DISPLAY1", "friendlyName": "Good", "ramp": "AAAA", "capturedUtc": "2026-01-01T00:00:00+00:00" },
            "\\\\.\\DISPLAY2": { "deviceName": "\\\\.\\DISPLAY2", "friendlyName": "Bad", "ramp": "not-base64", "capturedUtc": "2026-01-01T00:00:00+00:00" }
          }
        }
        """);

        var store = new JsonGammaBaselineStore(new JsonFileStore(), path);
        IReadOnlyDictionary<string, GammaBaseline> loaded = store.Load();

        Assert.Empty(loaded);
    }
}

public class HdrStateTests
{
    [Fact]
    public void UnsupportedDisplayIsSdr()
    {
        var state = new HdrState(AdvancedColorFlags.None);
        Assert.False(state.IsAdvancedColorEnabled);
        Assert.Equal("SDR", state.Describe());
    }

    [Fact]
    public void EnabledAdvancedColorBlocksRampByDefault()
    {
        var state = new HdrState(AdvancedColorFlags.Supported | AdvancedColorFlags.Enabled | AdvancedColorFlags.WideColorEnforced);
        Assert.True(state.IsAdvancedColorEnabled);
        Assert.True(state.IsWideColorEnforced);
        Assert.Contains("HDR", state.Describe());
    }

    [Fact]
    public void SupportedButDisabledReportsSdr()
    {
        var state = new HdrState(AdvancedColorFlags.Supported);
        Assert.False(state.IsAdvancedColorEnabled);
        Assert.Contains("SDR", state.Describe());
    }
}

public class DisplayInfoTests
{
    [Fact]
    public void LabelsPreferFriendlyName()
    {
        var display = new DisplayInfo
        {
            DeviceName = @"\\.\DISPLAY1",
            FriendlyName = "LG UltraGear",
            Width = 2560,
            Height = 1440,
            RefreshHz = 165,
        };

        Assert.Equal("LG UltraGear", display.DisplayLabel);
        Assert.Equal("2560×1440 @ 165 Hz", display.ResolutionLabel);
    }

    [Fact]
    public void LabelsFallBackToDeviceName()
    {
        var display = new DisplayInfo { DeviceName = @"\\.\DISPLAY2" };
        Assert.Equal(@"\\.\DISPLAY2", display.DisplayLabel);
        Assert.Equal("未知分辨率", display.ResolutionLabel);
    }
}
