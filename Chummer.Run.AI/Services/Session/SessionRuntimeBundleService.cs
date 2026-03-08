using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Chummer.Run.AI.Services.Session;

public interface ISessionRuntimeBundleService
{
    SessionRuntimeBundleResponse ResolveBundle(string sessionId, string sceneId);
}

public sealed class SessionRuntimeBundleService : ISessionRuntimeBundleService
{
    private sealed class BundleState
    {
        public int EventVersion { get; set; }
        public DateTimeOffset RefreshedAtUtc { get; set; }
        public string BundleVersion { get; set; } = "bundle-0";
    }

    private readonly ConcurrentDictionary<string, BundleState> _bundles = new();
    private readonly ISessionLedgerService _ledger;

    public SessionRuntimeBundleService(ISessionLedgerService ledger)
    {
        _ledger = ledger;
    }

    public SessionRuntimeBundleResponse ResolveBundle(string sessionId, string sceneId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(sceneId))
        {
            return new SessionRuntimeBundleResponse(
                SessionId: sessionId ?? string.Empty,
                SceneId: sceneId ?? string.Empty,
                BundleVersion: "bundle-0",
                Ready: false);
        }

        var events = _ledger.GetEvents(sessionId, sceneId);
        var key = ComposeKey(sessionId, sceneId);
        if (events.Count == 0)
        {
            _bundles[key] = new BundleState
            {
                EventVersion = 0,
                RefreshedAtUtc = DateTimeOffset.UtcNow,
                BundleVersion = "bundle-empty"
            };

            return new SessionRuntimeBundleResponse(
                SessionId: sessionId,
                SceneId: sceneId,
                BundleVersion: "bundle-empty",
                Ready: false);
        }

        var versionMarker = ComputeEventFingerprint(events);
        var bundleVersion = $"bundle-{events.Count}-{versionMarker[..8]}";
        var state = _bundles.AddOrUpdate(
            key,
            _ => new BundleState
            {
                EventVersion = events.Count,
                RefreshedAtUtc = DateTimeOffset.UtcNow,
                BundleVersion = bundleVersion
            },
            (_, existing) =>
            {
                existing.EventVersion = events.Count;
                existing.RefreshedAtUtc = DateTimeOffset.UtcNow;
                existing.BundleVersion = bundleVersion;
                return existing;
            });

        return new SessionRuntimeBundleResponse(
            SessionId: sessionId,
            SceneId: sceneId,
            BundleVersion: state.BundleVersion,
            Ready: true);
    }

    private static string ComputeEventFingerprint(IReadOnlyList<SessionOverlayEventDto> events)
    {
        using var sha = SHA256.Create();
        var payload = string.Join("|", events.Select(
            @event => $"{@event.EventId}:{@event.EventType}:{@event.Payload}:{@event.AtUtc:O}"));
        var bytes = Encoding.UTF8.GetBytes(payload);
        var hash = sha.ComputeHash(bytes);
        return Convert.ToHexString(hash);
    }

    private static string ComposeKey(string sessionId, string sceneId) => $"{sessionId}::{sceneId}";
}
