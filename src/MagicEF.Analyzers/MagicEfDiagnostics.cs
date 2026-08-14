using Microsoft.CodeAnalysis;

namespace MagicEF.Analyzers;

internal static class MagicEfDiagnostics
{
    private const string Category = "MagicEF.Protocol";
    private const string HelpBase = "https://github.com/magiccodingman/MagicEF/blob/main/docs/analyzers.md#";

    public static readonly DiagnosticDescriptor MissingRepository = Create(
        "MGEF0001", "Repository is missing",
        "Persistent entity '{0}' is missing its repository. Run `magicef sync`", DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MissingInterface = Create(
        "MGEF0002", "Repository interface is missing",
        "Persistent entity '{0}' is missing its repository interface. Run `magicef sync`", DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MustBePartial = Create(
        "MGEF0003", "Entity must be partial",
        "Entity '{0}' must be partial while extension scaffolding is enabled", DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MissingExtension = Create(
        "MGEF0004", "Extension partial is missing",
        "Entity '{0}' is missing its extension partial. Run `magicef sync`", DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MissingMetadata = Create(
        "MGEF0005", "Metadata class is missing",
        "Entity '{0}' is missing its metadata class. Run `magicef sync`", DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor BaseMismatch = Create(
        "MGEF0006", "Repository base does not match",
        "Repository '{0}' does not inherit a MagicEF repository base", DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor InterfaceMismatch = Create(
        "MGEF0007", "Repository interface does not match",
        "Repository '{0}' does not implement I{1}Repository", DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor DirectContextAccess = Create(
        "MGEF1001", "Direct DbContext access bypasses the repository protocol",
        "Direct DbContext entity access bypasses the MagicEF repository protocol; use a repository or configure an allowed scope",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor DirectSaveChanges = Create(
        "MGEF1002", "Direct SaveChanges bypasses the data session",
        "Direct DbContext SaveChanges access bypasses the MagicEF data session; use IDataSession or configure an allowed scope",
        DiagnosticSeverity.Error);

    public static DiagnosticDescriptor DirectContextAccessWithSeverity(DiagnosticSeverity severity)
        => severity == DiagnosticSeverity.Error
            ? DirectContextAccess
            : Create(
                "MGEF1001",
                "Direct DbContext access bypasses the repository protocol",
                "Direct DbContext entity access bypasses the MagicEF repository protocol; use a repository or configure an allowed scope",
                severity);

    public static DiagnosticDescriptor DirectSaveChangesWithSeverity(DiagnosticSeverity severity)
        => severity == DiagnosticSeverity.Error
            ? DirectSaveChanges
            : Create(
                "MGEF1002",
                "Direct SaveChanges bypasses the data session",
                "Direct DbContext SaveChanges access bypasses the MagicEF data session; use IDataSession or configure an allowed scope",
                severity);

    private static DiagnosticDescriptor Create(
        string id,
        string title,
        string message,
        DiagnosticSeverity severity)
        => new DiagnosticDescriptor(id, title, message, Category, severity, true, helpLinkUri: HelpBase + id.ToLowerInvariant());
}
