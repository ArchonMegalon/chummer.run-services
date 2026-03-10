using System.Reflection;
using MediaAssetApprovalState = Chummer.Media.Contracts.AssetApprovalState;
using MediaAssetLifecyclePolicy = Chummer.Media.Contracts.AssetLifecyclePolicy;
using MediaMediaRenderJobState = Chummer.Media.Contracts.MediaRenderJobState;
using MediaMediaRenderJobStatus = Chummer.Media.Contracts.MediaRenderJobStatus;
using MediaNewsBriefResult = Chummer.Run.Contracts.Media.NewsBriefResult;
using MediaNpcVideoMessageResult = Chummer.Run.Contracts.Media.NpcVideoMessageResult;
using MediaPacketFactoryResult = Chummer.Run.Contracts.Media.PacketFactoryResult;
using MediaPortraitForgeRequest = Chummer.Run.Contracts.Media.PortraitForgeRequest;
using MediaPortraitVariant = Chummer.Run.Contracts.Media.PortraitVariant;
using RegistryHubInstallEvent = Chummer.Run.Contracts.Registry.HubInstallEvent;
using RegistryHubReviewRequest = Chummer.Run.Contracts.Registry.HubReviewRequest;
using RegistryHubReviewResponse = Chummer.Run.Contracts.Registry.HubReviewResponse;
using RunDocsContracts = Chummer.Run.Contracts.Docs;
using RunGatewayContracts = Chummer.Run.Contracts.Gateway;
using RunMemoryContracts = Chummer.Run.Contracts.Memory;
using RunRelayContracts = Chummer.Run.Contracts.Relay;
using RunSpiderContracts = Chummer.Run.Contracts.Spider;
using RunAiContracts = Chummer.Run.Contracts.AI;

namespace RunServicesVerification;

internal static class CompatibilityVerification
{
    public static void Run()
    {
        VerifyRelayCompatibilityDefaults();
        VerifyHostedCanonicalShapes();
        VerifyLegacyAiCompatibilityShapes();
        VerifyMediaCompatibilityShapes();
        VerifyRegistryCompatibilityShapes();
    }

    private static void VerifyRelayCompatibilityDefaults()
    {
        var bundle = new RunAiContracts.SessionRuntimeBundleResponse(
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
        var delta = new RunAiContracts.SessionDeltaProjection(
            SessionId: "session-1",
            SceneId: "scene-1",
            Version: 3,
            ProjectionFingerprint: "fingerprint",
            GeneratedAtUtc: DateTimeOffset.Parse("2026-03-09T12:00:00+00:00"),
            Events:
            [
                new RunAiContracts.SessionEventEnvelope(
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

    private static void VerifyHostedCanonicalShapes()
    {
        AssertEquivalentShape(typeof(SubmitObservationRequest), typeof(RunGatewayContracts.SubmitObservationRequest));
        AssertEquivalentShape(typeof(ProviderRouteRequest), typeof(RunGatewayContracts.ProviderRouteRequest));
        AssertEquivalentShape(typeof(PromptTemplate), typeof(RunGatewayContracts.PromptTemplate));
        AssertEquivalentShape(typeof(GatewayStatus), typeof(RunGatewayContracts.GatewayStatus));
        AssertEquivalentShape(typeof(SessionEventEnvelope), typeof(RunRelayContracts.SessionEventEnvelope));
        AssertEquivalentShape(typeof(SessionRuntimeBundleDto), typeof(RunRelayContracts.SessionRuntimeBundleDto));
        AssertEquivalentShape(typeof(SessionMemoryDraftRequest), typeof(RunMemoryContracts.SessionMemoryDraftRequest));
        AssertEquivalentShape(typeof(PersonaMemoryResult), typeof(RunMemoryContracts.PersonaMemoryResult));
        AssertEquivalentShape(typeof(SpiderObservation), typeof(RunSpiderContracts.SpiderObservation));
        AssertEquivalentShape(typeof(PolicyDecision), typeof(RunSpiderContracts.PolicyDecision));
        AssertEquivalentShape(typeof(RuntimeDocQuery), typeof(RunDocsContracts.RuntimeDocQuery));

        VerificationAssert.True(
            Enum.GetNames(typeof(AiProvider)).SequenceEqual(Enum.GetNames(typeof(RunGatewayContracts.AiProvider)), StringComparer.Ordinal),
            "Gateway provider enums should remain aligned.");
        VerificationAssert.True(
            Enum.GetNames(typeof(PromptGroundingKind)).SequenceEqual(Enum.GetNames(typeof(RunGatewayContracts.PromptGroundingKind)), StringComparer.Ordinal),
            "Gateway grounding enums should remain aligned.");
        VerificationAssert.True(
            Enum.GetNames(typeof(InterruptionLevel)).SequenceEqual(Enum.GetNames(typeof(RunSpiderContracts.InterruptionLevel)), StringComparer.Ordinal),
            "Spider interruption enums should remain aligned.");
    }

    private static void VerifyLegacyAiCompatibilityShapes()
    {
        AssertEquivalentShape(typeof(RunGatewayContracts.SubmitObservationRequest), typeof(RunAiContracts.SubmitObservationRequest));
        AssertEquivalentShape(typeof(RunGatewayContracts.ProviderRouteRequest), typeof(RunAiContracts.ProviderRouteRequest));
        AssertEquivalentShape(typeof(RunGatewayContracts.PromptTemplate), typeof(RunAiContracts.PromptTemplate));
        AssertEquivalentShape(typeof(RunGatewayContracts.GatewayStatus), typeof(RunAiContracts.GatewayStatus));
        AssertEquivalentShape(typeof(RunRelayContracts.SessionEventEnvelope), typeof(RunAiContracts.SessionEventEnvelope));
        AssertEquivalentShape(typeof(RunRelayContracts.SessionRuntimeBundleDto), typeof(RunAiContracts.SessionRuntimeBundleDto));
        AssertEquivalentShape(typeof(RunMemoryContracts.SessionMemoryDraftRequest), typeof(RunAiContracts.SessionMemoryDraftRequest));
        AssertEquivalentShape(typeof(RunMemoryContracts.PersonaMemoryResult), typeof(RunAiContracts.PersonaMemoryResult));
        AssertEquivalentShape(typeof(RunSpiderContracts.SpiderObservation), typeof(RunAiContracts.SpiderObservation));
        AssertEquivalentShape(typeof(RunSpiderContracts.PolicyDecision), typeof(RunAiContracts.PolicyDecision));
        AssertEquivalentShape(typeof(RunDocsContracts.RuntimeDocQuery), typeof(RunAiContracts.RuntimeDocQuery));

        VerificationAssert.True(
            Enum.GetNames(typeof(RunGatewayContracts.AiProvider)).SequenceEqual(Enum.GetNames(typeof(RunAiContracts.AiProvider)), StringComparer.Ordinal),
            "Gateway provider compatibility enums should remain aligned.");
        VerificationAssert.True(
            Enum.GetNames(typeof(RunGatewayContracts.PromptGroundingKind)).SequenceEqual(Enum.GetNames(typeof(RunAiContracts.PromptGroundingKind)), StringComparer.Ordinal),
            "Gateway grounding compatibility enums should remain aligned.");
        VerificationAssert.True(
            Enum.GetNames(typeof(RunSpiderContracts.InterruptionLevel)).SequenceEqual(Enum.GetNames(typeof(RunAiContracts.InterruptionLevel)), StringComparer.Ordinal),
            "Spider interruption compatibility enums should remain aligned.");
    }

    private static void VerifyMediaCompatibilityShapes()
    {
        AssertEquivalentShape(typeof(MediaPortraitForgeRequest), typeof(RunAiContracts.PortraitForgeRequest));
        AssertEquivalentShape(typeof(MediaPortraitVariant), typeof(RunAiContracts.PortraitVariant));
        AssertEquivalentShape(typeof(MediaAssetLifecyclePolicy), typeof(RunAiContracts.AssetLifecyclePolicy));
        AssertEquivalentShape(typeof(MediaMediaRenderJobStatus), typeof(RunAiContracts.MediaRenderJobStatus));
        AssertEquivalentShape(typeof(MediaPacketFactoryResult), typeof(RunAiContracts.PacketFactoryResult));
        AssertEquivalentShape(typeof(MediaNewsBriefResult), typeof(RunAiContracts.NewsBriefResult));
        AssertEquivalentShape(typeof(MediaNpcVideoMessageResult), typeof(RunAiContracts.NpcVideoMessageResult));

        VerificationAssert.True(
            Enum.GetNames(typeof(MediaAssetApprovalState)).SequenceEqual(Enum.GetNames(typeof(RunAiContracts.AssetApprovalState)), StringComparer.Ordinal),
            "Approval state compatibility enums should remain aligned.");
        VerificationAssert.True(
            Enum.GetNames(typeof(MediaMediaRenderJobState)).SequenceEqual(Enum.GetNames(typeof(RunAiContracts.MediaRenderJobState)), StringComparer.Ordinal),
            "Media job compatibility enums should remain aligned.");
    }

    private static void VerifyRegistryCompatibilityShapes()
    {
        AssertEquivalentShape(typeof(RegistryHubInstallEvent), typeof(RunAiContracts.HubInstallEvent));
        AssertEquivalentShape(typeof(RegistryHubReviewRequest), typeof(RunAiContracts.HubReviewRequest));
        AssertEquivalentShape(typeof(RegistryHubReviewResponse), typeof(RunAiContracts.HubReviewResponse));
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
