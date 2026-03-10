using System.ComponentModel.DataAnnotations;

namespace Chummer.Run.Contracts.Publication;

public enum PublicationState
{
    Draft,
    PendingReview,
    Approved,
    Rejected,
    Published,
    Delisted,
    Deprecated,
    Superseded
}

public enum PublicationEventType
{
    Submitted,
    Reviewed,
    Moderated,
    Published,
    Delisted,
    Deprecated,
    Superseded
}

public sealed record PublicationSubmissionRequest(
    [property: Required(AllowEmptyStrings = false), StringLength(128)] string ArtifactId,
    [property: Required(AllowEmptyStrings = false), StringLength(64)] string ArtifactKind,
    [property: Required(AllowEmptyStrings = false), StringLength(200)] string Title,
    [property: Required(AllowEmptyStrings = false), StringLength(128)] string SubmittedBy,
    [property: StringLength(4000)] string? Notes = null);

public sealed record PublicationReviewRequest(
    [property: Required(AllowEmptyStrings = false), StringLength(128)] string Reviewer,
    bool Approved,
    [property: StringLength(4000)] string? Notes = null);

public sealed record PublicationModerationRequest(
    [property: Required(AllowEmptyStrings = false), StringLength(128)] string Moderator,
    [property: Required(AllowEmptyStrings = false), StringLength(64), RegularExpression("(?i)^(annotate|delist|delisted|deprecate|deprecated|supersede|superseded)$")] string Action,
    [property: StringLength(128)] string? SupersededByArtifactId = null,
    [property: StringLength(4000)] string? Reason = null);

public sealed record PublicationPublishRequest(
    [property: Required(AllowEmptyStrings = false), StringLength(128)] string PublishedBy,
    [property: StringLength(4000)] string? Notes = null);

public sealed record PublicationEvent(
    string EventId,
    string PublicationId,
    PublicationEventType EventType,
    string Actor,
    string Details,
    DateTimeOffset AtUtc);

public sealed record PublicationApprovalAuditEntry(
    string AuditEntryId,
    string SourceEventId,
    string Stage,
    string Outcome,
    string Actor,
    bool ApprovalBacked,
    string Summary,
    DateTimeOffset RecordedAtUtc);

public sealed record PublicationModerationTimelineProjection(
    string CurrentStage,
    string PendingDecision,
    string ProjectionReason,
    DateTimeOffset LastDecisionAtUtc,
    DateTimeOffset ProjectedDecisionAtUtc,
    bool ApprovalBacked,
    bool OperatorAttentionRequired);

public sealed record PublicationRecordResponse(
    string PublicationId,
    string ArtifactId,
    string ArtifactKind,
    string Title,
    string SubmittedBy,
    PublicationState State,
    string? LifecycleNote,
    string? SupersededByArtifactId,
    DateTimeOffset? PublishedAtUtc,
    bool ImmutableRetentionRequired,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int Version,
    string ConcurrencyToken,
    IReadOnlyList<PublicationEvent> Events,
    IReadOnlyList<PublicationApprovalAuditEntry> ApprovalAuditTrail,
    PublicationModerationTimelineProjection ModerationTimeline);
