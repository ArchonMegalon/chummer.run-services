using Chummer.Run.Contracts.AI;
using System.Collections.Generic;

namespace Chummer.Run.AI.Services.Session;

public interface ISessionMemoryService
{
    SessionMemoryDraftResult Draft(SessionMemoryDraftRequest request, string? sceneId = null);
}

public sealed class SessionMemoryService : ISessionMemoryService
{
    private readonly ISessionLedgerService _ledger;

    public SessionMemoryService(ISessionLedgerService ledger)
    {
        _ledger = ledger;
    }

    public SessionMemoryDraftResult Draft(SessionMemoryDraftRequest request, string? sceneId = null)
    {
        var targetScene = sceneId ?? request.SceneId ?? string.Empty;
        var events = string.IsNullOrWhiteSpace(targetScene)
            ? _ledger.GetEvents(request.SessionId, "default")
            : _ledger.GetEvents(request.SessionId, targetScene);
        var userNotes = string.IsNullOrWhiteSpace(request.Notes) ? Array.Empty<string>() : new[] { request.Notes! };
        var transcriptLines = string.IsNullOrWhiteSpace(request.Transcript)
            ? Array.Empty<string>()
            : request.Transcript!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var playerMessages = request.PlayerMessages ?? Array.Empty<string>();
        var providedSignals = userNotes.Concat(transcriptLines).Concat(playerMessages)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();

        if (events.Count == 0)
        {
            return new SessionMemoryDraftResult(
                SessionId: request.SessionId,
                SceneId: string.IsNullOrWhiteSpace(targetScene) ? null : targetScene,
                Recap: providedSignals.Length == 0
                    ? "No canonical delta events are available yet for this session slice."
                    : $"Draft context added from external signals for scene '{targetScene}'.",
                UnresolvedHooks: providedSignals,
                TimelineDrafts: Array.Empty<string>(),
                RelationshipChanges: Array.Empty<string>(),
                Confidence: 0.1d,
                GeneratedAtUtc: DateTimeOffset.UtcNow);
        }

        var unresolved = ExtractGroups(events, "unresolved")
            .Select(evt => $"Open thread from {evt.EventType} ({evt.Payload})")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var timeline = events
            .OrderByDescending(evt => evt.AtUtc)
            .Select(evt => $"{evt.AtUtc:HH:mm:ss} {evt.EventType}: {evt.Payload}")
            .Take(12)
            .ToList();

        var relationships = events
            .Where(evt => evt.EventType.Contains("relationship", StringComparison.OrdinalIgnoreCase))
            .Select(evt => $"Relationship shift candidate: {evt.Payload}")
            .Distinct()
            .ToList();

        var recap = $"Draft recap: {events.Count} events merged from event-stream for scene '{targetScene}' with authoritative deltas.";
        var transcriptHints = providedSignals.Length == 0
            ? Array.Empty<string>()
            : providedSignals.Take(5)
                .Select(value => $"Signal seed: {value}")
                .ToArray();

        var confidence = Math.Min(0.99d, 0.45d + Math.Min(events.Count, 40) * 0.013d);

        return new SessionMemoryDraftResult(
            SessionId: request.SessionId,
            SceneId: string.IsNullOrWhiteSpace(targetScene) ? null : targetScene,
            Recap: providedSignals.Length == 0
                ? recap
                : $"{recap} Supplemented with {providedSignals.Length} external signal line(s).",
            UnresolvedHooks: unresolved,
            TimelineDrafts: timeline.Concat(transcriptHints).ToList(),
            RelationshipChanges: relationships,
            Confidence: confidence,
            GeneratedAtUtc: DateTimeOffset.UtcNow);
    }

    private static IEnumerable<SessionOverlayEventDto> ExtractGroups(IReadOnlyList<SessionOverlayEventDto> events, string marker)
    {
        foreach (var item in events)
        {
            if (item.Payload.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                yield return item;
            }
        }
    }
}
