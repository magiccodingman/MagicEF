using System.Text.Json.Serialization;

namespace MagicEF.Core.Configuration;

public sealed class MagicEfConfiguration
{
    [JsonPropertyName("$schema")]
    public string Schema { get; set; } = "https://raw.githubusercontent.com/magiccodingman/MagicEF/main/schemas/magicef.schema.json";

    public int SchemaVersion { get; set; } = 1;
    public string Project { get; set; } = string.Empty;
    public string Context { get; set; } = string.Empty;
    public EntitySettings Entities { get; set; } = new();
    public ProtocolSettings Protocol { get; set; } = new();
    public EnforcementSettings Enforcement { get; set; } = new();
    public GenerationSettings Generation { get; set; } = new();
}

public sealed class EntitySettings
{
    public string? Namespace { get; set; }
    public string Path { get; set; } = "Entities";
    public List<string> Excluded { get; set; } = [];
    public List<string> ReadOnly { get; set; } = [];
}

public sealed class ProtocolSettings
{
    public ArtifactSettings RepositoryInterface { get; set; } = new("Repositories/Interfaces");
    public RepositorySettings Repository { get; set; } = new();
    public ArtifactSettings Extensions { get; set; } = new("Extensions");
    public ArtifactSettings Metadata { get; set; } = new("Metadata");
    public bool StronglyTypedGetById { get; set; } = true;
    public bool GeneratedRegistration { get; set; } = true;
}

public class ArtifactSettings
{
    public ArtifactSettings()
    {
    }

    public ArtifactSettings(string path) => Path = path;

    public bool Enabled { get; set; } = true;
    public string Path { get; set; } = string.Empty;
    public string? Namespace { get; set; }
}

public sealed class RepositorySettings : ArtifactSettings
{
    public RepositorySettings() : base("Repositories")
    {
    }

    public string BaseType { get; set; } = "MagicEF.Protocol.RepositoryBase<{Entity}>";
}

public sealed class EnforcementSettings
{
    public DirectDbContextAccessSettings DirectDbContextAccess { get; set; } = new();
}

public sealed class DirectDbContextAccessSettings
{
    public bool Enabled { get; set; } = true;
    public string Severity { get; set; } = "error";
    public List<string> AllowedNamespaces { get; set; } = [];
}

public sealed class GenerationSettings
{
    public string GeneratedPath { get; set; } = "MagicEF.Generated";
}

public sealed record LoadedConfiguration(
    MagicEfConfiguration Value,
    string ConfigPath,
    string ProjectPath,
    string ProjectDirectory);

