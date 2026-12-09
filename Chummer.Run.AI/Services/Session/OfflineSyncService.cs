using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chummer.Run.AI.Services.Ops;
using Chummer.Run.Contracts.Ops;

namespace Chummer.Run.AI.Services.Session;

public interface IOfflineSyncService
{
    OfflineSyncSnapshotPackage CreateSnapshot(OfflineSyncSnapshotRequest request);
    Task<OfflineSyncReconcileResult> ReconcileAsync(OfflineSyncReconcileRequest request, CancellationToken cancellationToken = default);
}

public sealed class OfflineSyncService : IOfflineSyncService
{
    private readonly ISessionLedgerService _ledger;
    private readonly ISessionRuntimeBundleService _runtimeBundles;
    private readonly IGmOpsBoardService _opsBoard;

    public OfflineSyncService(
        ISessionLedgerService ledger,
        ISessionRuntimeBundleService runtimeBundles,
        IGmOpsBoardService opsBoard)
    {
        _ledger = ledger;
        _runtimeBundles = runtimeBundles;
        _opsBoard = opsBoard;
    }

    public OfflineSyncSnapshotPackage CreateSnapshot(OfflineSyncSnapshotRequest request)
    {
        var projection = _ledger.GetProjection(request.SessionId.Trim(), request.SceneId.Trim());
        var runtimeBundle = _runtimeBundles.ResolveBundle(request.SessionId.Trim(), request.SceneId.Trim());
        var prepAssets = _opsBoard
            .ExportPortableAssets(
                request.CampaignId.Trim(),
                request.SessionId.Trim(),
                request.SceneId.Trim(),
                request.PrepAssetIds)
            .Select(ToPortableAsset)
            .OrderBy(static item => item.AssetId, StringComparer.Ordinal)
            .ToArray();
        var exportedAt = DateTimeOffset.UtcNow;
        var snapshotId = $"offline_{Guid.NewGuid():N}";
        var sessionFingerprint = ComputeSessionFingerprint(projection.Events);
        var prepFingerprint = ComputePrepFingerprint(prepAssets);

        var snapshot = new OfflineSyncSnapshotPackage(
            SnapshotId: snapshotId,
            CampaignId: request.CampaignId.Trim(),
            SessionId: request.SessionId.Trim(),
            SceneId: request.SceneId.Trim(),
            ExportedBy: request.ExportedBy.Trim(),
            DeviceId: NormalizeOptional(request.DeviceId),
            ExportedAtUtc: exportedAt,
            SessionProjection: projection,
            RuntimeBundle: runtimeBundle,
            PrepAssets: prepAssets,
            SessionFingerprint: sessionFingerprint,
            PrepFingerprint: prepFingerprint,
            PackageHash: string.Empty);
        return snapshot with { PackageHash = RecomputePackageHash(snapshot) };
    }

    public async Task<OfflineSyncReconcileResult> ReconcileAsync(OfflineSyncReconcileRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ValidateSnapshot(request.Snapshot);

        var allEvents = request.Snapshot.SessionProjection.Events
            .Concat(request.LocalPendingEvents ?? Array.Empty<SessionEventEnvelope>())
            .ToArray();
        var merge = await _ledger.MergeEventsAsync(allEvents, cancellationToken);

        var prepSurface = _opsBoard.ReconcilePortableAssets(
            request.Snapshot.PrepAssets.Concat(request.LocalPrepAssets ?? Array.Empty<OfflineSyncPrepAsset>()).ToArray());
        var runtimeBundle = _runtimeBundles.ResolveBundle(request.Snapshot.SessionId, request.Snapshot.SceneId);

        var conflicts = new List<OfflineSyncConflict>(prepSurface.Conflicts);
        var sessionSurface = new OfflineSyncSurfaceMergeResult(
            Surface: "session-ledger",
            ImportedCount: merge.AcceptedEvents,
            SkippedCount: merge.DuplicateEvents + merge.IgnoredEvents,
            Conflicts: Array.Empty<OfflineSyncConflict>());

        return new OfflineSyncReconcileResult(
            SnapshotId: request.Snapshot.SnapshotId,
            SessionId: request.Snapshot.SessionId,
            SceneId: request.Snapshot.SceneId,
            ReconciledBy: request.ReconciledBy.Trim(),
            ReconciledAtUtc: DateTimeOffset.UtcNow,
            SessionMerge: merge,
            RuntimeBundle: runtimeBundle,
            SessionSurface: sessionSurface,
            PrepSurface: prepSurface,
            Conflicts: conflicts);
    }

    private static OfflineSyncPrepAsset ToPortableAsset(GmPrepAssetRecord asset)
    {
        return new OfflineSyncPrepAsset(
            AssetId: asset.AssetId,
            CampaignId: asset.CampaignId,
            SessionId: asset.SessionId ?? string.Empty,
            SceneId: asset.SceneId ?? string.Empty,
            Title: asset.Title,
            Kind: asset.Kind.ToString(),
            Audience: asset.Audience.ToString(),
            Summary: asset.Summary,
            Body: asset.Body,
            Tags: asset.Tags,
            ChecklistItems: asset.ChecklistItems.Select(static item => new OfflineSyncPrepChecklistItem(
                ItemId: item.ItemId,
                Label: item.Label,
                Completed: item.Completed,
                Notes: item.Notes)).ToArray(),
            Status: asset.Status,
            CreatedBy: asset.CreatedBy,
            RuntimeFingerprint: asset.RuntimeFingerprint,
            CreatedAtUtc: asset.CreatedAtUtc,
            UpdatedAtUtc: asset.UpdatedAtUtc,
            LastRevealedAtUtc: asset.LastRevealedAtUtc,
            LastRevealChannel: asset.LastRevealChannel,
            RevealCount: asset.RevealCount);
    }

    private static void ValidateSnapshot(OfflineSyncSnapshotPackage snapshot)
    {
        if (snapshot is null
            || snapshot.ContractFamily != "offline_sync_snapshot_v1"
            || string.IsNullOrWhiteSpace(snapshot.SnapshotId)
            || string.IsNullOrWhiteSpace(snapshot.CampaignId)
            || string.IsNullOrWhiteSpace(snapshot.SessionId)
            || string.IsNullOrWhiteSpace(snapshot.SceneId)
            || snapshot.SessionProjection?.Events is null
            || snapshot.RuntimeBundle is null
            || snapshot.PrepAssets is null
            || snapshot.SessionProjection.SessionId != snapshot.SessionId
            || snapshot.SessionProjection.SceneId != snapshot.SceneId
            || snapshot.RuntimeBundle.SessionId != snapshot.SessionId
            || snapshot.RuntimeBundle.SceneId != snapshot.SceneId
            || snapshot.SessionProjection.Events.Any(item => item is null)
            || snapshot.PrepAssets.Any(item => item is null))
        {
            throw new ArgumentException("Invalid offline snapshot.", nameof(snapshot));
        }

        // Hash received content, never just the fingerprint labels supplied by the caller.
        if (!string.Equals(snapshot.SessionFingerprint, ComputeSessionFingerprint(snapshot.SessionProjection.Events), StringComparison.Ordinal)
            || !string.Equals(snapshot.PrepFingerprint, ComputePrepFingerprint(snapshot.PrepAssets), StringComparison.Ordinal)
            || !string.Equals(snapshot.PackageHash, RecomputePackageHash(snapshot), StringComparison.Ordinal))
        {
            throw new ArgumentException("Offline snapshot integrity check failed.", nameof(snapshot));
        }
    }

    private static string RecomputePackageHash(OfflineSyncSnapshotPackage snapshot)
    {
        // Bind the complete projection, runtime bundle, scope and prep bodies as well as
        // independently computed fingerprints. The package's own hash is excluded.
        return ComputeHash(JsonSerializer.Serialize(snapshot with
        {
            SessionFingerprint = ComputeSessionFingerprint(snapshot.SessionProjection.Events),
            PrepFingerprint = ComputePrepFingerprint(snapshot.PrepAssets),
            PackageHash = string.Empty
        }));
    }

    private static string ComputeSessionFingerprint(IReadOnlyList<SessionEventEnvelope> events)
    {
        return ComputeHash(JsonSerializer.Serialize(events
            .OrderBy(static item => item.AtUtc)
            .ThenBy(static item => item.EventId, StringComparer.Ordinal)
            .ToArray()));
    }

    private static string ComputePrepFingerprint(IReadOnlyList<OfflineSyncPrepAsset> assets)
    {
        // Include all portable fields, including body, summary, checklist and audience.
        return ComputeHash(JsonSerializer.Serialize(assets
            .OrderBy(static item => item.AssetId, StringComparer.Ordinal)
            .ToArray()));
    }

    private static string ComputeHash(string payload)
    {
        using var sha = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(payload);
        return Convert.ToHexString(sha.ComputeHash(bytes));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
