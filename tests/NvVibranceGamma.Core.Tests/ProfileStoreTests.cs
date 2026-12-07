using NvVibranceGamma.Core.Gamma;
using NvVibranceGamma.Core.Profiles;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class ProfileStoreTests
{
    [Fact]
    public void SaveThenLoadRoundTripsProfiles()
    {
        using var temp = new TempDirectory();
        var store = new ProfileStore(new JsonFileStore(), temp.File("profiles.json"));

        var profile = new GameProfile
        {
            Name = "Counter-Strike 2",
            ExecutablePath = @"C:\Games\cs2.exe",
            ProcessName = "cs2",
            VibrancePercent = 80,
            Gamma = new GammaSettings { Gamma = 1.25 },
        };

        Assert.True(store.Save(new[] { profile }));
        IReadOnlyList<GameProfile> loaded = store.Load();

        Assert.Single(loaded);
        Assert.Equal("Counter-Strike 2", loaded[0].Name);
        Assert.Equal(80, loaded[0].VibrancePercent);
        Assert.Equal(1.25, loaded[0].Gamma!.Gamma);
        Assert.NotEqual(Guid.Empty, loaded[0].Id);
    }

    [Fact]
    public void DuplicateExecutablePathsAreCollapsed()
    {
        var profiles = new[]
        {
            new GameProfile { Name = "First", ExecutablePath = @"C:\game.exe" },
            new GameProfile { Name = "Second", ExecutablePath = @"c:\GAME.EXE" },
        };

        IReadOnlyList<GameProfile> sanitized = ProfileStore.Sanitize(profiles);

        Assert.Single(sanitized);
        Assert.Equal("First", sanitized[0].Name);
    }

    [Fact]
    public void EntriesWithoutPathOrProcessNameAreDropped()
    {
        var profiles = new[]
        {
            new GameProfile { Name = "Keep", ExecutablePath = @"C:\keep.exe" },
            new GameProfile { Name = "NameOnly", ProcessName = "nameonly" },
            new GameProfile { Name = "Drop" },
        };

        IReadOnlyList<GameProfile> sanitized = ProfileStore.Sanitize(profiles);
        Assert.Equal(2, sanitized.Count);
    }

    [Fact]
    public void LevelsAreClampedAndMissingIdsRegenerated()
    {
        var profile = new GameProfile { ExecutablePath = @"C:\game.exe", VibrancePercent = 150 };
        profile.Id = Guid.Empty;

        IReadOnlyList<GameProfile> sanitized = ProfileStore.Sanitize(new[] { profile });

        Assert.Equal(100, sanitized[0].VibrancePercent);
        Assert.NotEqual(Guid.Empty, sanitized[0].Id);
    }

    [Fact]
    public void CorruptProfileFileFallsBackToEmptyList()
    {
        using var temp = new TempDirectory();
        string path = temp.File("profiles.json");
        File.WriteAllText(path, "[ not json");
        var store = new ProfileStore(new JsonFileStore(), path);

        Assert.Empty(store.Load());
    }
}
