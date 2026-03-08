using Chummer.Run.Contracts.Publication;
using System.Collections.Concurrent;

namespace Chummer.Run.Api.Services;

public interface IPublicationWorkflowService
{
    PublicationRecordResponse Submit(PublicationSubmissionRequest request);
    PublicationRecordResponse? Get(string publicationId);
    IReadOnlyList<PublicationRecordResponse> List(PublicationState? state);
    PublicationRecordResponse? Review(string publicationId, PublicationReviewRequest request);
    PublicationRecordResponse? Publish(string publicationId, PublicationPublishRequest request);
    PublicationRecordResponse? Moderate(string publicationId, PublicationModerationRequest request);
}

public sealed class PublicationWorkflowService : IPublicationWorkflowService
{
    private sealed class PublicationStateRow
    {
        public required string PublicationId { get; init; }
        public required string ArtifactId { get; init; }
        public required string ArtifactKind { get; init; }
        public required string Title { get; init; }
        public required string SubmittedBy { get; init; }
        public required DateTimeOffset CreatedAtUtc { get; init; }
        public DateTimeOffset UpdatedAtUtc { get; set; }
        public PublicationState State { get; set; }
        public List<PublicationEvent> Events { get; } = new();
    }

    private readonly ConcurrentDictionary<string, PublicationStateRow> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _mutate = new();

    public PublicationRecordResponse Submit(PublicationSubmissionRequest request)
    {
        var now = DateTimeOffset.UtcNow;
        var publicationId = $"pub_{Guid.NewGuid():N}";

        var row = new PublicationStateRow
        {
            PublicationId = publicationId,
            ArtifactId = request.ArtifactId,
            ArtifactKind = request.ArtifactKind,
            Title = request.Title,
            SubmittedBy = request.SubmittedBy,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            State = PublicationState.PendingReview
        };

        row.Events.Add(new PublicationEvent(
            EventId: $"evt_{Guid.NewGuid():N}",
            PublicationId: publicationId,
            EventType: PublicationEventType.Submitted,
            Actor: request.SubmittedBy,
            Details: string.IsNullOrWhiteSpace(request.Notes) ? "Submission received." : request.Notes,
            AtUtc: now));

        _entries[publicationId] = row;
        return ToResponse(row);
    }

    public PublicationRecordResponse? Get(string publicationId)
    {
        if (!_entries.TryGetValue(publicationId, out var row))
        {
            return null;
        }

        lock (_mutate)
        {
            return ToResponse(row);
        }
    }

    public IReadOnlyList<PublicationRecordResponse> List(PublicationState? state)
    {
        lock (_mutate)
        {
            return _entries.Values
                .Where(row => state is null || row.State == state.Value)
                .OrderByDescending(row => row.UpdatedAtUtc)
                .Select(ToResponse)
                .ToArray();
        }
    }

    public PublicationRecordResponse? Review(string publicationId, PublicationReviewRequest request)
    {
        if (!_entries.TryGetValue(publicationId, out var row))
        {
            return null;
        }

        lock (_mutate)
        {
            if (row.State is PublicationState.Published or PublicationState.Delisted)
            {
                return ToResponse(row);
            }

            var now = DateTimeOffset.UtcNow;
            row.State = request.Approved ? PublicationState.Approved : PublicationState.Rejected;
            row.UpdatedAtUtc = now;
            row.Events.Add(new PublicationEvent(
                EventId: $"evt_{Guid.NewGuid():N}",
                PublicationId: row.PublicationId,
                EventType: PublicationEventType.Reviewed,
                Actor: request.Reviewer,
                Details: $"{(request.Approved ? "approved" : "rejected")} | {request.Notes ?? "no reviewer notes"}",
                AtUtc: now));

            return ToResponse(row);
        }
    }

    public PublicationRecordResponse? Publish(string publicationId, PublicationPublishRequest request)
    {
        if (!_entries.TryGetValue(publicationId, out var row))
        {
            return null;
        }

        lock (_mutate)
        {
            if (row.State != PublicationState.Approved)
            {
                return ToResponse(row);
            }

            var now = DateTimeOffset.UtcNow;
            row.State = PublicationState.Published;
            row.UpdatedAtUtc = now;
            row.Events.Add(new PublicationEvent(
                EventId: $"evt_{Guid.NewGuid():N}",
                PublicationId: row.PublicationId,
                EventType: PublicationEventType.Published,
                Actor: request.PublishedBy,
                Details: request.Notes ?? "Published to registry audience.",
                AtUtc: now));

            return ToResponse(row);
        }
    }

    public PublicationRecordResponse? Moderate(string publicationId, PublicationModerationRequest request)
    {
        if (!_entries.TryGetValue(publicationId, out var row))
        {
            return null;
        }

        lock (_mutate)
        {
            var normalizedAction = (request.Action ?? string.Empty).Trim().ToLowerInvariant();
            var now = DateTimeOffset.UtcNow;

            if (normalizedAction is "delist" or "delisted")
            {
                if (row.State == PublicationState.Published)
                {
                    row.State = PublicationState.Delisted;
                    row.UpdatedAtUtc = now;
                    row.Events.Add(new PublicationEvent(
                        EventId: $"evt_{Guid.NewGuid():N}",
                        PublicationId: row.PublicationId,
                        EventType: PublicationEventType.Delisted,
                        Actor: request.Moderator,
                        Details: request.Reason ?? "Delisted by moderation.",
                        AtUtc: now));
                }

                return ToResponse(row);
            }

            row.Events.Add(new PublicationEvent(
                EventId: $"evt_{Guid.NewGuid():N}",
                PublicationId: row.PublicationId,
                EventType: PublicationEventType.Moderated,
                Actor: request.Moderator,
                Details: $"{request.Action}: {request.Reason ?? "moderation note"}",
                AtUtc: now));
            row.UpdatedAtUtc = now;
            return ToResponse(row);
        }
    }

    private static PublicationRecordResponse ToResponse(PublicationStateRow row) =>
        new(
            PublicationId: row.PublicationId,
            ArtifactId: row.ArtifactId,
            ArtifactKind: row.ArtifactKind,
            Title: row.Title,
            SubmittedBy: row.SubmittedBy,
            State: row.State,
            CreatedAtUtc: row.CreatedAtUtc,
            UpdatedAtUtc: row.UpdatedAtUtc,
            Events: row.Events.OrderBy(evt => evt.AtUtc).ThenBy(evt => evt.EventId, StringComparer.Ordinal).ToArray());
}
