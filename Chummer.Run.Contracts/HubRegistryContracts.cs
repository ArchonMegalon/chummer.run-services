namespace Chummer.Run.Contracts.Registry;

public enum HubArtifactKind
{
    RulePack,
    RuleProfile,
    BuildKit,
    NpcVault,
    BuildIdea,
    RuntimeBundle
}

public enum HubArtifactState
{
    Active,
    Delisted,
    Deprecated,
    Superseded,
    BannedButRetained
}

public sealed record HubArtifactIdentifier(
    string Id,
    HubArtifactKind Kind,
    string Version);

public sealed record HubArtifactCreateRequest(
    string Name,
    HubArtifactKind Kind,
    string Version,
    string? Owner,
    string? Summary,
    string? RuntimeFingerprint,
    string? StateReason = null);

public sealed record HubArtifactMetadata(
    string Id,
    string Name,
    HubArtifactKind Kind,
    string Version,
    HubArtifactState State,
    string? Owner,
    string? Summary,
    string? RuntimeFingerprint,
    string? StateReason,
    int InstallCount,
    int ActiveRuntimeRefCount,
    int ReviewCount,
    double AverageReviewScore,
    DateTimeOffset CreatedAtUtc);

public sealed record HubArtifactStateChangeRequest(
    string? RequestedBy,
    HubArtifactState TargetState,
    string? Reason);

public sealed record HubArtifactStateResponse(
    string Id,
    HubArtifactKind Kind,
    string Version,
    HubArtifactState State,
    string? StateReason);

public sealed record HubArtifactDeleteAttemptResponse(
    string Id,
    bool Accepted,
    string Message,
    HubArtifactState State);

public sealed record HubReviewListResponse(
    string ArtifactId,
    double AverageScore,
    int ReviewCount,
    IReadOnlyList<HubReviewResponse> Reviews);
