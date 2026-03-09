namespace Chummer.Run.Contracts.AI;

[Obsolete("Use Chummer.Run.Contracts.Registry.HubArtifactCreateRequest.")]
public sealed record HubProjectRequest(
    string Name,
    string Type,
    string Version,
    string Owner);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubArtifactMetadata or Chummer.Run.Contracts.Registry.RegistryProjectionResponse.")]
public sealed record HubArtifactResponse(
    string Id,
    string Name,
    string Type,
    string Version,
    string State);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubInstallEvent.")]
public sealed record HubInstallEvent(
    string ArtifactId,
    string UserId,
    DateTimeOffset InstalledAtUtc,
    bool ActiveRuntimeRef);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubReviewRequest.")]
public sealed record HubReviewRequest(
    string ArtifactId,
    int Score,
    string? Comment = null);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubReviewResponse.")]
public sealed record HubReviewResponse(
    string ArtifactId,
    double AverageScore,
    int ReviewCount);
