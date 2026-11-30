using MagicEF.Core.Configuration;
using MagicEF.Core.Diagnostics;
using MagicEF.Core.Metadata;
using MagicEF.Core.Workspaces;
using Microsoft.CodeAnalysis;

namespace MagicEF.Core.Protocol;

public sealed class ProtocolValidator
{
    private readonly RoslynWorkspaceLoader _workspaceLoader;

    public ProtocolValidator(RoslynWorkspaceLoader? workspaceLoader = null)
        => _workspaceLoader = workspaceLoader ?? new RoslynWorkspaceLoader();

    public async Task<IReadOnlyList<MagicEfDiagnostic>> ValidateAsync(
        LoadedConfiguration loaded,
        ModelSnapshot snapshot,
        IReadOnlyList<EntityDescriptor> entities,
        CancellationToken cancellationToken = default)
    {
        using var workspace = await _workspaceLoader.LoadAsync(
            loaded.ProjectPath, cancellationToken).ConfigureAwait(false);
        var diagnostics = new List<MagicEfDiagnostic>();
        foreach (var entity in entities)
        {
            ValidateEntity(loaded, workspace.Compilation, entity, diagnostics);
        }

        return diagnostics;
    }

    private static void ValidateEntity(
        LoadedConfiguration loaded,
        Compilation compilation,
        EntityDescriptor entity,
        List<MagicEfDiagnostic> diagnostics)
    {
        var configuration = loaded.Value;
        var interfaceNamespace = configuration.Protocol.RepositoryInterface.Namespace
            ?? entity.Namespace + ".Repositories.Interfaces";
        var repositoryNamespace = configuration.Protocol.Repository.Namespace
            ?? entity.Namespace + ".Repositories";
        var metadataNamespace = configuration.Protocol.Metadata.Namespace
            ?? entity.Namespace + ".Metadata";
        var interfaceType = compilation.GetTypeByMetadataName(interfaceNamespace + ".I" + entity.Name + "Repository");
        var repositoryType = compilation.GetTypeByMetadataName(repositoryNamespace + "." + entity.Name + "Repository");

        if (configuration.Protocol.RepositoryInterface.Enabled && interfaceType is null)
        {
            diagnostics.Add(Error(
                DiagnosticCatalog.MissingInterface,
                $"Persistent entity '{entity.Name}' is missing I{entity.Name}Repository. Run `magicef sync`.",
                entity));
        }

        if (configuration.Protocol.Repository.Enabled && repositoryType is null)
        {
            diagnostics.Add(Error(
                DiagnosticCatalog.MissingRepository,
                $"Persistent entity '{entity.Name}' is missing {entity.Name}Repository. Run `magicef sync`.",
                entity));
        }

        if (repositoryType is not null && interfaceType is not null
            && !repositoryType.AllInterfaces.Any(@interface =>
                SymbolEqualityComparer.Default.Equals(@interface, interfaceType)))
        {
            diagnostics.Add(Error(
                DiagnosticCatalog.RepositoryInterfaceMismatch,
                $"{entity.Name}Repository does not implement I{entity.Name}Repository.",
                entity));
        }

        if (repositoryType is not null && configuration.Protocol.Repository.Enabled)
        {
            var expectedBaseName = configuration.Protocol.Repository.BaseType
                .Replace("<{Entity}>", string.Empty, StringComparison.Ordinal)
                .Replace("{Entity}", string.Empty, StringComparison.Ordinal);
            var actualBaseName = repositoryType.BaseType?.OriginalDefinition.ToDisplayString();
            var validReadOnlyBase = (entity.IsReadOnly || entity.IsKeyless)
                && actualBaseName == "MagicEF.Protocol.ReadOnlyRepositoryBase<TEntity>";
            if (!validReadOnlyBase
                && (actualBaseName is null
                    || !actualBaseName.StartsWith(expectedBaseName + "<", StringComparison.Ordinal)))
            {
                diagnostics.Add(Error(
                    DiagnosticCatalog.RepositoryBaseMismatch,
                    $"{entity.Name}Repository does not inherit the configured repository base '{configuration.Protocol.Repository.BaseType}'.",
                    entity));
            }
        }

        if (configuration.Protocol.StronglyTypedGetById && entity.PrimaryKey is not null)
        {
            ValidateKeyMethods(interfaceType, entity, diagnostics);
            ValidateKeyMethods(repositoryType, entity, diagnostics);
        }

        if (configuration.Protocol.Extensions.Enabled)
        {
            if (!entity.IsPartial)
            {
                diagnostics.Add(Error(
                    DiagnosticCatalog.EntityMustBePartial,
                    $"Entity '{entity.Name}' must be partial while extension scaffolding is enabled. Run `magicef sync --apply-safe-fixes`.",
                    entity));
            }
            else
            {
                var extensionPath = Path.Combine(
                    loaded.ProjectDirectory,
                    configuration.Protocol.Extensions.Path,
                    entity.Name + ".Extensions.cs");
                if (!File.Exists(extensionPath))
                {
                    diagnostics.Add(Error(
                        DiagnosticCatalog.MissingExtension,
                        $"Entity '{entity.Name}' is missing its extension partial. Run `magicef sync`.",
                        entity,
                        extensionPath));
                }
            }
        }

        if (configuration.Protocol.Metadata.Enabled
            && compilation.GetTypeByMetadataName(metadataNamespace + "." + entity.Name + "Metadata") is null)
        {
            diagnostics.Add(new MagicEfDiagnostic(
                DiagnosticCatalog.MissingMetadata,
                MagicEfDiagnosticSeverity.Error,
                $"Entity '{entity.Name}' is missing {entity.Name}Metadata. Run `magicef sync`.",
                entity.Name));
        }
    }

    private static void ValidateKeyMethods(
        INamedTypeSymbol? type,
        EntityDescriptor entity,
        List<MagicEfDiagnostic> diagnostics)
    {
        if (type is null)
        {
            return;
        }

        var key = entity.PrimaryKey!;
        var sync = type.GetMembers("GetById").OfType<IMethodSymbol>().Any(method =>
            ParametersMatch(method.Parameters, key.Properties));
        var async = type.GetMembers("GetByIdAsync").OfType<IMethodSymbol>().Any(method =>
            method.Parameters.Length == key.Properties.Count + 1
            && ParametersMatch(method.Parameters.Take(key.Properties.Count).ToArray(), key.Properties)
            && method.Parameters[^1].Type.ToDisplayString() == "System.Threading.CancellationToken");
        if (!sync || !async)
        {
            diagnostics.Add(Error(
                DiagnosticCatalog.KeySignatureMismatch,
                $"{type.Name} does not expose strongly typed GetById/GetByIdAsync methods matching the EF primary key for '{entity.Name}'.",
                entity));
        }
    }

    private static bool ParametersMatch(
        IReadOnlyList<IParameterSymbol> parameters,
        IReadOnlyList<PropertyDescriptor> keyProperties)
    {
        if (parameters.Count != keyProperties.Count)
        {
            return false;
        }

        for (var index = 0; index < parameters.Count; index++)
        {
            var actual = NormalizeType(parameters[index].Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
            var expected = NormalizeType(keyProperties[index].ClrTypeName);
            if (actual != expected)
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeType(string name)
        => name.Replace("global::", string.Empty, StringComparison.Ordinal)
            .Replace("System.Boolean", "bool", StringComparison.Ordinal)
            .Replace("System.Byte", "byte", StringComparison.Ordinal)
            .Replace("System.Int16", "short", StringComparison.Ordinal)
            .Replace("System.Int32", "int", StringComparison.Ordinal)
            .Replace("System.Int64", "long", StringComparison.Ordinal)
            .Replace("System.Single", "float", StringComparison.Ordinal)
            .Replace("System.Double", "double", StringComparison.Ordinal)
            .Replace("System.Decimal", "decimal", StringComparison.Ordinal)
            .Replace("System.Char", "char", StringComparison.Ordinal)
            .Replace("System.String", "string", StringComparison.Ordinal);

    private static MagicEfDiagnostic Error(
        string id,
        string message,
        EntityDescriptor entity,
        string? path = null)
        => new(id, MagicEfDiagnosticSeverity.Error, message, entity.Name, path);
}

