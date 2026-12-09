using Chummer.Run.AI.Services.Interop;
using Chummer.Run.Contracts.Interop;

namespace RunServicesVerification;

internal static class InteropReplacementVerification
{
    public static void Run(IInteropExportService interop)
    {
        foreach (var defect in new[] { "hash", "family", "schema" })
        {
            var campaign = $"replacement-{defect}";
            var exportRequest = new InteropExportRequest(campaign, "session-replacement");
            var package = interop.Export(exportRequest);
            var retained = package.Assets[0] with { AssetId = "retained-import" };
            interop.Import(new InteropImportRequest(package with { Assets = [retained] }, "test"));

            var valid = retained with { AssetId = "replacement-import" };
            var invalid = defect switch
            {
                "hash" => retained with { AssetId = "invalid-import", PayloadJson = retained.PayloadJson + " " },
                "family" => retained with { AssetId = "invalid-import", Provenance = retained.Provenance with { ContractFamily = "wrong" } },
                _ => retained with { AssetId = "invalid-import", Provenance = retained.Provenance with { SchemaVersion = "wrong" } }
            };
            var replacement = package with { Assets = [valid, invalid] };
            var rejected = interop.Import(new InteropImportRequest(replacement, "test", InteropImportMode.Replace));
            var afterRejected = interop.Export(exportRequest);

            VerificationAssert.True(afterRejected.Assets.Any(item => item.AssetId == retained.AssetId),
                $"Invalid replacement ({defect}) must preserve existing imported assets.");
            VerificationAssert.True(afterRejected.Assets.All(item => item.AssetId != valid.AssetId),
                $"Invalid replacement ({defect}) must not partially import valid assets.");
            VerificationAssert.Equal(0, rejected.ImportedCount, "An invalid replacement must import nothing.");
            VerificationAssert.Equal(2, rejected.RejectedCount, "An invalid replacement must reject the entire batch.");
            VerificationAssert.True(!rejected.ProvenanceRoundTrip, "Invalid replacement must not claim round-trip success.");

            var merged = interop.Import(new InteropImportRequest(replacement, "test", InteropImportMode.Merge));
            VerificationAssert.Equal(1, merged.ImportedCount, "Merge must retain per-asset acceptance.");
            VerificationAssert.Equal(1, merged.RejectedCount, "Merge must reject the invalid asset.");
            VerificationAssert.True(interop.Export(exportRequest).Assets.Any(item => item.AssetId == retained.AssetId),
                "Merge must preserve existing assets.");

            var accepted = interop.Import(new InteropImportRequest(package with { Assets = [valid] }, "test", InteropImportMode.Replace));
            var afterAccepted = interop.Export(exportRequest);
            VerificationAssert.Equal(1, accepted.ImportedCount, "Valid replacement must still import assets.");
            VerificationAssert.True(afterAccepted.Assets.Any(item => item.AssetId == valid.AssetId),
                "Valid replacement must store its new asset.");
            VerificationAssert.True(afterAccepted.Assets.All(item => item.AssetId != retained.AssetId),
                "Valid replacement must replace previous imported assets.");
        }
    }
}
