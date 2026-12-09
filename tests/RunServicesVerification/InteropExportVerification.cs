using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chummer.Run.AI.Services.Interop;
using Chummer.Run.AI.Services.Ops;
using Chummer.Run.AI.Services.Session;
using Chummer.Run.AI.Services.Spider;
using Chummer.Run.Contracts.Interop;
using Chummer.Run.Contracts.Ops;

namespace RunServicesVerification;

internal static class InteropExportVerification
{
    public static Task RunAsync()
    {
        var ledger = new SessionLedgerService();
        var outbox = new DeliveryOutboxService();
        var ops = new GmOpsBoardService(ledger, outbox);
        var interop = new InteropExportService(ops);

        ops.CreatePrepAsset(new GmPrepAssetCreateRequest(
            CampaignId: "campaign_interop",
            SessionId: "session_interop",
            SceneId: "scene_interop",
            Title: "Interop prep checklist",
            Kind: GmPrepAssetKind.Checklist,
            Audience: GmPrepAssetAudience.GameMaster,
            Summary: "Prep for export validation",
            Body: "Confirm all assets before export.",
            Tags: ["interop", "prep"],
            ChecklistItems:
            [
                new GmPrepChecklistItem("interop-1", "Validate export manifest")
            ],
            SourceEventIds: Array.Empty<string>(),
            CreatedBy: "gm.interop",
            RuntimeFingerprint: "interop:fp"));

        var package = interop.Export(new InteropExportRequest(
            CampaignId: "campaign_interop",
            SessionId: "session_interop",
            RequestedBy: "gm.interop"));

        VerificationAssert.Equal("interop_export_v1", package.ContractFamily, "Interop export must use the canonical family.");
        VerificationAssert.True(package.Manifest.TotalCount >= 5, "Interop export should include all requested families.");
        VerificationAssert.True(package.Manifest.CharacterCount >= 1, "Interop export should include character assets.");
        VerificationAssert.True(package.Manifest.NpcCount >= 1, "Interop export should include NPC assets.");
        VerificationAssert.True(package.Manifest.SessionCount >= 1, "Interop export should include session assets.");
        VerificationAssert.True(package.Manifest.EncounterCount >= 1, "Interop export should include encounter assets.");
        VerificationAssert.True(package.Manifest.PrepCount >= 1, "Interop export should include prep assets.");

        var import = interop.Import(new InteropImportRequest(package, ImportedBy: "gm.interop"));
        VerificationAssert.Equal(package.Manifest.TotalCount, import.ImportedCount, "Interop import should accept untampered payloads.");
        VerificationAssert.Equal(0, import.RejectedCount, "Interop import should not reject untampered payloads.");
        VerificationAssert.True(import.ProvenanceRoundTrip, "Interop import should preserve round-trip provenance.");

        var tamperedFirst = package.Assets[0] with { PayloadJson = package.Assets[0].PayloadJson + " " };
        var tamperedAssets = package.Assets.ToArray();
        tamperedAssets[0] = tamperedFirst;
        var tamperedPackage = package with { Assets = tamperedAssets };

        var tamperedImport = interop.Import(new InteropImportRequest(tamperedPackage, ImportedBy: "gm.interop"));
        VerificationAssert.True(tamperedImport.RejectedCount >= 1, "Tampered interop payloads must be rejected.");
        VerificationAssert.True(!tamperedImport.ProvenanceRoundTrip, "Tampered interop payloads should fail round-trip provenance checks.");

        var roundTrip = interop.RoundTrip(new InteropRoundTripRequest(
            Export: new InteropExportRequest(
                CampaignId: "campaign_interop",
                SessionId: "session_interop",
                RequestedBy: "gm.interop"),
            ImportedBy: "gm.interop"));
        VerificationAssert.True(roundTrip.ProvenanceRoundTrip, "Round-trip endpoint should preserve provenance for canonical payloads.");

        VerifyReadOnlyExports(ops);
        InteropReplacementVerification.Run(interop);

        return Task.CompletedTask;
    }

    private static void VerifyReadOnlyExports(IGmOpsBoardService ops)
    {
        var interop = new InteropExportService(ops);
        var request = new InteropExportRequest("campaign-preservation", "session-preservation");
        var package = interop.Export(request);
        var realAssets = package.Assets.Select(item =>
        {
            var payload = JsonSerializer.Serialize(new { Owner = "real user", Kind = item.AssetKind, Notes = "keep me" });
            return item with
            {
                DisplayName = "Imported " + item.AssetId,
                PayloadJson = payload,
                Provenance = item.Provenance with
                {
                    PayloadSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)))
                }
            };
        }).ToArray();
        var imported = interop.Import(new InteropImportRequest(package with { Assets = realAssets }, "test"));
        VerificationAssert.Equal(5, imported.ImportedCount, "All five seed IDs must accept real imported data.");

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var exported = interop.Export(request);
            foreach (var expected in realAssets)
            {
                var actual = exported.Assets.Single(item => item.AssetKind == expected.AssetKind && item.AssetId == expected.AssetId);
                VerificationAssert.Equal(expected.PayloadJson, actual.PayloadJson, "Export must preserve imported seed-ID payloads.");
                VerificationAssert.Equal(expected.DisplayName, actual.DisplayName, "Export must preserve imported display names.");
            }
            interop.Export(request with { AssetKinds = [InteropAssetKind.Character], AssetIds = [realAssets[0].AssetId] });
        }

        var campaignRequest = request with { SessionId = null };
        var before = AssetContent(interop.Export(campaignRequest));
        var otherSession = interop.Export(request with { SessionId = "another-session" });
        VerificationAssert.True(otherSession.Assets.All(item => item.AssetKind != InteropAssetKind.Character),
            "A stored ID in another session must not become a synthetic fallback.");
        VerificationAssert.Equal(before, AssetContent(interop.Export(campaignRequest)),
            "Exporting another session must not add or overwrite stored records.");
        var roundTrip = interop.RoundTrip(new InteropRoundTripRequest(request, "test"));
        VerificationAssert.True(roundTrip.ProvenanceRoundTrip, "Real imported payloads must still round-trip.");
        VerificationAssert.Equal(before, AssetContent(interop.Export(campaignRequest)),
            "Round-trip must retain the real imported data.");

        var empty = new InteropExportService(ops);
        var emptyRequest = new InteropExportRequest("campaign-empty");
        var initial = AssetContent(empty.Export(emptyRequest));
        empty.Export(emptyRequest with { SessionId = "transient-session" });
        VerificationAssert.Equal(initial, AssetContent(empty.Export(emptyRequest)),
            "Fallback exports must not persist synthetic records, even in an empty store.");
    }

    private static string AssetContent(InteropExportPackage package) => JsonSerializer.Serialize(
        package.Assets.Select(item => new { item.AssetKind, item.AssetId, item.DisplayName, item.PayloadJson }).ToArray());

}
