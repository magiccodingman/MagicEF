using MagicEF.Core.Configuration;
using MagicEF.Core.Metadata;

namespace MagicEF.Core.Execution;

public sealed class InitEngine
{
    private readonly ConfigurationLoader _configurationLoader;
    private readonly EfCoreModelProvider _modelProvider;

    public InitEngine(
        ConfigurationLoader? configurationLoader = null,
        EfCoreModelProvider? modelProvider = null)
    {
        _configurationLoader = configurationLoader ?? new ConfigurationLoader();
        _modelProvider = modelProvider ?? new EfCoreModelProvider();
    }

    public async Task<InitResult> RunAsync(
        string projectPath,
        string? context,
        string? configPath,
        bool forceConfig,
        IReadOnlyDictionary<string, string?> pathOverrides,
        CancellationToken cancellationToken = default)
    {
        var fullProjectPath = Path.GetFullPath(projectPath);
        var candidates = await _modelProvider.DiscoverContextsAsync(
            fullProjectPath, cancellationToken).ConfigureAwait(false);
        var selected = SelectContext(candidates, context);
        var projectDirectory = Path.GetDirectoryName(fullProjectPath)!;
        var outputPath = Path.GetFullPath(configPath ?? Path.Combine(projectDirectory, "magicef.json"));
        var rootNamespace = selected.Contains('.') ? selected[..selected.LastIndexOf('.')] : Path.GetFileNameWithoutExtension(fullProjectPath);
        var configuration = new MagicEfConfiguration
        {
            Project = Path.GetRelativePath(Path.GetDirectoryName(outputPath)!, fullProjectPath).Replace('\\', '/'),
            Context = selected,
            Entities = new EntitySettings
            {
                Namespace = rootNamespace + ".Entities",
                Path = GetOverride(pathOverrides, "entities", "Entities")
            },
            Protocol = new ProtocolSettings
            {
                RepositoryInterface = new ArtifactSettings(GetOverride(pathOverrides, "interfaces", "Repositories/Interfaces"))
                {
                    Namespace = rootNamespace + ".Repositories.Interfaces"
                },
                Repository = new RepositorySettings
                {
                    Path = GetOverride(pathOverrides, "repositories", "Repositories"),
                    Namespace = rootNamespace + ".Repositories"
                },
                Extensions = new ArtifactSettings(GetOverride(pathOverrides, "extensions", "Extensions"))
                {
                    Namespace = rootNamespace + ".Entities"
                },
                Metadata = new ArtifactSettings(GetOverride(pathOverrides, "metadata", "Metadata"))
                {
                    Namespace = rootNamespace + ".Metadata"
                }
            },
            Enforcement = new EnforcementSettings
            {
                DirectDbContextAccess = new DirectDbContextAccessSettings
                {
                    AllowedNamespaces =
                    [
                        rootNamespace + ".Repositories",
                        rootNamespace + ".Infrastructure"
                    ]
                }
            }
        };
        _configurationLoader.Save(outputPath, configuration, forceConfig);
        foreach (var path in new[]
                 {
                     configuration.Protocol.RepositoryInterface.Path,
                     configuration.Protocol.Repository.Path,
                     configuration.Protocol.Extensions.Path,
                     configuration.Protocol.Metadata.Path,
                     configuration.Generation.GeneratedPath
                 })
        {
            Directory.CreateDirectory(Path.Combine(projectDirectory, path));
        }

        return new InitResult(outputPath, fullProjectPath, selected, candidates);
    }

    private static string SelectContext(IReadOnlyList<string> candidates, string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            var matches = candidates.Where(candidate => candidate == requested
                || candidate.EndsWith("." + requested, StringComparison.Ordinal)).ToArray();
            return matches.Length == 1
                ? matches[0]
                : throw new InvalidOperationException(
                    $"DbContext '{requested}' did not resolve uniquely. Candidates: {string.Join(", ", candidates)}");
        }

        return candidates.Count == 1
            ? candidates[0]
            : throw new InvalidOperationException(
                $"Expected one DbContext but found {candidates.Count}. Supply --context. Candidates: {string.Join(", ", candidates)}");
    }

    private static string GetOverride(IReadOnlyDictionary<string, string?> values, string key, string fallback)
        => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;
}

