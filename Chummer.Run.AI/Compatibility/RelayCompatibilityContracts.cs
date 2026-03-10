namespace Chummer.Run.AI.Compatibility;

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionEventEnvelope.")]
internal sealed record SessionEventEnvelope(
    string SessionId,
    string SceneId,
    string EventType,
    string Payload,
    DateTimeOffset AtUtc,
    string EventId,
    string? SceneRevision = null,
    string? IdempotencyKey = null,
    string ContractFamily = "session_events_vnext");

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionRelayConvergenceDiagnostics.")]
internal sealed record SessionRelayConvergenceDiagnostics(
    string ContractFamily,
    int SubmittedEvents,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    string SceneIdentity,
    string ProjectionFingerprint,
    bool Converged,
    DateTimeOffset EvaluatedAtUtc);

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionRelayMergeResponse.")]
internal sealed record SessionRelayMergeResponse(
    string SessionId,
    string SceneId,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    SessionEventProjectionDto Projection,
    DateTimeOffset MergedAtUtc,
    SessionRelayConvergenceDiagnostics Diagnostics);

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionEventProjectionDto.")]
internal sealed record SessionEventProjectionDto(
    string SessionId,
    string SceneId,
    int Version,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SessionEventEnvelope> Events,
    string ContractFamily = "session_events_vnext");

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionRuntimeBundleDto.")]
internal sealed record SessionRuntimeBundleDto(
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

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionOverlayEventDto.")]
internal sealed record SessionOverlayEventDto(
    string SessionId,
    string SceneId,
    string EventType,
    string Payload,
    DateTimeOffset AtUtc,
    string EventId,
    string? SceneRevision = null,
    string? IdempotencyKey = null)
{
    public Chummer.Run.Contracts.Relay.SessionEventEnvelope ToCanonical() =>
        new(
            SessionId,
            SceneId,
            EventType,
            Payload,
            AtUtc,
            EventId,
            SceneRevision,
            IdempotencyKey);
}

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionRelayMergeResponse.")]
internal sealed record SessionRelayMergeResult(
    string SessionId,
    string SceneId,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    SessionEventProjectionDto Projection,
    DateTimeOffset MergedAtUtc,
    SessionRelayConvergenceDiagnostics Diagnostics);

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionEventProjectionDto.")]
internal sealed record SessionDeltaProjection(
    string SessionId,
    string SceneId,
    int Version,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SessionEventEnvelope> Events,
    string ContractFamily = "session_events_vnext");

[Obsolete("Use Chummer.Run.Contracts.Relay.SessionRuntimeBundleDto.")]
internal sealed record SessionRuntimeBundleResponse(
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
