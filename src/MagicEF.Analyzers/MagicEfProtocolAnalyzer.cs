using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MagicEF.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MagicEfProtocolAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        MagicEfDiagnostics.MissingRepository,
        MagicEfDiagnostics.MissingInterface,
        MagicEfDiagnostics.MustBePartial,
        MagicEfDiagnostics.MissingExtension,
        MagicEfDiagnostics.MissingMetadata,
        MagicEfDiagnostics.BaseMismatch,
        MagicEfDiagnostics.InterfaceMismatch,
        MagicEfDiagnostics.DirectContextAccess,
        MagicEfDiagnostics.DirectSaveChanges);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            var dbContext = startContext.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbContext");
            var dbSet = startContext.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbSet`1");
            if (dbContext is null || dbSet is null)
            {
                return;
            }

            var settings = AnalyzerSettings.Read(
                startContext.Options.AnalyzerConfigOptionsProvider,
                startContext.Options.AdditionalFiles,
                startContext.CancellationToken);
            startContext.RegisterCompilationEndAction(endContext =>
                AnalyzeProtocol(endContext, dbContext, dbSet, settings));
            if (settings.DirectAccessEnabled)
            {
                startContext.RegisterOperationAction(
                    operationContext => AnalyzePropertyAccess(operationContext, dbContext, dbSet, settings),
                    OperationKind.PropertyReference);
                startContext.RegisterOperationAction(
                    operationContext => AnalyzeInvocation(operationContext, dbContext, settings),
                    OperationKind.Invocation);
            }
        });
    }

    private static void AnalyzeProtocol(
        CompilationAnalysisContext context,
        INamedTypeSymbol dbContext,
        INamedTypeSymbol dbSet,
        AnalyzerSettings settings)
    {
        var allTypes = EnumerateTypes(context.Compilation.Assembly.GlobalNamespace).ToArray();
        var entities = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var contextType in allTypes.Where(type => InheritsFrom(type, dbContext)))
        {
            foreach (var property in contextType.GetMembers().OfType<IPropertySymbol>())
            {
                if (property.Type is INamedTypeSymbol named
                    && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, dbSet)
                    && named.TypeArguments[0] is INamedTypeSymbol entity)
                {
                    entities.Add(entity);
                }
            }
        }

        foreach (var entity in entities.Where(entity => entity.Locations.Any(location => location.IsInSource)))
        {
            if (entity.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == "MagicEF.Protocol.MagicEfIgnoreAttribute"))
            {
                continue;
            }

            var location = entity.Locations.First(location => location.IsInSource);
            var repository = allTypes.FirstOrDefault(type => type.Name == entity.Name + "Repository");
            var repositoryInterface = allTypes.FirstOrDefault(type => type.Name == "I" + entity.Name + "Repository");
            if (repository is null)
            {
                context.ReportDiagnostic(Diagnostic.Create(MagicEfDiagnostics.MissingRepository, location, entity.Name));
            }

            if (repositoryInterface is null)
            {
                context.ReportDiagnostic(Diagnostic.Create(MagicEfDiagnostics.MissingInterface, location, entity.Name));
            }

            if (settings.ExtensionsEnabled)
            {
                var allPartial = entity.DeclaringSyntaxReferences.All(reference =>
                {
                    var syntax = reference.GetSyntax(context.CancellationToken);
                    return syntax.ChildTokens().Any(token => token.ValueText == "partial");
                });
                if (!allPartial)
                {
                    context.ReportDiagnostic(Diagnostic.Create(MagicEfDiagnostics.MustBePartial, location, entity.Name));
                }
                else if (!entity.DeclaringSyntaxReferences.Any(reference =>
                    reference.SyntaxTree.FilePath.EndsWith(".Extensions.cs", StringComparison.OrdinalIgnoreCase)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(MagicEfDiagnostics.MissingExtension, location, entity.Name));
                }
            }

            if (settings.MetadataEnabled && !allTypes.Any(type => type.Name == entity.Name + "Metadata"))
            {
                context.ReportDiagnostic(Diagnostic.Create(MagicEfDiagnostics.MissingMetadata, location, entity.Name));
            }

            if (repository is not null)
            {
                var baseName = repository.BaseType?.OriginalDefinition.ToDisplayString() ?? string.Empty;
                if (baseName.IndexOf("RepositoryBase<", StringComparison.Ordinal) < 0)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MagicEfDiagnostics.BaseMismatch,
                        repository.Locations.FirstOrDefault() ?? location,
                        repository.Name));
                }

                if (repositoryInterface is not null && !repository.AllInterfaces.Any(@interface =>
                    SymbolEqualityComparer.Default.Equals(@interface, repositoryInterface)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MagicEfDiagnostics.InterfaceMismatch,
                        repository.Locations.FirstOrDefault() ?? location,
                        repository.Name,
                        entity.Name));
                }
            }
        }
    }

    private static void AnalyzePropertyAccess(
        OperationAnalysisContext context,
        INamedTypeSymbol dbContext,
        INamedTypeSymbol dbSet,
        AnalyzerSettings settings)
    {
        var property = (IPropertyReferenceOperation)context.Operation;
        if (property.Instance?.Type is not INamedTypeSymbol instanceType
            || !InheritsFromOrEquals(instanceType, dbContext)
            || property.Type is not INamedTypeSymbol propertyType
            || !SymbolEqualityComparer.Default.Equals(propertyType.OriginalDefinition, dbSet)
            || IsAllowed(context.ContainingSymbol, dbContext, settings))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            MagicEfDiagnostics.DirectContextAccessWithSeverity(settings.DirectAccessSeverity),
            property.Syntax.GetLocation()));
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        INamedTypeSymbol dbContext,
        AnalyzerSettings settings)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.Instance?.Type is not INamedTypeSymbol instanceType
            || !InheritsFromOrEquals(instanceType, dbContext)
            || IsAllowed(context.ContainingSymbol, dbContext, settings))
        {
            return;
        }

        if (invocation.TargetMethod.Name == "Set")
        {
            context.ReportDiagnostic(Diagnostic.Create(
                MagicEfDiagnostics.DirectContextAccessWithSeverity(settings.DirectAccessSeverity),
                invocation.Syntax.GetLocation()));
        }
        else if (invocation.TargetMethod.Name is "SaveChanges" or "SaveChangesAsync")
        {
            context.ReportDiagnostic(Diagnostic.Create(
                MagicEfDiagnostics.DirectSaveChangesWithSeverity(settings.DirectAccessSeverity),
                invocation.Syntax.GetLocation()));
        }
    }

    private static bool IsAllowed(ISymbol containingSymbol, INamedTypeSymbol dbContext, AnalyzerSettings settings)
    {
        var type = containingSymbol.ContainingType;
        if (type is not null && InheritsFromOrEquals(type, dbContext))
        {
            return true;
        }

        var namespaceName = containingSymbol.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return settings.AllowedNamespaces.Any(allowed =>
            namespaceName == allowed || namespaceName.StartsWith(allowed + ".", StringComparison.Ordinal));
    }

    private static bool InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol expectedBase)
        => type.BaseType is not null && InheritsFromOrEquals(type.BaseType, expectedBase);

    private static bool InheritsFromOrEquals(INamedTypeSymbol type, INamedTypeSymbol expectedBase)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, expectedBase))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateTypes(INamespaceSymbol namespaceSymbol)
    {
        foreach (var type in namespaceSymbol.GetTypeMembers())
        {
            yield return type;
            foreach (var nested in EnumerateNestedTypes(type))
            {
                yield return nested;
            }
        }

        foreach (var child in namespaceSymbol.GetNamespaceMembers())
        {
            foreach (var type in EnumerateTypes(child))
            {
                yield return type;
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateNestedTypes(INamedTypeSymbol type)
    {
        foreach (var nested in type.GetTypeMembers())
        {
            yield return nested;
            foreach (var child in EnumerateNestedTypes(nested))
            {
                yield return child;
            }
        }
    }

    private sealed class AnalyzerSettings
    {
        private AnalyzerSettings(
            bool extensionsEnabled,
            bool metadataEnabled,
            bool directAccessEnabled,
            DiagnosticSeverity directAccessSeverity,
            string[] allowedNamespaces)
        {
            ExtensionsEnabled = extensionsEnabled;
            MetadataEnabled = metadataEnabled;
            DirectAccessEnabled = directAccessEnabled;
            DirectAccessSeverity = directAccessSeverity;
            AllowedNamespaces = allowedNamespaces;
        }

        public bool ExtensionsEnabled { get; }
        public bool MetadataEnabled { get; }
        public bool DirectAccessEnabled { get; }
        public DiagnosticSeverity DirectAccessSeverity { get; }
        public string[] AllowedNamespaces { get; }

        public static AnalyzerSettings Read(
            AnalyzerConfigOptionsProvider provider,
            ImmutableArray<AdditionalText> additionalFiles,
            System.Threading.CancellationToken cancellationToken)
        {
            var options = provider.GlobalOptions;
            var config = additionalFiles.FirstOrDefault(file =>
                string.Equals(System.IO.Path.GetFileName(file.Path), "magicef.json", StringComparison.OrdinalIgnoreCase));
            var configText = config?.GetText(cancellationToken)?.ToString();
            var extensionsEnabled = JsonSettingsReader.ReadNestedBoolean(configText, "extensions", "enabled") ?? true;
            var metadataEnabled = JsonSettingsReader.ReadNestedBoolean(configText, "metadata", "enabled") ?? true;
            var directEnabled = JsonSettingsReader.ReadNestedBoolean(configText, "directDbContextAccess", "enabled") ?? true;
            var directSeverity = ParseSeverity(JsonSettingsReader.ReadNestedString(
                configText, "directDbContextAccess", "severity"));
            var allowed = JsonSettingsReader.ReadNestedStringArray(
                configText, "directDbContextAccess", "allowedNamespaces");
            return new AnalyzerSettings(
                ReadBool(options, "magicef_extensions_enabled", extensionsEnabled),
                ReadBool(options, "magicef_metadata_enabled", metadataEnabled),
                ReadBool(options, "magicef_direct_dbcontext_access", directEnabled),
                directSeverity,
                (ReadString(options, "magicef_allowed_namespaces") ?? string.Join(";", allowed))
                    .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(value => value.Trim())
                    .Where(value => value.Length > 0)
                    .ToArray());
        }

        private static bool ReadBool(AnalyzerConfigOptions options, string key, bool fallback)
            => options.TryGetValue(key, out var value) && bool.TryParse(value, out var result) ? result : fallback;

        private static string? ReadString(AnalyzerConfigOptions options, string key)
            => options.TryGetValue(key, out var value) ? value : null;

        private static DiagnosticSeverity ParseSeverity(string? value)
            => string.Equals(value, "info", StringComparison.OrdinalIgnoreCase)
                ? DiagnosticSeverity.Info
                : string.Equals(value, "warning", StringComparison.OrdinalIgnoreCase)
                    ? DiagnosticSeverity.Warning
                    : DiagnosticSeverity.Error;
    }
}

internal static class JsonSettingsReader
{
    public static string? ReadNestedString(string? json, string section, string property)
    {
        var range = FindObject(json, section);
        if (range is null)
        {
            return null;
        }

        var valueStart = FindValue(json!, property, range.Value.Start, range.Value.End);
        if (valueStart < 0 || json![valueStart] != '"')
        {
            return null;
        }

        return ReadString(json, ref valueStart);
    }

    public static bool? ReadNestedBoolean(string? json, string section, string property)
    {
        var range = FindObject(json, section);
        if (range is null)
        {
            return null;
        }

        var valueStart = FindValue(json!, property, range.Value.Start, range.Value.End);
        if (valueStart < 0)
        {
            return null;
        }

        if (Matches(json!, valueStart, "true"))
        {
            return true;
        }

        return Matches(json!, valueStart, "false") ? false : null;
    }

    public static string[] ReadNestedStringArray(string? json, string section, string property)
    {
        var range = FindObject(json, section);
        if (range is null)
        {
            return Array.Empty<string>();
        }

        var valueStart = FindValue(json!, property, range.Value.Start, range.Value.End);
        if (valueStart < 0 || json![valueStart] != '[')
        {
            return Array.Empty<string>();
        }

        var values = new List<string>();
        for (var index = valueStart + 1; index < range.Value.End; index++)
        {
            SkipWhitespace(json!, ref index);
            if (index >= range.Value.End || json![index] == ']')
            {
                break;
            }

            if (json[index] == '"')
            {
                values.Add(ReadString(json, ref index));
            }
        }

        return values.ToArray();
    }

    private static (int Start, int End)? FindObject(string? json, string property)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        var valueStart = FindValue(json!, property, 0, json!.Length);
        if (valueStart < 0 || json[valueStart] != '{')
        {
            return null;
        }

        var depth = 0;
        var inString = false;
        var escaped = false;
        for (var index = valueStart; index < json.Length; index++)
        {
            var character = json[index];
            if (inString)
            {
                if (escaped) { escaped = false; }
                else if (character == '\\') { escaped = true; }
                else if (character == '"') { inString = false; }
                continue;
            }

            if (character == '"') { inString = true; }
            else if (character == '{') { depth++; }
            else if (character == '}' && --depth == 0) { return (valueStart, index); }
        }

        return null;
    }

    private static int FindValue(string json, string property, int start, int end)
    {
        for (var index = start; index < end; index++)
        {
            if (json[index] != '"')
            {
                continue;
            }

            var value = ReadString(json, ref index);
            if (!string.Equals(value, property, StringComparison.Ordinal))
            {
                continue;
            }

            index++;
            SkipWhitespace(json, ref index);
            if (index >= end || json[index] != ':')
            {
                continue;
            }

            index++;
            SkipWhitespace(json, ref index);
            return index < end ? index : -1;
        }

        return -1;
    }

    private static string ReadString(string json, ref int index)
    {
        var builder = new System.Text.StringBuilder();
        for (index++; index < json.Length; index++)
        {
            var character = json[index];
            if (character == '"')
            {
                return builder.ToString();
            }

            if (character == '\\' && index + 1 < json.Length)
            {
                character = json[++index];
                builder.Append(character == 'n' ? '\n' : character == 'r' ? '\r' : character == 't' ? '\t' : character);
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static void SkipWhitespace(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }

    private static bool Matches(string value, int start, string expected)
        => start + expected.Length <= value.Length
            && string.Compare(value, start, expected, 0, expected.Length, StringComparison.Ordinal) == 0;
}
