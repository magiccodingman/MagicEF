using MagicEF.Core.Configuration;

namespace MagicEF.Core.Tests;

public sealed class ConfigurationLoaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "magicef-config-" + Guid.NewGuid().ToString("N"));

    public ConfigurationLoaderTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void SaveAndLoadResolvesProjectRelativeToConfiguration()
    {
        var project = Path.Combine(_directory, "Sample.csproj");
        File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        var path = Path.Combine(_directory, "magicef.json");
        var loader = new ConfigurationLoader();

        loader.Save(path, new MagicEfConfiguration
        {
            Project = "Sample.csproj",
            Context = "SampleContext"
        }, overwrite: false);

        var loaded = loader.Load(path);
        Assert.Equal(project, loaded.ProjectPath);
        Assert.Equal(1, loaded.Value.SchemaVersion);
    }

    [Fact]
    public void RejectsUnsupportedSchemaVersion()
    {
        var configuration = new MagicEfConfiguration
        {
            SchemaVersion = 42,
            Project = "Sample.csproj",
            Context = "SampleContext"
        };

        var exception = Assert.Throws<ConfigurationException>(() => ConfigurationLoader.Validate(configuration));
        Assert.Contains("schemaVersion", exception.Message);
    }

    [Fact]
    public void RejectsOutputTraversal()
    {
        var configuration = new MagicEfConfiguration
        {
            Project = "Sample.csproj",
            Context = "SampleContext"
        };
        configuration.Protocol.Repository.Path = "../outside";

        Assert.Throws<ConfigurationException>(() => ConfigurationLoader.Validate(configuration));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}

