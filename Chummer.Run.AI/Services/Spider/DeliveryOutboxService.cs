using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Spider;

public interface IDeliveryOutboxService
{
    DeliveryOutboxMessage Enqueue(DeliveryOutboxCreateRequest request);
    IReadOnlyList<DeliveryOutboxMessage> GetForScene(string sessionId, string sceneId, string? currentSceneRevision = null);
}

public sealed class DeliveryOutboxService : IDeliveryOutboxService
{
    private sealed record OutboxRecord(
        string Id,
        string SessionId,
        string SceneId,
        string SceneRevision,
        string Channel,
        string Content,
        DateTimeOffset EnqueuedAtUtc,
        DateTimeOffset? StaleAfterUtc,
        string AutonomyMode,
        string ApprovalState,
        DateTimeOffset? SceneStartedAtUtc,
        string ProjectionFingerprint,
        string CollaborationMode,
        SpiderTacticalCard? Card);

    private readonly ConcurrentDictionary<string, List<OutboxRecord>> _outbox = new();
    private readonly object _mutate = new();

    public DeliveryOutboxMessage Enqueue(DeliveryOutboxCreateRequest request)
    {
        var id = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;
        var staleAfter = request.Ttl is null
            ? now.AddMinutes(5)
            : now.Add(request.Ttl.Value);

        var canonical = new OutboxRecord(
            Id: id,
            SessionId: request.SessionId,
            SceneId: request.SceneId,
            SceneRevision: request.SceneRevision,
            Channel: request.Channel,
            Content: request.Content,
            EnqueuedAtUtc: now,
            StaleAfterUtc: staleAfter,
            AutonomyMode: request.AutonomyMode,
            ApprovalState: request.ApprovalState,
            SceneStartedAtUtc: request.SceneStartedAtUtc ?? now,
            ProjectionFingerprint: request.ProjectionFingerprint,
            CollaborationMode: request.CollaborationMode,
            Card: request.Card);

        var key = ComposeKey(request.SessionId, request.SceneId);
        var sceneList = _outbox.GetOrAdd(key, _ => new List<OutboxRecord>());
        lock (_mutate)
        {
            sceneList.Add(canonical);
        }

        return new DeliveryOutboxMessage(
            Id: id,
            SessionId: request.SessionId,
            SceneId: request.SceneId,
            SceneRevision: request.SceneRevision,
            Channel: request.Channel,
            Content: request.Content,
            ApprovalState: request.ApprovalState,
            AutonomyMode: request.AutonomyMode,
            EnqueuedAtUtc: now,
            StaleAfter: request.Ttl,
            ProjectionFingerprint: request.ProjectionFingerprint,
            CollaborationMode: request.CollaborationMode,
            Card: request.Card);
    }

    public IReadOnlyList<DeliveryOutboxMessage> GetForScene(string sessionId, string sceneId, string? currentSceneRevision = null)
    {
        var key = ComposeKey(sessionId, sceneId);
        if (!_outbox.TryGetValue(key, out var sceneList))
        {
            return Array.Empty<DeliveryOutboxMessage>();
        }

        var now = DateTimeOffset.UtcNow;
        lock (_mutate)
        {
            sceneList.RemoveAll(item => item.StaleAfterUtc.HasValue && item.StaleAfterUtc < now);

            if (string.IsNullOrWhiteSpace(currentSceneRevision))
            {
                currentSceneRevision = sceneList
                    .OrderByDescending(item => item.SceneStartedAtUtc ?? item.EnqueuedAtUtc)
                    .Select(item => item.SceneRevision)
                    .FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(currentSceneRevision))
            {
                return Array.Empty<DeliveryOutboxMessage>();
            }

            var applicable = sceneList
                .Where(item => string.Equals(item.SceneRevision, currentSceneRevision, StringComparison.Ordinal))
                .Select(item => new DeliveryOutboxMessage(
                    Id: item.Id,
                    SessionId: item.SessionId,
                    SceneId: item.SceneId,
                    SceneRevision: item.SceneRevision,
                    Channel: item.Channel,
                    Content: item.Content,
                    ApprovalState: item.ApprovalState,
                    AutonomyMode: item.AutonomyMode,
                    EnqueuedAtUtc: item.EnqueuedAtUtc,
                    StaleAfter: item.StaleAfterUtc.HasValue ? item.StaleAfterUtc.Value - item.EnqueuedAtUtc : null,
                    ProjectionFingerprint: item.ProjectionFingerprint,
                    CollaborationMode: item.CollaborationMode,
                    Card: item.Card))
                .ToArray();

            return applicable;
        }
    }

    private static string ComposeKey(string sessionId, string sceneId) => $"{sessionId}::{sceneId}";
}
