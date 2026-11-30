namespace MagicEF.Core.Protocol;

public enum ProtocolArtifactKind
{
    RepositoryInterface,
    Repository,
    Extension,
    Metadata,
    Registration
}

public enum ProtocolArtifactOwnership
{
    Developer,
    MagicEfGenerated
}

public sealed record ProtocolArtifact(
    ProtocolArtifactKind Kind,
    ProtocolArtifactOwnership Ownership,
    string Path,
    string Content,
    string? Entity);

public sealed record SyncPlan(
    IReadOnlyList<ProtocolArtifact> Create,
    IReadOnlyList<ProtocolArtifact> UpdateGenerated,
    IReadOnlyList<ProtocolArtifact> Unchanged,
    IReadOnlyList<ProtocolArtifact> Conflicts);

