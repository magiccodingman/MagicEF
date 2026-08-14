using MagicEF.Core.Diagnostics;
using MagicEF.Core.Metadata;
using MagicEF.Core.Protocol;

namespace MagicEF.Core.Execution;

public sealed record SyncResult(
    int SchemaVersion,
    string Command,
    bool Success,
    string Project,
    string Context,
    int EntitiesDiscovered,
    SyncPlan Plan,
    IReadOnlyList<string> SafeFixes,
    IReadOnlyList<MagicEfDiagnostic> Diagnostics);

public sealed record ValidationResult(
    int SchemaVersion,
    string Command,
    bool Success,
    string Project,
    string Context,
    IReadOnlyList<MagicEfDiagnostic> Diagnostics);

public sealed record DoctorReport(
    int SchemaVersion,
    string Command,
    bool Success,
    string MagicEfVersion,
    string DotNetVersion,
    string ConfigPath,
    string ProjectPath,
    string? TargetFramework,
    string? EfCoreVersion,
    bool WorkspaceLoaded,
    IReadOnlyList<string> ContextCandidates,
    string? ConfiguredContext,
    bool ModelLoaded,
    int EntityCount,
    IReadOnlyDictionary<string, bool> WritableOutputDirectories,
    IReadOnlyList<MagicEfDiagnostic> Diagnostics);

public sealed record InitResult(
    string ConfigPath,
    string ProjectPath,
    string Context,
    IReadOnlyList<string> ContextCandidates);

