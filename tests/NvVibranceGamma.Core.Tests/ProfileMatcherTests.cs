using NvVibranceGamma.Core.Monitoring;
using NvVibranceGamma.Core.Profiles;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class ProfileMatcherTests
{
    private static GameProfile Profile(
        string path,
        string name,
        bool enabled = true)
    {
        // Path.GetFileNameWithoutExtension does not treat '\\' as a separator on Linux.
        string fileName = path.Replace('\\', '/').Split('/').Last();
        return new GameProfile
        {
            Name = name,
            ExecutablePath = path,
            ProcessName = Path.GetFileNameWithoutExtension(fileName),
            Enabled = enabled,
        };
    }

    [Fact]
    public void ExactPathWinsOverProcessName()
    {
        var profiles = new[]
        {
            Profile(@"C:\Games\A\game.exe", "Wrong"),
            Profile(@"C:\Games\B\game.exe", "Right"),
        };

        GameProfile? match = ProfileMatcher.Find(profiles, @"c:\games\b\GAME.EXE", "game");
        Assert.NotNull(match);
        Assert.Equal("Right", match!.Name);
    }

    [Fact]
    public void FallsBackToProcessNameWhenPathIsUnknown()
    {
        var profiles = new[] { Profile(@"C:\Games\Cs2\cs2.exe", "CS2") };

        Assert.Equal("CS2", ProfileMatcher.Find(profiles, null, "CS2")?.Name);
        Assert.Equal("CS2", ProfileMatcher.Find(profiles, string.Empty, "cs2.exe")?.Name);
    }

    [Fact]
    public void DisabledProfilesNeverMatch()
    {
        var profiles = new[] { Profile(@"C:\Games\cs2.exe", "CS2", enabled: false) };
        Assert.Null(ProfileMatcher.Find(profiles, @"C:\Games\cs2.exe", "cs2"));
    }

    [Fact]
    public void UnknownProcessDoesNotMatch()
    {
        var profiles = new[] { Profile(@"C:\Games\cs2.exe", "CS2") };
        Assert.Null(ProfileMatcher.Find(profiles, @"C:\Games\other.exe", "other"));
    }

    [Fact]
    public void EmptyInputDoesNotMatch()
    {
        var profiles = new[] { Profile(@"C:\Games\cs2.exe", "CS2") };
        Assert.Null(ProfileMatcher.Find(profiles, null, null));
        Assert.Null(ProfileMatcher.Find(profiles, "  ", " "));
    }

    [Fact]
    public void QuotesAndExtensionAreNormalized()
    {
        Assert.Equal(@"C:\Games\cs2.exe", ProfileMatcher.NormalizePath("  \"C:\\Games\\cs2.exe\"  "));
        Assert.Equal("cs2", ProfileMatcher.StripExtension("cs2.exe"));
        Assert.Equal("cs2", ProfileMatcher.StripExtension("cs2"));
        Assert.Equal(string.Empty, ProfileMatcher.StripExtension(null));
    }
}

public class ProfileMatcherTitleTests
{
    [Fact]
    public void WindowTitleMatchesWhenProcessInfoIsUnavailable()
    {
        var profile = new GameProfile
        {
            Name = "EscapeFromTarkov",
            ExecutablePath = @"D:\Games\EscapeFromTarkov.exe",
            ProcessName = "EscapeFromTarkov",
            Enabled = true,
        };

        GameProfile? match = ProfileMatcher.Find(
            new[] { profile },
            executablePath: string.Empty,
            processName: string.Empty,
            windowTitle: "EscapeFromTarkov");

        Assert.NotNull(match);
        Assert.Equal("EscapeFromTarkov", match!.Name);
    }

    [Fact]
    public void UnrelatedWindowTitleDoesNotMatch()
    {
        var profile = new GameProfile { Name = "CS2", ProcessName = "cs2", Enabled = true };
        Assert.Null(ProfileMatcher.Find(new[] { profile }, null, null, "记事本"));
    }
}
