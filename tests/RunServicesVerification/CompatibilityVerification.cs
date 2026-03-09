using System.Reflection;
using Chummer.Run.Contracts.AI;
using MediaAssetApprovalState = Chummer.Run.Contracts.Media.AssetApprovalState;
using MediaAssetLifecyclePolicy = Chummer.Run.Contracts.Media.AssetLifecyclePolicy;
using MediaMediaRenderJobState = Chummer.Run.Contracts.Media.MediaRenderJobState;
using MediaMediaRenderJobStatus = Chummer.Run.Contracts.Media.MediaRenderJobStatus;
using MediaNewsBriefResult = Chummer.Run.Contracts.Media.NewsBriefResult;
using MediaNpcVideoMessageResult = Chummer.Run.Contracts.Media.NpcVideoMessageResult;
using MediaPacketFactoryResult = Chummer.Run.Contracts.Media.PacketFactoryResult;
using MediaPortraitForgeRequest = Chummer.Run.Contracts.Media.PortraitForgeRequest;
using MediaPortraitVariant = Chummer.Run.Contracts.Media.PortraitVariant;

namespace RunServicesVerification;

internal static class CompatibilityVerification
{
    public static void Run()
    {
        VerifyRelayCompatibilityDefaults();
        VerifyMediaCompatibilityShapes();
    }

    private static void VerifyRelayCompatibilityDefaults()
    {
        var bundle = new SessionRuntimeBundleResponse(
            SessionId: "session-1",
            SceneId: "scene-1",
            BundleVersion: "bundle-1",
            Ready: true,
            ProjectionVersion: 3,
            ProjectionFingerprint: "fingerprint",
            GeneratedAtUtc: DateTimeOffset.Parse("2026-03-09T12:00:00+00:00"),
            InvalidationSignals: ["ledger-update"],
            IncludedEventTypes: ["alarm-tripped"],
            OfflineCapable: true,
            CollaborationMode: "portable",
            SupportedExchangeFormats: ["foundry-json", "portable-cache"]);
        var delta = new SessionDeltaProjection(
            SessionId: "session-1",
            SceneId: "scene-1",
            Version: 3,
            ProjectionFingerprint: "fingerprint",
            GeneratedAtUtc: DateTimeOffset.Parse("2026-03-09T12:00:00+00:00"),
            Events:
            [
                new SessionEventEnvelope(
                    SessionId: "session-1",
                    SceneId: "scene-1",
                    EventType: "alarm-tripped",
                    Payload: "{}",
                    AtUtc: DateTimeOffset.Parse("2026-03-09T12:00:00+00:00"),
                    EventId: "evt-1")
            ]);

        VerificationAssert.Equal("runtime_dtos_vnext", bundle.ContractFamily, "Legacy runtime bundle shims should preserve the runtime contract family.");
        VerificationAssert.Equal("session-runtime-bundle", bundle.RuntimeDtoKind, "Legacy runtime bundle shims should preserve the DTO kind.");
        VerificationAssert.Equal("session_events_vnext", delta.ContractFamily, "Legacy relay projections should preserve the canonical relay family.");
    }

    private static void VerifyMediaCompatibilityShapes()
    {
        AssertEquivalentShape(typeof(MediaPortraitForgeRequest), typeof(Chummer.Run.Contracts.AI.PortraitForgeRequest));
        AssertEquivalentShape(typeof(MediaPortraitVariant), typeof(Chummer.Run.Contracts.AI.PortraitVariant));
        AssertEquivalentShape(typeof(MediaAssetLifecyclePolicy), typeof(Chummer.Run.Contracts.AI.AssetLifecyclePolicy));
        AssertEquivalentShape(typeof(MediaMediaRenderJobStatus), typeof(Chummer.Run.Contracts.AI.MediaRenderJobStatus));
        AssertEquivalentShape(typeof(MediaPacketFactoryResult), typeof(Chummer.Run.Contracts.AI.PacketFactoryResult));
        AssertEquivalentShape(typeof(MediaNewsBriefResult), typeof(Chummer.Run.Contracts.AI.NewsBriefResult));
        AssertEquivalentShape(typeof(MediaNpcVideoMessageResult), typeof(Chummer.Run.Contracts.AI.NpcVideoMessageResult));

        VerificationAssert.True(
            Enum.GetNames(typeof(MediaAssetApprovalState)).SequenceEqual(Enum.GetNames(typeof(Chummer.Run.Contracts.AI.AssetApprovalState)), StringComparer.Ordinal),
            "Approval state compatibility enums should remain aligned.");
        VerificationAssert.True(
            Enum.GetNames(typeof(MediaMediaRenderJobState)).SequenceEqual(Enum.GetNames(typeof(Chummer.Run.Contracts.AI.MediaRenderJobState)), StringComparer.Ordinal),
            "Media job compatibility enums should remain aligned.");
    }

    private static void AssertEquivalentShape(Type canonicalType, Type compatibilityType)
    {
        var canonicalMembers = canonicalType
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(static property => $"{property.Name}:{property.PropertyType.Name}")
            .OrderBy(static member => member, StringComparer.Ordinal)
            .ToArray();
        var compatibilityMembers = compatibilityType
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(static property => $"{property.Name}:{property.PropertyType.Name}")
            .OrderBy(static member => member, StringComparer.Ordinal)
            .ToArray();

        VerificationAssert.True(
            canonicalMembers.SequenceEqual(compatibilityMembers, StringComparer.Ordinal),
            $"Compatibility contract '{compatibilityType.Name}' must stay shape-compatible with '{canonicalType.Name}'.");
    }
}
