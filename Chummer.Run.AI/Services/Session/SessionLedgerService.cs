using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Session;

public interface ISessionLedgerService
{
    Task<SessionDeltaProjection> MergeEventsAsync(IReadOnlyList<SessionOverlayEventDto> events, CancellationToken cancellationToken = default);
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

    public Task<SessionDeltaProjection> MergeEventsAsync(IReadOnlyList<SessionOverlayEventDto> events, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (events.Count == 0)
        {
            return Task.FromResult(
                new SessionDeltaProjection(string.Empty, string.Empty, 0, Array.Empty<SessionOverlayEventDto>()));
        }

        var firstEvent = events[0];
        var filteredEvents = events
            .Where(item => string.Equals(item.SessionId, firstEvent.SessionId, StringComparison.Ordinal)
                && string.Equals(item.SceneId, firstEvent.SceneId, StringComparison.Ordinal))
            .ToList();
        if (filteredEvents.Count == 0)
        {
            return Task.FromResult(new SessionDeltaProjection(
                firstEvent.SessionId,
                firstEvent.SceneId,
                0,
                Array.Empty<SessionOverlayEventDto>()));
        }

        var key = ComposeKey(firstEvent.SessionId, firstEvent.SceneId);
        var sceneState = _states.GetOrAdd(key, _ => new SceneState());

        lock (sceneState)
        {
            var currentIds = new HashSet<string>(sceneState.Events.Select(x => x.EventId), StringComparer.Ordinal);
            foreach (var item in filteredEvents)
            {
                if (currentIds.Add(item.EventId))
                {
                    sceneState.Events.Add(item);
                }
            }

            var ordered = sceneState.Events
                .OrderBy(item => item.AtUtc)
                .ThenBy(item => item.EventId)
                .ToList();
            sceneState.Events.Clear();
            sceneState.Events.AddRange(ordered);

            return Task.FromResult(new SessionDeltaProjection(
                SessionId: firstEvent.SessionId,
                SceneId: firstEvent.SceneId,
                Version: sceneState.Events.Count,
                Events: ordered.ToArray()));
        }
    }

    public SessionDeltaProjection GetProjection(string sessionId, string sceneId)
    {
        var events = GetEvents(sessionId, sceneId);
        return new SessionDeltaProjection(sessionId, sceneId, events.Count, events);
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
}
