using NvVibranceGamma.Core.Gamma;
using NvVibranceGamma.Core.Profiles;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void SaveThenLoadRoundTripsSettings()
    {
        using var temp = new TempDirectory();
        var store = new SettingsStore(new JsonFileStore(), temp.File("settings.json"));

        var settings = new AppSettings
        {
            Backend = BackendPreference.Nvidia,
            DesktopVibrance = 75,
            DesktopGamma = new GammaSettings { Gamma = 1.3 },
            Language = AppLanguage.EnUs,
            Theme = AppTheme.Dark,
        };
        settings.PerDisplayGamma[@"\\.\DISPLAY2"] = new GammaSettings { Brightness = 10 };

        Assert.True(store.Save(settings));
        AppSettings loaded = store.Load();

        Assert.Equal(BackendPreference.Nvidia, loaded.Backend);
        Assert.Equal(75, loaded.DesktopVibrance);
        Assert.Equal(1.3, loaded.DesktopGamma.Gamma);
        Assert.Equal(AppLanguage.EnUs, loaded.Language);
        Assert.Equal(AppTheme.Dark, loaded.Theme);
        Assert.Equal(10, loaded.GammaFor(@"\\.\DISPLAY2").Brightness);
        Assert.Equal(1.3, loaded.GammaFor(@"\\.\DISPLAY9").Gamma);
    }

    [Fact]
    public void NormalizeClampsVibranceAndGamma()
    {
        var settings = new AppSettings
        {
            DesktopVibrance = 130,
            DesktopGamma = new GammaSettings { Gamma = 100, Brightness = -900 },
        };
        settings.PerDisplayGamma["DISPLAY1"] = new GammaSettings { Contrast = 999 };

        AppSettings normalized = SettingsStore.Normalize(settings);

        Assert.Equal(100, normalized.DesktopVibrance);
        Assert.Equal(GammaSettings.MaxGamma, normalized.DesktopGamma.Gamma);
        Assert.Equal(GammaSettings.MinBrightness, normalized.DesktopGamma.Brightness);
        Assert.Equal(GammaSettings.MaxContrast, normalized.PerDisplayGamma["DISPLAY1"].Contrast);
    }

    [Fact]
    public void PerDisplayLookupIsCaseInsensitive()
    {
        var settings = new AppSettings();
        settings.PerDisplayGamma[@"\\.\DISPLAY3"] = new GammaSettings { Gamma = 1.4 };

        Assert.Equal(1.4, settings.GammaFor(@"\\.\display3").Gamma);
    }

    [Fact]
    public void MissingFileYieldsDefaults()
    {
        using var temp = new TempDirectory();
        var store = new SettingsStore(new JsonFileStore(), temp.File("settings.json"));

        AppSettings loaded = store.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.True(loaded.DesktopGamma.IsNeutral);
        Assert.True(loaded.Automation.Enabled);
    }
}
