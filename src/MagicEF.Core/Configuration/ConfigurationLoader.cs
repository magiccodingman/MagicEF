using System.Text.Json;

namespace MagicEF.Core.Configuration;

public sealed class ConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class ConfigurationLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        WriteIndented = true
    };

    public LoadedConfiguration Load(string configPath)
    {
        var fullConfigPath = Path.GetFullPath(configPath);
        if (!File.Exists(fullConfigPath))
        {
            throw new ConfigurationException($"MagicEF configuration was not found: {fullConfigPath}");
        }

        MagicEfConfiguration configuration;
        try
        {
            configuration = JsonSerializer.Deserialize<MagicEfConfiguration>(
                File.ReadAllText(fullConfigPath), JsonOptions)
                ?? throw new ConfigurationException("MagicEF configuration is empty.");
        }
        catch (JsonException exception)
        {
            throw new ConfigurationException(
                $"MagicEF configuration is not valid JSON: {exception.Message}", exception);
        }

        Validate(configuration);
        var configDirectory = Path.GetDirectoryName(fullConfigPath)!;
        var projectPath = Path.GetFullPath(configuration.Project, configDirectory);
        if (!File.Exists(projectPath))
        {
            throw new ConfigurationException($"Configured project was not found: {projectPath}");
        }

        return new LoadedConfiguration(
            configuration,
            fullConfigPath,
            projectPath,
            Path.GetDirectoryName(projectPath)!);
    }

    public void Save(string configPath, MagicEfConfiguration configuration, bool overwrite)
    {
        Validate(configuration);
        var fullPath = Path.GetFullPath(configPath);
        if (File.Exists(fullPath) && !overwrite)
        {
            throw new ConfigurationException(
                $"Configuration already exists: {fullPath}. Use --force-config to replace it.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var content = JsonSerializer.Serialize(configuration, JsonOptions) + Environment.NewLine;
        var temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporaryPath, content);
        File.Move(temporaryPath, fullPath, true);
    }

    public static void Validate(MagicEfConfiguration configuration)
    {
        if (configuration.SchemaVersion != 1)
        {
            throw new ConfigurationException(
                $"Unsupported MagicEF schemaVersion '{configuration.SchemaVersion}'. Expected 1.");
        }

        if (string.IsNullOrWhiteSpace(configuration.Project))
        {
            throw new ConfigurationException("The 'project' setting is required.");
        }

        if (string.IsNullOrWhiteSpace(configuration.Context))
        {
            throw new ConfigurationException("The 'context' setting is required.");
        }

        ValidateRelativePath(configuration.Entities.Path, "entities.path");
        ValidateArtifact(configuration.Protocol.RepositoryInterface, "protocol.repositoryInterface");
        ValidateArtifact(configuration.Protocol.Repository, "protocol.repository");
        ValidateArtifact(configuration.Protocol.Extensions, "protocol.extensions");
        ValidateArtifact(configuration.Protocol.Metadata, "protocol.metadata");
        ValidateRelativePath(configuration.Generation.GeneratedPath, "generation.generatedPath");
    }

    private static void ValidateArtifact(ArtifactSettings artifact, string name)
    {
        if (artifact.Enabled)
        {
            ValidateRelativePath(artifact.Path, name + ".path");
        }
    }

    private static void ValidateRelativePath(string path, string name)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path))
        {
            throw new ConfigurationException($"'{name}' must be a non-empty relative path.");
        }

        var segments = path.Replace('\\', '/').Split('/');
        if (segments.Any(static segment => segment is ".." or "."))
        {
            throw new ConfigurationException($"'{name}' cannot contain '.' or '..' segments.");
        }
    }
}
