namespace MagicEF.Core.Metadata;

public sealed record PropertyDescriptor(
    string Name,
    string ClrTypeName,
    bool IsNullable,
    bool IsShadowProperty = false);

public sealed record PrimaryKeyDescriptor(IReadOnlyList<PropertyDescriptor> Properties);

public sealed record EntityDescriptor(
    string ClrTypeName,
    string Name,
    string Namespace,
    string? SourceLocation,
    bool IsPartial,
    bool IsOwned,
    bool IsKeyless,
    bool IsImplicitJoinEntity,
    PrimaryKeyDescriptor? PrimaryKey,
    IReadOnlyList<PropertyDescriptor> ScalarProperties,
    IReadOnlyList<string> NavigationProperties,
    string? TableName,
    string? Schema,
    bool IsReadOnly = false);

public sealed record ModelSnapshot(
    string ProjectPath,
    string TargetFramework,
    string ContextTypeName,
    IReadOnlyList<string> ContextCandidates,
    IReadOnlyList<EntityDescriptor> Entities,
    IReadOnlyList<string> WorkspaceDiagnostics,
    string? AssemblyPath,
    string? EfCoreVersion);

