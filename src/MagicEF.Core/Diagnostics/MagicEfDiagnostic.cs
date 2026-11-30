namespace MagicEF.Core.Diagnostics;

public enum MagicEfDiagnosticSeverity
{
    Info,
    Warning,
    Error
}

public sealed record MagicEfDiagnostic(
    string Id,
    MagicEfDiagnosticSeverity Severity,
    string Message,
    string? Entity = null,
    string? Path = null);

public static class DiagnosticCatalog
{
    public const string MissingRepository = "MGEF0001";
    public const string MissingInterface = "MGEF0002";
    public const string EntityMustBePartial = "MGEF0003";
    public const string MissingExtension = "MGEF0004";
    public const string MissingMetadata = "MGEF0005";
    public const string RepositoryBaseMismatch = "MGEF0006";
    public const string RepositoryInterfaceMismatch = "MGEF0007";
    public const string KeySignatureMismatch = "MGEF0008";
    public const string InvalidEntityProtocol = "MGEF0010";
    public const string ExistingConflict = "MGEF0102";
    public const string DirectContextAccess = "MGEF1001";
    public const string ConfigurationFailure = "MGEF9000";
}

