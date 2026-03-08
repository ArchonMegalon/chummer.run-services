using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Chummer.Run.AI.Services.Session;

public interface ISessionLedgerService
{
    Task<SessionRelayMergeResult> MergeEventsAsync(IReadOnlyList<SessionOverlayEventDto> events, CancellationToken cancellationToken = default);
    SessionDeltaProjection GetProjection(string sessionId, string sceneId);
    IReadOnlyList<SessionOverlayEventDto> GetEvents(string sessionId, string sceneId);
}

public sealed class SessionLedgerService : ISessionLedgerService
{
    private sealed class SceneState
    {
        public List<SessionOverlayEventDto> Events { get; set; } = new();
    }

    private readonly ConcurrentDictionary<string, SceneState> _states = new();

    public Task<SessionRelayMergeResult> MergeEventsAsync(IReadOnlyList<SessionOverlayEventDto> events, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (events.Count == 0)
        {
            return Task.FromResult(
                new SessionRelayMergeResult(
                    SessionId: string.Empty,
                    SceneId: string.Empty,
                    AcceptedEvents: 0,
                    DuplicateEvents: 0,
                    IgnoredEvents: 0,
                    Projection: BuildProjection(string.Empty, string.Empty, Array.Empty<SessionOverlayEventDto>()),
                    MergedAtUtc: DateTimeOffset.UtcNow));
        }

        var firstEvent = events[0];
        var filteredEvents = events
            .Where(item => string.Equals(item.SessionId, firstEvent.SessionId, StringComparison.Ordinal)
                && string.Equals(item.SceneId, firstEvent.SceneId, StringComparison.Ordinal))
            .Where(item => !string.IsNullOrWhiteSpace(item.EventId))
            .ToList();
        var ignoredEvents = events.Count - filteredEvents.Count;
        if (filteredEvents.Count == 0)
        {
            return Task.FromResult(new SessionRelayMergeResult(
                SessionId: firstEvent.SessionId,
                SceneId: firstEvent.SceneId,
                AcceptedEvents: 0,
                DuplicateEvents: 0,
                IgnoredEvents: ignoredEvents,
                Projection: BuildProjection(firstEvent.SessionId, firstEvent.SceneId, Array.Empty<SessionOverlayEventDto>()),
                MergedAtUtc: DateTimeOffset.UtcNow));
        }

        var key = ComposeKey(firstEvent.SessionId, firstEvent.SceneId);
        var sceneState = _states.GetOrAdd(key, _ => new SceneState());

        lock (sceneState)
        {
            var currentIds = new HashSet<string>(sceneState.Events.Select(x => x.EventId), StringComparer.Ordinal);
            var acceptedEvents = 0;
            var duplicateEvents = 0;
            foreach (var item in filteredEvents)
            {
                if (currentIds.Add(item.EventId))
                {
                    sceneState.Events.Add(item);
                    acceptedEvents++;
                }
                else
                {
                    duplicateEvents++;
                }
            }

            var ordered = sceneState.Events
                .OrderBy(item => item.AtUtc)
                .ThenBy(item => item.EventId)
                .ToList();
            sceneState.Events.Clear();
            sceneState.Events.AddRange(ordered);

            var projection = BuildProjection(firstEvent.SessionId, firstEvent.SceneId, ordered);
            return Task.FromResult(new SessionRelayMergeResult(
                SessionId: firstEvent.SessionId,
                SceneId: firstEvent.SceneId,
                AcceptedEvents: acceptedEvents,
                DuplicateEvents: duplicateEvents,
                IgnoredEvents: ignoredEvents,
                Projection: projection,
                MergedAtUtc: projection.GeneratedAtUtc));
        }
    }

    public SessionDeltaProjection GetProjection(string sessionId, string sceneId)
    {
        var events = GetEvents(sessionId, sceneId);
        return BuildProjection(sessionId, sceneId, events);
    }

    public IReadOnlyList<SessionOverlayEventDto> GetEvents(string sessionId, string sceneId)
    {
        var key = ComposeKey(sessionId, sceneId);
        if (!_states.TryGetValue(key, out var sceneState))
        {
            return Array.Empty<SessionOverlayEventDto>();
        }

        lock (sceneState)
        {
            return sceneState.Events.ToArray();
        }
    }

    private static string ComposeKey(string sessionId, string sceneId) =>
        $"{sessionId}::{sceneId}";

    private static SessionDeltaProjection BuildProjection(
        string sessionId,
        string sceneId,
        IReadOnlyList<SessionOverlayEventDto> events)
    {
        return new SessionDeltaProjection(
            SessionId: sessionId,
            SceneId: sceneId,
            Version: events.Count,
            ProjectionFingerprint: ComputeEventFingerprint(events),
            GeneratedAtUtc: DateTimeOffset.UtcNow,
            Events: events.ToArray());
    }

    private static string ComputeEventFingerprint(IReadOnlyList<SessionOverlayEventDto> events)
    {
        if (events.Count == 0)
        {
            return "empty";
        }

        using var sha = SHA256.Create();
        var payload = string.Join("|", events.Select(
            @event => $"{@event.EventId}:{@event.EventType}:{@event.Payload}:{@event.AtUtc:O}"));
        var bytes = Encoding.UTF8.GetBytes(payload);
        var hash = sha.ComputeHash(bytes);
        return Convert.ToHexString(hash);
    }
}
