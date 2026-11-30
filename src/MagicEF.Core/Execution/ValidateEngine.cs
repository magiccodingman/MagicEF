using MagicEF.Core.Configuration;
using MagicEF.Core.Diagnostics;
using MagicEF.Core.Metadata;
using MagicEF.Core.Protocol;

namespace MagicEF.Core.Execution;

public sealed class ValidateEngine
{
    private readonly EfCoreModelProvider _modelProvider;
    private readonly ProtocolValidator _validator;

    public ValidateEngine(EfCoreModelProvider? modelProvider = null, ProtocolValidator? validator = null)
    {
        _modelProvider = modelProvider ?? new EfCoreModelProvider();
        _validator = validator ?? new ProtocolValidator();
    }

    public async Task<ValidationResult> RunAsync(
        LoadedConfiguration loaded,
        bool warningsAsErrors,
        bool build = true,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _modelProvider.InspectAsync(loaded, build, cancellationToken).ConfigureAwait(false);
        var entities = SyncEngine.SelectEntities(snapshot.Entities, null).ToArray();
        var diagnostics = (await _validator.ValidateAsync(
            loaded, snapshot, entities, cancellationToken).ConfigureAwait(false)).ToArray();
        var success = warningsAsErrors
            ? diagnostics.Length == 0
            : diagnostics.All(static diagnostic => diagnostic.Severity != MagicEfDiagnosticSeverity.Error);
        return new ValidationResult(
            1,
            "validate",
            success,
            loaded.ProjectPath,
            snapshot.ContextTypeName,
            diagnostics);
    }
}
