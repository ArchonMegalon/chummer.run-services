using System.Collections.Immutable;

namespace Chummer.Run.Contracts.AI;

public enum AiProvider
{
    AiMagicx,
    OneMinAi,
    BrowserAct,
    ChatPlayground,
    PromptingSystems,
    MarkupGo,
    PeekShot
}

public enum InterruptionLevel
{
    Off,
    Low,
    Tactical,
    Narrative,
    High
}

public sealed record ProviderRouteRequest(
    string Purpose,
    string Prompt,
    bool StructuredOutput,
    int MaxTokens,
    string? SessionId = null,
    string? PreferredProvider = null,
    double Temperature = 0.25);

public sealed record ProviderRouteDecision(
    AiProvider Provider,
    string Reason,
    bool FallbackUsed);

public sealed record GatewayExecutionResult(
    string RequestId,
    AiProvider Provider,
    string Output,
    string? SourceTrace,
    DateTimeOffset ExecutedAtUtc);

public sealed record GatewayInvocation(
    ProviderRouteRequest Request,
    ProviderRouteDecision Decision,
    string? Output,
    bool Success,
    string? Error);

public sealed record ProviderDescriptor(
    string Id,
    string DisplayName,
    bool Enabled,
    bool PrimaryForTooling);

public sealed record PromptTemplate(
    string Name,
    string Version,
    string Persona,
    string Content,
    string? PersonaNote = null);

public sealed record PromptRenderRequest(
    string TemplateName,
    string Inputs,
    string Version = "latest");

public sealed record PromptRenderResult(
    string TemplateName,
    string Version,
    string RenderedText);

public sealed record ConversationAppendRequest(
    string Role,
    string Content);

public sealed record ConversationTurn(
    string Role,
    string Content,
    DateTimeOffset AtUtc);

public sealed record ConversationAppendResult(
    string SessionId,
    int TotalTurns);

public sealed record BudgetLimit(
    int TokensPerMinute,
    int RequestsPerMinute,
    int ConcurrentCap);

public sealed record BudgetCheckRequest(
    string SessionId,
    int EstimatedTokens,
    AiProvider Provider);

public sealed record BudgetCheckResult(
    bool Allowed,
    string? RejectedReason);

public sealed record EvaluationRequest(
    string RequestId,
    string Provider,
    string Prompt,
    string Response,
    int Rating,
    string? Notes);

public sealed record EvaluationResult(
    string RequestId,
    bool Accepted,
    IReadOnlyList<string> Flags);

public sealed record SpiderObservation(
    string SessionId,
    string Source,
    string Payload,
    DateTimeOffset ObservedAtUtc);

public sealed record FastSignal(
    string SessionId,
    string Signal,
    int Confidence,
    bool Escalate);

public sealed record PolicyDecision(
    string SessionId,
    string Action,
    InterruptionLevel InterruptionLevel,
    string Rationale,
    bool ShouldDeliver,
    TimeSpan? ExpireAfter = null);

public sealed record PersonaMemoryQuery(
    string SessionId,
    string? SceneId = null,
    int TopK = 4);

public sealed record PersonaMemoryItem(
    string Key,
    string Value,
    double RelevanceScore);

public sealed record DeliveryOutboxMessage(
    string Id,
    string SessionId,
    string SceneId,
    string SceneRevision,
    string Channel,
    string ApprovalState,
    string AutonomyMode,
    string Content,
    DateTimeOffset EnqueuedAtUtc,
    TimeSpan? StaleAfter = null);

public sealed record SessionOverlayEventDto(
    string SessionId,
    string SceneId,
    string EventType,
    string Payload,
    DateTimeOffset AtUtc,
    string EventId);

public sealed record SessionDeltaProjection(
    string SessionId,
    string SceneId,
    int Version,
    IReadOnlyList<SessionOverlayEventDto> Events);

public sealed record SessionRuntimeBundleResponse(
    string SessionId,
    string SceneId,
    string BundleVersion,
    bool Ready);

public sealed record GatewayStatus(
    bool Enabled,
    bool DryRunOnly,
    int ActiveConversations,
    IReadOnlyList<ProviderDescriptor> RegisteredProviders,
    IReadOnlyList<PromptTemplate> PromptTemplates,
    IReadOnlyList<GatewayBudgetStatus> BudgetStatuses,
    DateTimeOffset UtcNow);

public sealed record GatewayBudgetStatus(
    string RouteType,
    string SessionId,
    int MonthlyAllowance,
    int MonthlyUsed,
    int BurstAllowancePerMinute,
    int BurstUsedThisMinute,
    bool OverMonthly,
    bool OverBurst);

public sealed record GatewayRoutePreview(
    ProviderRouteRequest Request,
    ProviderRouteDecision Decision,
    bool EstimatedAllowed,
    string Reason);

public sealed record PortraitForgeRequest(
    string EntityId,
    string Style,
    string? Notes = null,
    bool AllowUnderscover = false);

public sealed record PortraitVariant(
    string Variant,
    string AssetId,
    string PromptLineage,
    string? StyleToken = null);

public sealed record PortraitForgeResult(
    string EntityId,
    string CanonicalPortraitId,
    IReadOnlyList<PortraitVariant> Variants,
    TimeSpan? CacheTtl,
    double Confidence);

public sealed record AssetLifecyclePolicy(
    TimeSpan CacheTtl,
    bool LongTermCache,
    int MaxBytes);

public sealed record AssetCatalogItem(
    string AssetId,
    string Url,
    string Category,
    string Version,
    string? Source,
    AssetLifecyclePolicy? Policy,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ExpiresAtUtc);

public sealed record AssetRenderResult(
    string AssetId,
    string Url,
    AssetLifecyclePolicy? Policy = null);

public enum MediaRenderJobType
{
    NewsBriefVideo,
    RouteCinemaVideo,
    NpcMessageVideo
}

public enum MediaRenderJobState
{
    Queued,
    Running,
    Succeeded,
    Failed,
    Expired
}

public sealed record MediaRenderJobEnqueueRequest(
    MediaRenderJobType JobType,
    string DeduplicationKey,
    string Category,
    string Payload,
    string Source,
    TimeSpan? CacheTtl = null,
    int MaxBytes = 0);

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

public sealed record PacketFactoryRequest(
    string Title,
    string Subject,
    string? SceneId = null,
    IReadOnlyList<string>? References = null);

public sealed record PacketFactoryResult(
    string PacketId,
    string Title,
    string Subject,
    string Html,
    string PreviewAssetId,
    string? PdfAssetId = null,
    IReadOnlyList<string>? Evidence = null);

public sealed record RouteCinemaRequest(
    string CampaignId,
    string SourceNode,
    string TargetNode,
    string SceneContext);

public sealed record RouteCinemaResult(
    string CampaignId,
    string SourceNode,
    string TargetNode,
    string SceneContext,
    IReadOnlyList<string> Waypoints,
    IReadOnlyList<string> WaypointScript,
    string? RouteVideoAssetId,
    string RouteVideoJobId,
    MediaRenderJobState RouteVideoJobState,
    TimeSpan? CacheTtl);

public sealed record NewsItem(
    string Title,
    string Source,
    string Summary,
    string Url);

public sealed record NewsBriefRequest(
    string CampaignId,
    IReadOnlyList<NewsItem>? SeedItems = null);

public sealed record NewsBriefResult(
    string CampaignId,
    string ShortRecap,
    string LongRecap,
    string InUniverseBulletin,
    string? VideoAssetId,
    string VideoJobId,
    MediaRenderJobState VideoJobState);

public sealed record ShadowfeedRequest(
    string CampaignId,
    string SceneId,
    string? Region,
    string? District,
    IReadOnlyList<string>? Hooks = null,
    string? PersonaStyle = null);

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

public sealed record NpcVideoMessageRequest(
    string SessionId,
    string SceneId,
    string NpcId,
    string MessageText,
    string? Style = null);

public sealed record NpcVideoMessageResult(
    string SessionId,
    string SceneId,
    string NpcId,
    string? VideoAssetId,
    string VideoJobId,
    MediaRenderJobState VideoJobState,
    string Script,
    double Confidence,
    TimeSpan? CacheTtl);

public sealed record RuntimeDocQuery(
    string Query,
    string Context,
    int MaxResults = 5);

public sealed record RuntimeDocResult(
    string Query,
    IReadOnlyList<string> Matches,
    string? Evidence);

public sealed record HubProjectRequest(
    string Name,
    string Type,
    string Version,
    string Owner);

public sealed record HubArtifactResponse(
    string Id,
    string Name,
    string Type,
    string Version,
    string State);

public sealed record HubInstallEvent(
    string ArtifactId,
    string UserId,
    DateTimeOffset InstalledAtUtc,
    bool ActiveRuntimeRef);

public sealed record HubReviewRequest(
    string ArtifactId,
    int Score,
    string? Comment = null);

public sealed record HubReviewResponse(
    string ArtifactId,
    double AverageScore,
    int ReviewCount);

public sealed record GatewayConversationRequest(
    string SessionId,
    string RouteType,
    string Prompt,
    string? RuntimeFingerprint = null,
    bool Structured = false,
    int MaxTokens = 600);

public sealed record GatewayConversationResult(
    string SessionId,
    string RouteType,
    string RouteDecisionProvider,
    string Response,
    bool Delivered,
    IReadOnlyList<string>? Evidence = null);

public sealed record DeliveryOutboxCreateRequest(
    string SessionId,
    string SceneId,
    string SceneRevision,
    string Channel,
    string Content,
    string ApprovalState,
    string AutonomyMode,
    TimeSpan? Ttl = null,
    DateTimeOffset? SceneStartedAtUtc = null);

public sealed record SessionMemoryDraftRequest(
    string SessionId,
    string? SceneId = null,
    string? Notes = null,
    string? Transcript = null,
    IReadOnlyList<string>? PlayerMessages = null);

public sealed record SessionMemoryDraftResult(
    string SessionId,
    string? SceneId,
    string Recap,
    IReadOnlyList<string> UnresolvedHooks,
    IReadOnlyList<string> TimelineDrafts,
    IReadOnlyList<string> RelationshipChanges,
    double Confidence,
    DateTimeOffset GeneratedAtUtc);

public sealed record PersonaMemoryCard(
    string PersonaId,
    string StaticCard,
    string RelationshipState,
    string EpisodicMemory,
    string HiddenPlotMemory,
    DateTimeOffset UpdatedAtUtc);

public sealed record PersonaMemoryResult(
    string PersonaId,
    IReadOnlyList<PersonaMemoryCard> Cards,
    int Retrieved);

public sealed record LoreChunk(
    string ChunkId,
    string Source,
    string Jurisdiction,
    string District,
    string TopicTags,
    string CampaignScope,
    string PackProfileLinkage,
    string Content);

public sealed record LoreIngestionRequest(
    string ChunkId,
    string Source,
    string Jurisdiction,
    string District,
    string TopicTags,
    string CampaignScope,
    string PackProfileLinkage,
    string Content);

public sealed record LoreSearchRequest(
    string? District = null,
    string? TopicTag = null,
    string? CampaignScope = null,
    int MaxItems = 5);

public sealed record LoreSearchResult(
    string Query,
    IReadOnlyList<LoreChunk> Chunks,
    DateTimeOffset GeneratedAtUtc);
