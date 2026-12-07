using NvVibranceGamma.Core.Profiles;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NvVibranceGammaTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

public class JsonFileStoreTests
{
    private sealed class Sample
    {
        public string Name { get; set; } = "sample";

        public int Count { get; set; }
    }

    [Fact]
    public void MissingFileReturnsFactoryDefault()
    {
        using var temp = new TempDirectory();
        var store = new JsonFileStore();

        Sample loaded = store.Load(temp.File("missing.json"), () => new Sample { Name = "fallback", Count = 3 });

        Assert.Equal("fallback", loaded.Name);
        Assert.Equal(3, loaded.Count);
    }

    [Fact]
    public void SaveThenLoadRoundTrips()
    {
        using var temp = new TempDirectory();
        var store = new JsonFileStore();
        string path = temp.File("data.json");

        Assert.True(store.Save(path, new Sample { Name = "gamma", Count = 7 }));
        Sample loaded = store.Load(path, () => new Sample());

        Assert.Equal("gamma", loaded.Name);
        Assert.Equal(7, loaded.Count);
    }

    [Fact]
    public void CorruptFileIsQuarantinedAndDefaultsReturned()
    {
        using var temp = new TempDirectory();
        var store = new JsonFileStore();
        string path = temp.File("data.json");
        File.WriteAllText(path, "{ this is not json ");

        Sample loaded = store.Load(path, () => new Sample { Name = "fallback" });

        Assert.Equal("fallback", loaded.Name);
        Assert.False(File.Exists(path));
        Assert.NotEmpty(Directory.GetFiles(temp.Path, "data.json.corrupt-*"));
    }

    [Fact]
    public void SecondSaveKeepsBackup()
    {
        using var temp = new TempDirectory();
        var store = new JsonFileStore();
        string path = temp.File("data.json");

        Assert.True(store.Save(path, new Sample { Count = 1 }));
        Assert.True(store.Save(path, new Sample { Count = 2 }));

        Assert.True(File.Exists(path + ".bak"));
        Assert.Equal(2, store.Load(path, () => new Sample()).Count);
    }

    [Fact]
    public void EmptyFileReturnsFactoryDefault()
    {
        using var temp = new TempDirectory();
        var store = new JsonFileStore();
        string path = temp.File("empty.json");
        File.WriteAllText(path, string.Empty);

        Sample loaded = store.Load(path, () => new Sample { Name = "fallback" });
        Assert.Equal("fallback", loaded.Name);
    }
}
