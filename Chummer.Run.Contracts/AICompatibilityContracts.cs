using System.ComponentModel.DataAnnotations;
using Chummer.Run.Contracts.Media;
using Chummer.Run.Contracts.Registry;
using CanonicalTranscriptionProvider = Chummer.Run.Contracts.Transcription.ITranscriptionProvider;
using CanonicalTranscriptionRequest = Chummer.Run.Contracts.Transcription.TranscriptionRequest;
using CanonicalTranscriptionResult = Chummer.Run.Contracts.Transcription.TranscriptionResult;
using CanonicalTranscriptionWarning = Chummer.Run.Contracts.Transcription.TranscriptionWarning;

namespace Chummer.Run.Contracts.AI;

[Obsolete("Use Chummer.Run.Contracts.Media.PortraitForgeRequest.")]
public sealed record PortraitForgeRequest(
    string EntityId,
    string Style,
    string? Notes = null,
    bool AllowUnderscover = false,
    string? RerollOfPortraitId = null);

[Obsolete("Use Chummer.Run.Contracts.Media.PortraitVariant.")]
public sealed record PortraitVariant(
    string Variant,
    string JobId,
    string? AssetId,
    string PromptLineage,
    string? StyleToken = null,
    AssetApprovalState ApprovalState = AssetApprovalState.Draft,
    AssetRetentionState RetentionState = AssetRetentionState.ApprovalPending,
    bool IsCanonical = false);

[Obsolete("Use Chummer.Run.Contracts.Media.PortraitReviewRecord.")]
public sealed record PortraitReviewRecord(
    string Action,
    string Variant,
    string? AssetId,
    string Actor,
    DateTimeOffset AtUtc,
    string? Notes = null,
    string? PreviousCanonicalPortraitId = null,
    string? ResultingCanonicalPortraitId = null);

[Obsolete("Use Chummer.Run.Contracts.Media.PortraitApprovalRequest.")]
public sealed record PortraitApprovalRequest(
    string Variant,
    string ApprovedBy,
    string? Notes = null,
    bool PinCanonical = true);

[Obsolete("Use Chummer.Run.Contracts.Media.PortraitForgeResult.")]
public sealed record PortraitForgeResult(
    string PortraitDraftId,
    string PortraitIdentityId,
    string EntityId,
    string? CanonicalPortraitId,
    string DraftState,
    IReadOnlyList<PortraitVariant> Variants,
    TimeSpan? CacheTtl,
    double Confidence,
    DateTimeOffset CreatedAtUtc,
    string? RerollOfPortraitId = null,
    string? RerollRootPortraitId = null,
    int RerollDepth = 0,
    IReadOnlyList<PortraitReviewRecord>? ReviewHistory = null);

[Obsolete("Use Chummer.Run.Contracts.Media.AssetStorageClass.")]
public enum AssetStorageClass
{
    ObjectStorage,
    LongTermObjectStorage
}

[Obsolete("Use Chummer.Run.Contracts.Media.AssetApprovalState.")]
public enum AssetApprovalState
{
    Draft,
    Approved,
    Rejected
}

[Obsolete("Use Chummer.Run.Contracts.Media.AssetRetentionState.")]
public enum AssetRetentionState
{
    CacheOnly,
    ApprovalPending,
    Persisted,
    Pinned,
    Rejected,
    Expired
}

[Obsolete("Use Chummer.Run.Contracts.Media.AssetLifecyclePolicy.")]
public sealed record AssetLifecyclePolicy(
    TimeSpan CacheTtl,
    bool LongTermCache,
    int MaxBytes,
    bool RequiresApproval = false,
    bool PersistOnApproval = false,
    AssetStorageClass StorageClass = AssetStorageClass.ObjectStorage,
    bool AllowPersistentPinning = true);

[Obsolete("Use Chummer.Run.Contracts.Media.AssetCatalogItem.")]
public sealed record AssetCatalogItem(
    string AssetId,
    string Url,
    string Category,
    string Version,
    string? Source,
    AssetLifecyclePolicy? Policy,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    string? StorageKey = null,
    AssetStorageClass StorageClass = AssetStorageClass.ObjectStorage,
    AssetApprovalState ApprovalState = AssetApprovalState.Draft,
    AssetRetentionState RetentionState = AssetRetentionState.CacheOnly,
    bool IsPinned = false,
    int CacheHitCount = 0,
    DateTimeOffset? LastAccessedAtUtc = null,
    DateTimeOffset? ApprovedAtUtc = null);

[Obsolete("Use Chummer.Run.Contracts.Media.AssetRenderResult.")]
public sealed record AssetRenderResult(
    string AssetId,
    string Url,
    AssetLifecyclePolicy? Policy = null,
    AssetApprovalState ApprovalState = AssetApprovalState.Draft,
    AssetRetentionState RetentionState = AssetRetentionState.CacheOnly,
    string? StorageKey = null,
    AssetStorageClass StorageClass = AssetStorageClass.ObjectStorage,
    bool CacheReused = false);

[Obsolete("Use Chummer.Run.Contracts.Media.AssetLifecycleMutationRequest.")]
public sealed record AssetLifecycleMutationRequest(
    AssetApprovalState? ApprovalState = null,
    bool? Pin = null,
    bool? Persist = null,
    string? Reason = null);

[Obsolete("Use Chummer.Run.Contracts.Media.AssetLifecycleSweepResult.")]
public sealed record AssetLifecycleSweepResult(
    int ExpiredAssetCount,
    int ActiveAssetCount,
    DateTimeOffset SweptAtUtc);

[Obsolete("Use Chummer.Run.Contracts.Media.MediaRenderJobType.")]
public enum MediaRenderJobType
{
    PortraitVariant,
    NewsBriefVideo,
    RouteCinemaPreview,
    RouteCinemaVideo,
    NpcMessageVideo,
    PacketPreview,
    PacketPdf,
    PacketThumbnail
}

[Obsolete("Use Chummer.Run.Contracts.Media.MediaRenderJobState.")]
public enum MediaRenderJobState
{
    Queued,
    Running,
    Succeeded,
    Failed,
    Expired
}

[Obsolete("Use Chummer.Run.Contracts.Media.MediaRenderJobEnqueueRequest.")]
public sealed record MediaRenderJobEnqueueRequest(
    MediaRenderJobType JobType,
    string DeduplicationKey,
    string Category,
    string Payload,
    string Source,
    TimeSpan? CacheTtl = null,
    int MaxBytes = 0,
    bool RequiresApproval = false,
    bool PersistOnApproval = false,
    bool AllowPersistentPinning = true);

[Obsolete("Use Chummer.Run.Contracts.Media.MediaRenderJobStatus.")]
public sealed record MediaRenderJobStatus(
    string JobId,
    MediaRenderJobType JobType,
    MediaRenderJobState State,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? AssetId,
    TimeSpan? CacheTtl,
    string? Error);

[Obsolete("Use Chummer.Run.Contracts.Media.PacketFactoryRequest.")]
public sealed record PacketFactoryRequest(
    string Title,
    string Subject,
    string? SceneId = null,
    IReadOnlyList<string>? References = null,
    IReadOnlyList<PacketAttachmentRequest>? Attachments = null);

[Obsolete("Use Chummer.Run.Contracts.Media.PacketArtifactRole.")]
public enum PacketArtifactRole
{
    Preview,
    Pdf,
    Thumbnail
}

[Obsolete("Use Chummer.Run.Contracts.Media.PacketAttachmentTargetKind.")]
public enum PacketAttachmentTargetKind
{
    Campaign,
    Message,
    Export
}

[Obsolete("Use Chummer.Run.Contracts.Media.PacketArtifactHandle.")]
public sealed record PacketArtifactHandle(
    PacketArtifactRole Role,
    string Category,
    string JobId,
    MediaRenderJobState JobState,
    string? AssetId = null,
    TimeSpan? CacheTtl = null);

[Obsolete("Use Chummer.Run.Contracts.Media.PacketAttachmentRequest.")]
public sealed record PacketAttachmentRequest(
    PacketAttachmentTargetKind TargetKind,
    string TargetId,
    string? TargetLabel = null);

[Obsolete("Use Chummer.Run.Contracts.Media.PacketAttachmentBatchRequest.")]
public sealed record PacketAttachmentBatchRequest(
    IReadOnlyList<PacketAttachmentRequest> Attachments);

[Obsolete("Use Chummer.Run.Contracts.Media.PacketAttachmentRecord.")]
public sealed record PacketAttachmentRecord(
    string AttachmentId,
    string PacketId,
    PacketAttachmentTargetKind TargetKind,
    string TargetId,
    string? TargetLabel,
    DateTimeOffset AttachedAtUtc,
    IReadOnlyList<PacketArtifactHandle> Artifacts);

[Obsolete("Use Chummer.Run.Contracts.Media.PacketFactoryResult.")]
public sealed record PacketFactoryResult(
    string PacketId,
    string Title,
    string Subject,
    string Html,
    string? PreviewAssetId,
    string? PdfAssetId = null,
    string? ThumbnailAssetId = null,
    IReadOnlyList<PacketArtifactHandle>? Artifacts = null,
    IReadOnlyList<PacketAttachmentRecord>? Attachments = null,
    IReadOnlyList<string>? Evidence = null);

[Obsolete("Use Chummer.Run.Contracts.Media.RouteCinemaRequest.")]
public sealed record RouteCinemaRequest(
    string CampaignId,
    string SourceNode,
    string TargetNode,
    string SceneContext);

[Obsolete("Use Chummer.Run.Contracts.Media.RouteCinemaArtifactRole.")]
public enum RouteCinemaArtifactRole
{
    Preview,
    Video
}

[Obsolete("Use Chummer.Run.Contracts.Media.RouteCinemaArtifactHandle.")]
public sealed record RouteCinemaArtifactHandle(
    RouteCinemaArtifactRole Role,
    string Category,
    string JobId,
    MediaRenderJobState JobState,
    string? AssetId = null,
    TimeSpan? CacheTtl = null);

[Obsolete("Use Chummer.Run.Contracts.Media.RouteCinemaResult.")]
public sealed record RouteCinemaResult(
    string RouteCinemaId,
    string CampaignId,
    string SourceNode,
    string TargetNode,
    string SceneContext,
    IReadOnlyList<string> Waypoints,
    IReadOnlyList<string> WaypointScript,
    string TravelSummary,
    string ProjectionFingerprint,
    AssetApprovalState ApprovalState,
    AssetRetentionState RetentionState,
    string ReviewState,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    string? PreviewAssetId,
    string? RouteVideoAssetId,
    string PreviewJobId,
    MediaRenderJobState PreviewJobState,
    string RouteVideoJobId,
    MediaRenderJobState RouteVideoJobState,
    IReadOnlyList<RouteCinemaArtifactHandle> Artifacts,
    TimeSpan? CacheTtl);

[Obsolete("Use Chummer.Run.Contracts.Media.NewsItem.")]
public sealed record NewsItem(
    string Title,
    string Source,
    string Summary,
    string Url);

[Obsolete("Use Chummer.Run.Contracts.Media.NewsFact.")]
public sealed record NewsFact(
    string FactId,
    string Category,
    string Summary,
    IReadOnlyList<SessionMemoryEvidence> Evidence);

[Obsolete("Use Chummer.Run.Contracts.Media.NewsBriefRequest.")]
public sealed record NewsBriefRequest(
    string CampaignId,
    string? SessionId = null,
    string? SceneId = null,
    string? SceneRevision = null,
    string? Transcript = null,
    string? Notes = null,
    IReadOnlyList<string>? ApprovedNotes = null,
    IReadOnlyList<string>? PlayerMessages = null,
    IReadOnlyList<NewsItem>? SeedItems = null,
    bool IncludeVideo = true);

[Obsolete("Use Chummer.Run.Contracts.Media.NewsBriefResult.")]
public sealed record NewsBriefResult(
    string NewsBriefId,
    string CampaignId,
    string? SessionId,
    string? SceneId,
    string? SceneRevision,
    string ShortRecap,
    string LongRecap,
    string InUniverseBulletin,
    string FalloutSummary,
    IReadOnlyList<NewsFact> Facts,
    string RecapAssetId,
    AssetApprovalState ApprovalState,
    AssetRetentionState RetentionState,
    string ProjectionFingerprint,
    string DeliveryState,
    IReadOnlyList<string> DeliveryMessageIds,
    DateTimeOffset GeneratedAtUtc,
    string? VideoAssetId = null,
    string? VideoJobId = null,
    MediaRenderJobState? VideoJobState = null);

[Obsolete("Use Chummer.Run.Contracts.Media.NewsBriefDeliveryRequest.")]
public sealed record NewsBriefDeliveryRequest(
    string SessionId,
    string SceneId,
    string SceneRevision,
    string RequestedBy,
    string Channel = "players",
    bool Archive = true,
    string? ApprovalState = null,
    string? Notes = null);

[Obsolete("Use Chummer.Run.Contracts.Media.NewsBriefDeliveryResult.")]
public sealed record NewsBriefDeliveryResult(
    string NewsBriefId,
    string Outcome,
    string ApprovalState,
    string DeliveryState,
    IReadOnlyList<DeliveryOutboxMessage> Messages);

[Obsolete("Use Chummer.Run.Contracts.Media.ShadowfeedRequest.")]
public sealed record ShadowfeedRequest(
    string CampaignId,
    string SceneId,
    string? Region,
    string? District,
    IReadOnlyList<string>? Hooks = null,
    string? PersonaStyle = null);

[Obsolete("Use Chummer.Run.Contracts.Media.ShadowfeedResult.")]
public sealed record ShadowfeedResult(
    string CampaignId,
    string SceneId,
    string Region,
    string District,
    IReadOnlyList<string> Headline,
    IReadOnlyList<string> RumorFeed,
    IReadOnlyList<string> PoliceChatter,
    IReadOnlyList<string> MatrixPosts,
    string? ApprovedPayloadAssetId);

[Obsolete("Use Chummer.Run.Contracts.Media.NpcVideoMessageRequest.")]
public sealed record NpcVideoMessageRequest(
    string SessionId,
    string SceneId,
    string NpcId,
    string MessageText,
    string? Style = null);

[Obsolete("Use Chummer.Run.Contracts.Media.NpcVideoMessageResult.")]
public sealed record NpcVideoMessageResult(
    string MessageId,
    string SessionId,
    string SceneId,
    string NpcId,
    string? VideoAssetId,
    string VideoJobId,
    MediaRenderJobState VideoJobState,
    string Script,
    double Confidence,
    TimeSpan? CacheTtl,
    AssetApprovalState ApprovalState,
    AssetRetentionState RetentionState,
    string PublishState,
    IReadOnlyList<string> PublishedMessageIds,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ExpiresAtUtc);

[Obsolete("Use Chummer.Run.Contracts.Media.NpcVideoMessagePublishRequest.")]
public sealed record NpcVideoMessagePublishRequest(
    string SessionId,
    string SceneId,
    string SceneRevision,
    string RequestedBy,
    IReadOnlyList<string>? Surfaces = null,
    bool Archive = true,
    string? ApprovalState = null,
    string? Notes = null);

[Obsolete("Use Chummer.Run.Contracts.Media.NpcVideoMessagePublishResult.")]
public sealed record NpcVideoMessagePublishResult(
    string MessageId,
    string Outcome,
    string ApprovalState,
    string PublishState,
    IReadOnlyList<DeliveryOutboxMessage> Messages);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubArtifactCreateRequest.")]
public sealed record HubProjectRequest(
    string Name,
    string Type,
    string Version,
    string Owner);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubArtifactMetadata or Chummer.Run.Contracts.Registry.RegistryProjectionResponse.")]
public sealed record HubArtifactResponse(
    string Id,
    string Name,
    string Type,
    string Version,
    string State);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubInstallEvent.")]
public sealed record HubInstallEvent(
    string ArtifactId,
    string UserId,
    DateTimeOffset InstalledAtUtc,
    bool ActiveRuntimeRef);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubReviewRequest.")]
public sealed record HubReviewRequest(
    string ArtifactId,
    int Score,
    string? Comment = null);

[Obsolete("Use Chummer.Run.Contracts.Registry.HubReviewResponse.")]
public sealed record HubReviewResponse(
    string ArtifactId,
    double AverageScore,
    int ReviewCount);

[Obsolete("Use Chummer.Run.Contracts.Transcription.TranscriptionRequest.")]
public sealed record TranscriptionRequest(
    [property: Required(AllowEmptyStrings = false), StringLength(2048)] string Source,
    string? MimeType,
    string? LanguageHint,
    bool PreserveSpeakerTurns);

[Obsolete("Use Chummer.Run.Contracts.Transcription.TranscriptionWarning.")]
public sealed record TranscriptionWarning(
    string Code,
    string Message);

[Obsolete("Use Chummer.Run.Contracts.Transcription.TranscriptionResult.")]
public sealed record TranscriptionResult(
    bool Accepted,
    string Transcript,
    double Confidence,
    IReadOnlyList<TranscriptionWarning> Warnings);

[Obsolete("Use Chummer.Run.Contracts.Transcription.ITranscriptionProvider through LegacyTranscriptionProviderAdapter when a legacy AI namespace dependency still exists.")]
public interface ITranscriptionProvider
{
    Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request,
        CancellationToken cancellationToken = default);
}

#pragma warning disable CS0618
public sealed class LegacyTranscriptionProviderAdapter : ITranscriptionProvider
{
    private readonly CanonicalTranscriptionProvider _inner;

    public LegacyTranscriptionProviderAdapter(CanonicalTranscriptionProvider inner)
    {
        _inner = inner;
    }

    public async Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _inner.TranscribeAsync(
            new CanonicalTranscriptionRequest(request.Source, request.MimeType, request.LanguageHint, request.PreserveSpeakerTurns),
            cancellationToken).ConfigureAwait(false);

        return new TranscriptionResult(
            result.Accepted,
            result.Transcript,
            result.Confidence,
            result.Warnings.Select(static warning => new TranscriptionWarning(warning.Code, warning.Message)).ToArray());
    }
}
#pragma warning restore CS0618
