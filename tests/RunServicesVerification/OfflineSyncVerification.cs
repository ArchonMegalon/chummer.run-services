using System.Text.Json;
using Chummer.Run.AI.Controllers;
using Microsoft.AspNetCore.Mvc;
using Chummer.Run.AI.Services.Ops;
using Chummer.Run.AI.Services.Session;
using Chummer.Run.AI.Services.Spider;
using Chummer.Run.Contracts.Ops;

namespace RunServicesVerification;

internal static class OfflineSyncVerification
{
    public static async Task RunAsync()
    {
        var ledger = new SessionLedgerService();
        var outbox = new DeliveryOutboxService();
        var ops = new GmOpsBoardService(ledger, outbox);
        var runtime = new SessionRuntimeBundleService(ledger);
        var sync = new OfflineSyncService(ledger, runtime, ops);

        await ledger.MergeEventsAsync(
        [
            new SessionEventEnvelope(
                SessionId: "session-offline",
                SceneId: "scene-kitsap",
                EventType: "alarm-tripped",
                Payload: "{\"zone\":\"A\"}",
                AtUtc: DateTimeOffset.Parse("2026-03-10T10:00:00+00:00"),
                EventId: "evt-001"),
            new SessionEventEnvelope(
                SessionId: "session-offline",
                SceneId: "scene-kitsap",
                EventType: "door-opened",
                Payload: "{\"door\":\"south\"}",
                AtUtc: DateTimeOffset.Parse("2026-03-10T10:01:00+00:00"),
                EventId: "evt-002")
        ]);

        var prep = ops.CreatePrepAsset(new GmPrepAssetCreateRequest(
            CampaignId: "campaign-offline",
            SessionId: "session-offline",
            SceneId: "scene-kitsap",
            Title: "Offline prep",
            Kind: GmPrepAssetKind.Checklist,
            Audience: GmPrepAssetAudience.GameMaster,
            Summary: "portable prep",
            Body: "check ingress points",
            ChecklistItems:
            [
                new GmPrepChecklistItem("check-1", "Ping drones", false)
            ],
            CreatedBy: "gm.ops"));

        var snapshot = sync.CreateSnapshot(new OfflineSyncSnapshotRequest(
            CampaignId: "campaign-offline",
            SessionId: "session-offline",
            SceneId: "scene-kitsap",
            ExportedBy: "gm.ops",
            DeviceId: "tablet-1"));

        VerificationAssert.Equal("offline_sync_snapshot_v1", snapshot.ContractFamily, "Offline snapshots should use canonical family.");
        VerificationAssert.True(snapshot.PrepAssets.Count == 1, "Snapshot should include prep assets for the scene.");
        VerificationAssert.True(snapshot.SessionProjection.Events.Count == 2, "Snapshot should include current ledger events.");

        await VerifyAdmissionAsync(snapshot);

        var reconcile = await sync.ReconcileAsync(new OfflineSyncReconcileRequest(
            Snapshot: snapshot,
            ReconciledBy: "gm.ops",
            LocalPendingEvents:
            [
                new SessionEventEnvelope(
                    SessionId: "session-offline",
                    SceneId: "scene-kitsap",
                    EventType: "alarm-tripped",
                    Payload: "{\"zone\":\"A\"}",
                    AtUtc: DateTimeOffset.Parse("2026-03-10T10:00:00+00:00"),
                    EventId: "evt-001"),
                new SessionEventEnvelope(
                    SessionId: "session-offline",
                    SceneId: "scene-kitsap",
                    EventType: "camera-disabled",
                    Payload: "{\"camera\":\"north\"}",
                    AtUtc: DateTimeOffset.Parse("2026-03-10T10:02:00+00:00"),
                    EventId: "evt-003")
            ],
            LocalPrepAssets:
            [
                snapshot.PrepAssets[0] with
                {
                    AssetId = prep.AssetId,
                    UpdatedAtUtc = snapshot.PrepAssets[0].UpdatedAtUtc.AddMinutes(10),
                    Status = "completed"
                }
            ]));

        VerificationAssert.True(reconcile.SessionMerge.AcceptedEvents >= 1, "Reconcile should import new local session events.");
        VerificationAssert.True(reconcile.SessionMerge.DuplicateEvents >= 1, "Reconcile should deduplicate already-synced session events.");
        VerificationAssert.True(reconcile.PrepSurface.ImportedCount >= 1, "Reconcile should merge prep assets.");
        VerificationAssert.Equal("offline_sync_snapshot_v1", reconcile.ContractFamily, "Reconcile should return canonical offline family.");
    }

    private static async Task VerifyAdmissionAsync(OfflineSyncSnapshotPackage snapshot)
    {
        var ledger = new SessionLedgerService();
        var ops = new GmOpsBoardService(ledger, new DeliveryOutboxService());
        var runtime = new SessionRuntimeBundleService(ledger);
        var sync = new OfflineSyncService(ledger, runtime, ops);
        // A serialized package must import into a separate instance without test doubles.
        var received = JsonSerializer.Deserialize<OfflineSyncSnapshotPackage>(JsonSerializer.Serialize(snapshot))!;
        var valid = await sync.ReconcileAsync(new OfflineSyncReconcileRequest(received, "test"));
        VerificationAssert.Equal(2, valid.SessionSurface.ImportedCount, "Valid snapshot must import its events.");
        VerificationAssert.Equal(1, valid.PrepSurface.ImportedCount, "Valid snapshot must import its prep.");
        VerificationAssert.Equal(snapshot.PrepAssets[0].Body, ops.GetPrepAsset(snapshot.PrepAssets[0].AssetId)!.Body,
            "Valid snapshot must retain the prep body.");
        var again = await sync.ReconcileAsync(new OfflineSyncReconcileRequest(received, "test"));
        VerificationAssert.Equal(0, again.SessionSurface.ImportedCount, "Repeated import must deduplicate events.");
        VerificationAssert.Equal(0, again.PrepSurface.ImportedCount, "Repeated import must retain current prep.");

        var changedPrep = snapshot.PrepAssets[0] with
        {
            UpdatedAtUtc = snapshot.PrepAssets[0].UpdatedAtUtc.AddMinutes(20),
            Body = "must not overwrite stored prep"
        };
        var invalid = new[]
        {
            snapshot with { PackageHash = "wrong" },
            snapshot with { SessionFingerprint = "wrong" },
            snapshot with { PrepFingerprint = "wrong" },
            snapshot with { PrepAssets = [snapshot.PrepAssets[0] with { Body = "changed body" }] },
            snapshot with { PrepAssets = [snapshot.PrepAssets[0] with { ChecklistItems = [new OfflineSyncPrepChecklistItem("check-1", "changed label", true)] }] },
            snapshot with { SessionProjection = snapshot.SessionProjection with
                { Events = [snapshot.SessionProjection.Events[0] with { Payload = "changed payload" }, snapshot.SessionProjection.Events[1]] } },
            snapshot with { RuntimeBundle = snapshot.RuntimeBundle with { CollaborationMode = "changed" } },
            snapshot with { CampaignId = "wrong-campaign" },
            snapshot with { ContractFamily = "wrong-family" }
        };
        var eventFingerprint = ledger.GetProjection(snapshot.SessionId, snapshot.SceneId).ProjectionFingerprint;
        var prepBefore = JsonSerializer.Serialize(ops.GetPrepAsset(snapshot.PrepAssets[0].AssetId));
        foreach (var bad in invalid)
        {
            var request = new OfflineSyncReconcileRequest(bad, "test",
                LocalPendingEvents: [new SessionEventEnvelope(snapshot.SessionId, snapshot.SceneId,
                    "new-local-event", "{}", DateTimeOffset.UtcNow, "must-not-import")],
                LocalPrepAssets: [changedPrep]);
            var rejected = false;
            try
            {
                await sync.ReconcileAsync(request);
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            VerificationAssert.True(rejected, "Invalid snapshot must reject before any mutation.");
            VerificationAssert.Equal(eventFingerprint, ledger.GetProjection(snapshot.SessionId, snapshot.SceneId).ProjectionFingerprint,
                "Invalid snapshot must preserve the ledger, including pending local events.");
            VerificationAssert.Equal(prepBefore, JsonSerializer.Serialize(ops.GetPrepAsset(snapshot.PrepAssets[0].AssetId)),
                "Invalid snapshot must preserve prep, including pending local edits.");
        }

        var controller = new SessionController(ledger, null!, null!, runtime, sync);
        var response = await controller.ReconcileOfflineSnapshot(new OfflineSyncReconcileRequest(invalid[0], "test"), default);
        VerificationAssert.True(response.Result is BadRequestObjectResult,
            "The existing endpoint must report invalid packages as bad requests.");
    }

}
