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

public enum PromptGroundingKind
{
    None,
    RuntimeFacts,
    LoreRetrieval,
    PersonaMemory,
    SessionLedger
}

public sealed record ProviderRouteRequest(
    string Purpose,
    string Prompt,
    bool StructuredOutput,
    int MaxTokens,
    string? SessionId = null,
    string? PreferredProvider = null,
    double Temperature = 0.25,
    PromptLineage? PromptLineage = null,
    AiProvider? RequiredProvider = null);

public sealed record ProviderRouteDecision(
    AiProvider Provider,
    string Reason,
    bool FallbackUsed,
    string Tier,
    string SelectedModel,
    string ReasoningEffort,
    double EstimatedCostUsd,
    string Policy);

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
    string? Error,
    PromptRenderResult? Prompt = null);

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
    string? PersonaNote = null,
    string Feature = "general",
    bool DraftOnly = true,
    PromptGroundingKind Grounding = PromptGroundingKind.None,
    IReadOnlyList<string>? Tags = null);

public sealed record PromptGroundingContext(
    string? RuntimeFingerprint = null,
    IReadOnlyList<string>? PackProfileIds = null,
    IReadOnlyList<string>? EvidencePointers = null,
    string? RetrievalScope = null,
    string? SceneId = null);

public sealed record PromptLineage(
    string TemplateName,
    string TemplateVersion,
    string Feature,
    string Persona,
    bool DraftOnly,
    PromptGroundingKind Grounding,
    PromptGroundingContext? GroundingContext,
    string PromptHash,
    DateTimeOffset RenderedAtUtc,
    IReadOnlyList<string> Tags);

public sealed record PromptRenderRequest(
    string TemplateName,
    string Inputs,
    string Version = "latest",
    PromptGroundingContext? GroundingContext = null,
    string? EvaluationLabel = null);

public sealed record PromptRenderResult(
    string TemplateName,
    string Version,
    string RenderedText,
    PromptLineage Lineage,
    bool MissingInputs,
    IReadOnlyList<string> UnresolvedPlaceholders);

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
    string? Notes,
    PromptLineage? PromptLineage = null,
    string? EvaluationSuiteId = null,
    string Evaluator = "human");

public sealed record EvaluationResult(
    string RequestId,
    bool Accepted,
    IReadOnlyList<string> Flags,
    PromptLineage? PromptLineage = null,
    string? EvaluationSuiteId = null,
    string Evaluator = "human");

public sealed record PromptEvaluationCase(
    string CaseId,
    string Label,
    string TemplateName,
    string Inputs,
    string ExpectedSignals,
    string Version = "latest",
    PromptGroundingContext? GroundingContext = null);

public sealed record PromptEvaluationRunRequest(
    string SuiteId,
    string TemplateName,
    string Version = "latest",
    string? PreferredProvider = null,
    bool StructuredOutput = true,
    int MaxTokens = 1200,
    IReadOnlyList<PromptEvaluationCase>? Cases = null);

public sealed record PromptEvaluationCaseResult(
    string CaseId,
    string Label,
    bool Passed,
    IReadOnlyList<string> Flags,
    PromptRenderResult Prompt,
    ProviderRouteDecision Decision,
    IReadOnlyList<string> MissingSignals);

public sealed record PromptEvaluationRunResult(
    string RunId,
    string SuiteId,
    string TemplateName,
    string TemplateVersion,
    bool Passed,
    int TotalCases,
    int PassedCases,
    DateTimeOffset ExecutedAtUtc,
    IReadOnlyList<PromptEvaluationCaseResult> Cases);

public sealed record SpiderObservation(
    string SessionId,
    string Source,
    string Payload,
    DateTimeOffset ObservedAtUtc,
    string? SceneId = null,
    string? SceneRevision = null);

public sealed record FastSignal(
    string SessionId,
    string Signal,
    int Confidence,
    bool Escalate);

public sealed record SpiderDeepAnalysis(
    string SessionId,
    string SceneId,
    string SceneRevision,
    string Summary,
    string RecommendedCardKind,
    string RecommendedCardTitle,
    InterruptionLevel RecommendedInterruptionLevel,
    IReadOnlyList<string> Tags,
    IReadOnlyList<SpiderTacticalAction> SuggestedActions,
    IReadOnlyList<EvidencePointer> Evidence,
    ProviderRouteDecision RouteDecision,
    PromptLineage? PromptLineage = null,
    string? ProviderOutput = null,
    IReadOnlyList<string>? FocusEventTypes = null);

public sealed record EvidencePointer(
    string Kind,
    string Reference,
    string Label,
    string? Source = null);

public sealed record SpiderTacticalAction(
    string ActionId,
    string Label,
    string Effect,
    string Semantic = "note",
    bool RequiresApproval = false,
    string DeliveryBehavior = "annotate",
    string? AuditEventType = null);

public sealed record SpiderActionExecutionState(
    string ActionId,
    string Status,
    string PerformedBy,
    DateTimeOffset ExecutedAtUtc,
    string Outcome,
    string? AuditEventId = null,
    string? Notes = null);

public sealed record PolicyDecision(
    string SessionId,
    string Action,
    InterruptionLevel InterruptionLevel,
    string Rationale,
    bool ShouldDeliver,
    TimeSpan? ExpireAfter = null,
    string CardKind = "note",
    string CardTitle = "",
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<SpiderTacticalAction>? SuggestedActions = null,
    IReadOnlyList<EvidencePointer>? Evidence = null,
    string DecisionTier = "fast",
    SpiderDeepAnalysis? DeepAnalysis = null);

public sealed record SpiderTacticalCard(
    string CardId,
    string SessionId,
    string SceneId,
    string SceneRevision,
    string CardKind,
    string Title,
    string Summary,
    InterruptionLevel InterruptionLevel,
    string Status,
    string ProjectionFingerprint,
    IReadOnlyList<string> Tags,
    IReadOnlyList<SpiderTacticalAction> Actions,
    IReadOnlyList<EvidencePointer> Evidence,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<SpiderActionExecutionState>? ActionExecutions = null,
    DateTimeOffset? StaleAfterUtc = null);

public sealed record PersonaMemoryQuery(
    string SessionId,
    string? SceneId = null,
    int TopK = 4,
    string? PersonaId = null,
    string? LocationId = null,
    string? Location = null,
    IReadOnlyList<string>? SessionContext = null);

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
    TimeSpan? StaleAfter = null,
    DateTimeOffset? HiddenUntilUtc = null,
    string ProjectionFingerprint = "empty",
    string CollaborationMode = "local-first",
    SpiderTacticalCard? Card = null);

public sealed record SessionEventEnvelope(
    string SessionId,
    string SceneId,
    string EventType,
    string Payload,
    DateTimeOffset AtUtc,
    string EventId,
    string? SceneRevision = null,
    string? IdempotencyKey = null,
    string ContractFamily = "session_events_vnext");

public sealed record SessionRelayConvergenceDiagnostics(
    string ContractFamily,
    int SubmittedEvents,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    string SceneIdentity,
    string ProjectionFingerprint,
    bool Converged,
    DateTimeOffset EvaluatedAtUtc);

public sealed record SessionRelayMergeResponse(
    string SessionId,
    string SceneId,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    SessionEventProjectionDto Projection,
    DateTimeOffset MergedAtUtc,
    SessionRelayConvergenceDiagnostics Diagnostics);

public sealed record SessionEventProjectionDto(
    string SessionId,
    string SceneId,
    int Version,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SessionEventEnvelope> Events,
    string ContractFamily = "session_events_vnext");

public sealed record SessionRuntimeBundleDto(
    string SessionId,
    string SceneId,
    string BundleVersion,
    bool Ready,
    int ProjectionVersion,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<string> InvalidationSignals,
    IReadOnlyList<string> IncludedEventTypes,
    bool OfflineCapable,
    string CollaborationMode,
    IReadOnlyList<string> SupportedExchangeFormats,
    string ContractFamily = "runtime_dtos_vnext",
    string RuntimeDtoKind = "session-runtime-bundle");

[Obsolete("Use SessionEventEnvelope from session_events_vnext.")]
public sealed record SessionOverlayEventDto(
    string SessionId,
    string SceneId,
    string EventType,
    string Payload,
    DateTimeOffset AtUtc,
    string EventId,
    string? SceneRevision = null,
    string? IdempotencyKey = null)
{
    public SessionEventEnvelope ToCanonical() =>
        new(
            SessionId,
            SceneId,
            EventType,
            Payload,
            AtUtc,
            EventId,
            SceneRevision,
            IdempotencyKey);
}

[Obsolete("Use SessionRelayMergeResponse from session_events_vnext.")]
public sealed record SessionRelayMergeResult(
    string SessionId,
    string SceneId,
    int AcceptedEvents,
    int DuplicateEvents,
    int IgnoredEvents,
    SessionEventProjectionDto Projection,
    DateTimeOffset MergedAtUtc,
    SessionRelayConvergenceDiagnostics Diagnostics);

[Obsolete("Use SessionEventProjectionDto from session_events_vnext.")]
public sealed record SessionDeltaProjection(
    string SessionId,
    string SceneId,
    int Version,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SessionEventEnvelope> Events,
    string ContractFamily = "session_events_vnext");

[Obsolete("Use SessionRuntimeBundleDto from runtime_dtos_vnext.")]
public sealed record SessionRuntimeBundleResponse(
    string SessionId,
    string SceneId,
    string BundleVersion,
    bool Ready,
    int ProjectionVersion,
    string ProjectionFingerprint,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<string> InvalidationSignals,
    IReadOnlyList<string> IncludedEventTypes,
    bool OfflineCapable,
    string CollaborationMode,
    IReadOnlyList<string> SupportedExchangeFormats,
    string ContractFamily = "runtime_dtos_vnext",
    string RuntimeDtoKind = "session-runtime-bundle");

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

public sealed record RuntimeDocQuery(
    string Query,
    string Context,
    int MaxResults = 5);

public sealed record RuntimeDocResult(
    string Query,
    IReadOnlyList<string> Matches,
    string? Evidence);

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
    DateTimeOffset? SceneStartedAtUtc = null,
    DateTimeOffset? HiddenUntilUtc = null,
    string ProjectionFingerprint = "empty",
    string CollaborationMode = "local-first",
    SpiderTacticalCard? Card = null);

public sealed record SpiderActionExecuteRequest(
    string SessionId,
    string SceneId,
    string SceneRevision,
    string RequestedBy,
    string? ApprovalState = null,
    string? Notes = null);

public sealed record SpiderActionExecutionResult(
    string MessageId,
    string ActionId,
    string Outcome,
    string ApprovalState,
    string CardStatus,
    string? AuditEventId = null,
    DeliveryOutboxMessage? UpdatedMessage = null,
    DeliveryOutboxMessage? FollowUpMessage = null);

public sealed record SessionMemoryDraftRequest(
    string SessionId,
    string? SceneId = null,
    string? Notes = null,
    string? Transcript = null,
    IReadOnlyList<string>? PlayerMessages = null);

public sealed record SessionMemoryEvidence(
    string Kind,
    string Reference,
    string Detail);

public sealed record SessionRecapDraft(
    string Title,
    string ShortText,
    string LongText,
    IReadOnlyList<string> Highlights,
    IReadOnlyList<SessionMemoryEvidence> Evidence,
    string DraftState,
    string ProposedCanonTarget);

public sealed record SessionUnresolvedThreadDraft(
    string ThreadId,
    string Title,
    string Summary,
    string Status,
    int MentionCount,
    IReadOnlyList<SessionMemoryEvidence> Evidence,
    string DraftState,
    string ProposedCanonTarget);

public sealed record SessionTimelineDraftEntry(
    string EntryId,
    string Summary,
    DateTimeOffset? AtUtc,
    string SourceKind,
    IReadOnlyList<SessionMemoryEvidence> Evidence,
    string DraftState,
    string ProposedCanonTarget);

public sealed record SessionRelationshipChangeDraft(
    string ChangeId,
    string Summary,
    string ChangeKind,
    string Impact,
    int MentionCount,
    double Confidence,
    IReadOnlyList<SessionMemoryEvidence> Evidence,
    string DraftState,
    string ProposedCanonTarget);

public sealed record SessionMemoryCandidateDraft(
    string CandidateId,
    string Category,
    string Title,
    string Summary,
    string CanonScope,
    double Confidence,
    IReadOnlyList<SessionMemoryEvidence> Evidence,
    string DraftState,
    string ProposedCanonTarget);

public sealed record SessionMemoryDraftResult(
    string SessionId,
    string? SceneId,
    string Recap,
    IReadOnlyList<string> UnresolvedHooks,
    IReadOnlyList<string> TimelineDrafts,
    IReadOnlyList<string> RelationshipChanges,
    SessionRecapDraft RecapDraft,
    IReadOnlyList<SessionUnresolvedThreadDraft> UnresolvedThreadDrafts,
    IReadOnlyList<SessionTimelineDraftEntry> TimelineEntries,
    IReadOnlyList<SessionRelationshipChangeDraft> RelationshipChangeDrafts,
    IReadOnlyList<SessionMemoryCandidateDraft> MemoryCandidateDrafts,
    IReadOnlyList<string> ProposedCanonTargets,
    double Confidence,
    DateTimeOffset GeneratedAtUtc);

public sealed record PersonaMemoryCard(
    string PersonaId,
    string StaticCard,
    string RelationshipState,
    string EpisodicMemory,
    string HiddenPlotMemory,
    DateTimeOffset UpdatedAtUtc,
    string? CardId = null,
    string? LocationId = null,
    string? Location = null,
    IReadOnlyList<string>? SceneIds = null,
    IReadOnlyList<string>? SessionContextTags = null);

public sealed record PersonaMemoryResult(
    string SessionId,
    IReadOnlyList<PersonaMemoryCard> Cards,
    int Retrieved,
    string? PersonaId = null,
    string? LocationId = null,
    string? Location = null,
    IReadOnlyList<string>? SessionContext = null);

public sealed record LoreChunk(
    string ChunkId,
    string Source,
    string Jurisdiction,
    string District,
    string TopicTags,
    string CampaignScope,
    string PackProfileLinkage,
    string Content,
    string? Region = null,
    string ApprovalState = "approved");

public sealed record LoreIngestionRequest(
    string ChunkId,
    string Source,
    string Jurisdiction,
    string District,
    string TopicTags,
    string CampaignScope,
    string PackProfileLinkage,
    string Content,
    string? Region = null,
    string ApprovalState = "approved");

public sealed record LoreSearchRequest(
    string? District = null,
    string? TopicTag = null,
    string? CampaignScope = null,
    int MaxItems = 5);

public sealed record LoreSearchResult(
    string Query,
    IReadOnlyList<LoreChunk> Chunks,
    DateTimeOffset GeneratedAtUtc);

public sealed record LoreLensQuery(
    string QueryText,
    string? Jurisdiction = null,
    string? District = null,
    string? Region = null,
    string? TopicTag = null,
    string? CampaignScope = null,
    string? PackProfileId = null,
    int TopK = 4,
    double MinimumScore = 0.08,
    bool ApprovedOnly = true);

public sealed record LoreVectorization(
    string Profile,
    int TokenCount,
    IReadOnlyList<string> Keywords,
    DateTimeOffset VectorizedAtUtc);

public sealed record LoreChunkMatch(
    LoreChunk Chunk,
    double Score,
    IReadOnlyList<string> MatchedTerms,
    string Snippet,
    LoreVectorization Vectorization,
    IReadOnlyList<EvidencePointer> Evidence);

public sealed record LoreLensResult(
    string QueryText,
    int Retrieved,
    string VectorProfile,
    IReadOnlyList<string> AppliedFilters,
    IReadOnlyList<string> PackProfileIds,
    IReadOnlyList<LoreChunkMatch> Matches,
    DateTimeOffset GeneratedAtUtc);
