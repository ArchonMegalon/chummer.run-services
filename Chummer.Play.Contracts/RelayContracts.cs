namespace Chummer.Play.Contracts.Relay;

public sealed record SessionEventEnvelope(
    string SessionId,
    string SceneId,
    string EventType,
    string Payload,
    DateTimeOffset AtUtc,
    string EventId,
    string? SceneRevision = null,
    string? IdempotencyKey = null,
    string ContractFamily = "session_events_vnext");

public sealed record SessionRelayConvergenceDiagnostics(
    string ContractFamily,
    int SubmittedEvents,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    string SceneIdentity,
    string ProjectionFingerprint,
    bool Converged,
    DateTimeOffset EvaluatedAtUtc);

public sealed record SessionRelayMergeResponse(
    string SessionId,
    string SceneId,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    SessionEventProjectionDto Projection,
    DateTimeOffset MergedAtUtc,
    SessionRelayConvergenceDiagnostics Diagnostics);

public sealed record SessionEventProjectionDto(
    string SessionId,
    string SceneId,
    int Version,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SessionEventEnvelope> Events,
    string ContractFamily = "session_events_vnext");

public sealed record SessionRuntimeBundleDto(
    string SessionId,
    string SceneId,
    string BundleVersion,
    bool Ready,
    int ProjectionVersion,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<string> InvalidationSignals,
    IReadOnlyList<string> IncludedEventTypes,
    bool OfflineCapable,
    string CollaborationMode,
    IReadOnlyList<string> SupportedExchangeFormats,
    string ContractFamily = "runtime_dtos_vnext",
    string RuntimeDtoKind = "session-runtime-bundle");
