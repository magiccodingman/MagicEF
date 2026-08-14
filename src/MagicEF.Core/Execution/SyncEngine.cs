using MagicEF.Core.Configuration;
using MagicEF.Core.Diagnostics;
using MagicEF.Core.Files;
using MagicEF.Core.Generation;
using MagicEF.Core.Metadata;
using MagicEF.Core.Protocol;

namespace MagicEF.Core.Execution;

public sealed class SyncEngine
{
    private readonly EfCoreModelProvider _modelProvider;
    private readonly CodeRenderer _renderer;
    private readonly SafeFileWriter _fileWriter;
    private readonly PartialClassFixer _partialClassFixer;
    private readonly ProtocolValidator _validator;

    public SyncEngine(
        EfCoreModelProvider? modelProvider = null,
        CodeRenderer? renderer = null,
        SafeFileWriter? fileWriter = null,
        PartialClassFixer? partialClassFixer = null,
        ProtocolValidator? validator = null)
    {
        _modelProvider = modelProvider ?? new EfCoreModelProvider();
        _renderer = renderer ?? new CodeRenderer();
        _fileWriter = fileWriter ?? new SafeFileWriter();
        _partialClassFixer = partialClassFixer ?? new PartialClassFixer();
        _validator = validator ?? new ProtocolValidator();
    }

    public async Task<SyncResult> RunAsync(
        LoadedConfiguration loaded,
        bool dryRun,
        bool applySafeFixes,
        bool build,
        IReadOnlyCollection<string>? entityFilter = null,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _modelProvider.InspectAsync(loaded, build, cancellationToken).ConfigureAwait(false);
        var entities = SelectEntities(snapshot.Entities, entityFilter).ToArray();
        var diagnostics = new List<MagicEfDiagnostic>();
        var safeFixes = new List<string>();

        if (loaded.Value.Protocol.Extensions.Enabled)
        {
            for (var index = 0; index < entities.Length; index++)
            {
                if (entities[index].IsPartial)
                {
                    continue;
                }

                if (applySafeFixes && !dryRun && _partialClassFixer.Apply(entities[index]))
                {
                    safeFixes.Add($"Added partial modifier to {entities[index].SourceLocation}");
                    entities[index] = entities[index] with { IsPartial = true };
                }
                else
                {
                    diagnostics.Add(new MagicEfDiagnostic(
                        DiagnosticCatalog.EntityMustBePartial,
                        MagicEfDiagnosticSeverity.Error,
                        $"Entity '{entities[index].Name}' must be partial. Run `magicef sync --apply-safe-fixes`.",
                        entities[index].Name,
                        entities[index].SourceLocation));
                }
            }
        }

        var artifacts = entities
            .SelectMany(entity => _renderer.RenderEntity(loaded, snapshot, entity))
            .ToList();
        if (loaded.Value.Protocol.GeneratedRegistration
            && loaded.Value.Protocol.Repository.Enabled
            && loaded.Value.Protocol.RepositoryInterface.Enabled)
        {
            artifacts.Add(_renderer.RenderRegistration(loaded, snapshot, entities));
        }

        var plan = _fileWriter.Plan(loaded.ProjectDirectory, artifacts);
        diagnostics.AddRange(plan.Conflicts.Select(artifact => new MagicEfDiagnostic(
            DiagnosticCatalog.ExistingConflict,
            MagicEfDiagnosticSeverity.Error,
            $"Existing file conflicts with the MagicEF-owned generated artifact '{artifact.Path}'. No file was modified.",
            artifact.Entity,
            artifact.Path)));

        var applied = !dryRun && plan.Conflicts.Count == 0;
        if (applied)
        {
            _fileWriter.Apply(loaded.ProjectDirectory, plan);
        }

        var refreshed = snapshot with
        {
            Entities = snapshot.Entities.Select(entity =>
                entities.FirstOrDefault(selected => selected.ClrTypeName == entity.ClrTypeName) ?? entity).ToArray()
        };
        var validationDiagnostics = await _validator.ValidateAsync(
            loaded, refreshed, entities, cancellationToken).ConfigureAwait(false);
        diagnostics.AddRange(dryRun
            ? validationDiagnostics.Where(diagnostic => !IsPlannedCreation(diagnostic, plan.Create))
            : validationDiagnostics);
        diagnostics = diagnostics.Distinct().ToList();

        return new SyncResult(
            1,
            "sync",
            diagnostics.All(static diagnostic => diagnostic.Severity != MagicEfDiagnosticSeverity.Error),
            loaded.ProjectPath,
            snapshot.ContextTypeName,
            entities.Length,
            plan,
            safeFixes,
            diagnostics);
    }

    internal static IEnumerable<EntityDescriptor> SelectEntities(
        IEnumerable<EntityDescriptor> entities,
        IReadOnlyCollection<string>? filter)
    {
        var selected = entities.Where(static entity =>
            !entity.IsOwned
            && !entity.IsImplicitJoinEntity
            && (!entity.IsKeyless || entity.IsReadOnly));
        if (filter is { Count: > 0 })
        {
            selected = selected.Where(entity => filter.Any(name =>
                string.Equals(name, entity.Name, StringComparison.Ordinal)
                || string.Equals(name, entity.ClrTypeName, StringComparison.Ordinal)));
        }

        return selected.OrderBy(static entity => entity.ClrTypeName, StringComparer.Ordinal);
    }

    private static bool IsPlannedCreation(
        MagicEfDiagnostic diagnostic,
        IReadOnlyList<ProtocolArtifact> create)
    {
        var kind = diagnostic.Id switch
        {
            DiagnosticCatalog.MissingRepository => ProtocolArtifactKind.Repository,
            DiagnosticCatalog.MissingInterface => ProtocolArtifactKind.RepositoryInterface,
            DiagnosticCatalog.MissingExtension => ProtocolArtifactKind.Extension,
            DiagnosticCatalog.MissingMetadata => ProtocolArtifactKind.Metadata,
            _ => (ProtocolArtifactKind?)null
        };
        return kind is not null && create.Any(artifact =>
            artifact.Kind == kind
            && string.Equals(artifact.Entity, diagnostic.Entity, StringComparison.Ordinal));
    }
}
