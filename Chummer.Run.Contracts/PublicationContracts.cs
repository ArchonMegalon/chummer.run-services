namespace Chummer.Run.Contracts.Publication;

public enum PublicationState
{
    Draft,
    PendingReview,
    Approved,
    Rejected,
    Published,
    Delisted
}

public enum PublicationEventType
{
    Submitted,
    Reviewed,
    Moderated,
    Published,
    Delisted
}

public sealed record PublicationSubmissionRequest(
    string ArtifactId,
    string ArtifactKind,
    string Title,
    string SubmittedBy,
    string? Notes = null);

public sealed record PublicationReviewRequest(
    string Reviewer,
    bool Approved,
    string? Notes = null);

public sealed record PublicationModerationRequest(
    string Moderator,
    string Action,
    string? Reason = null);

public sealed record PublicationPublishRequest(
    string PublishedBy,
    string? Notes = null);

public sealed record PublicationEvent(
    string EventId,
    string PublicationId,
    PublicationEventType EventType,
    string Actor,
    string Details,
    DateTimeOffset AtUtc);

public sealed record PublicationRecordResponse(
    string PublicationId,
    string ArtifactId,
    string ArtifactKind,
    string Title,
    string SubmittedBy,
    PublicationState State,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyList<PublicationEvent> Events);
