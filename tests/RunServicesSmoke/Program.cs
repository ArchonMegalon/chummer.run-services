using Chummer.Run.AI.Services.Assets;
using Chummer.Run.AI.Services.Creative;
using Chummer.Run.AI.Services.Gateway;
using Chummer.Run.AI.Services.Lore;
using Chummer.Run.AI.Services.Session;
using Chummer.Run.AI.Services.Spider;
using Chummer.Run.AI.Controllers;
using Chummer.Run.Api.Controllers;
using Chummer.Run.Api.Services;
using Chummer.Run.Contracts.AI;
using Chummer.Run.Contracts.Identity;
using Chummer.Run.Contracts.Publication;
using Chummer.Run.Contracts.Registry;
using Chummer.Run.Identity.Services;
using Chummer.Run.Registry.Controllers;
using Chummer.Run.Registry.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Net.Http.Headers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RegistryHubInstallEvent = Chummer.Run.Contracts.Registry.HubInstallEvent;
using RegistryHubReviewRequest = Chummer.Run.Contracts.Registry.HubReviewRequest;

await VerifyPublicationWorkflowAsync();
VerifyPublicationControllerHardening();
VerifyIdentityWorkflow();
VerifyRegistryWorkflow();
VerifyRegistryControllerHardening();
await VerifyAiGatewayWorkflowAsync();
await VerifySessionWorkflowAsync();
VerifySpiderWorkflow();
VerifyLoreAndPersonaWorkflow();
await VerifyCreativeWorkflowAsync();

Console.WriteLine("run-services in-process smoke passed");

async Task VerifyPublicationWorkflowAsync()
{
    var workflow = new PublicationWorkflowService();
    var artifactKinds = new[]
    {
        "RulePack",
        "RuleProfile",
        "BuildKit",
        "NpcVault",
        "RuntimeBundle"
    };

    foreach (var artifactKind in artifactKinds)
    {
        var created = workflow.Submit(new PublicationSubmissionRequest(
            ArtifactId: $"artifact_{artifactKind.ToLowerInvariant()}",
            ArtifactKind: artifactKind,
            Title: $"Publication Smoke {artifactKind}",
            SubmittedBy: "author.demo",
            Notes: "initial submission"));

        Assert(created.State == PublicationState.PendingReview, "publication should begin in pending review");
        Assert(created.Version == 1, "new publications should start at version 1");
        Assert(!string.IsNullOrWhiteSpace(created.ConcurrencyToken), "new publications should expose a concurrency token");

        var staleReview = workflow.Review(created.PublicationId, new PublicationReviewRequest(
            Reviewer: "moderator.demo",
            Approved: true,
            Notes: "stale token"), "\"pub:stale:v99\"");
        Assert(staleReview.Status == PublicationMutationStatus.PreconditionFailed, "stale review tokens should be rejected");

        var reviewed = workflow.Review(created.PublicationId, new PublicationReviewRequest(
            Reviewer: "moderator.demo",
            Approved: true,
            Notes: "clean-room ready"), created.ConcurrencyToken);
        Assert(reviewed.Status == PublicationMutationStatus.Success, "review should succeed with a current concurrency token");
        Assert(reviewed.Publication?.State == PublicationState.Approved, "review should approve publication");
        Assert(reviewed.Publication?.Version == 2, "review should advance the publication version");

        var publishConflict = workflow.Publish(created.PublicationId, new PublicationPublishRequest(
            PublishedBy: "publisher.demo",
            Notes: "stale token"), created.ConcurrencyToken);
        Assert(publishConflict.Status == PublicationMutationStatus.PreconditionFailed, "stale publish tokens should be rejected");

        var published = workflow.Publish(created.PublicationId, new PublicationPublishRequest(
            PublishedBy: "publisher.demo",
            Notes: "live"), reviewed.Publication!.ConcurrencyToken);
        Assert(published.Status == PublicationMutationStatus.Success, "publish should succeed for approved publications");
        Assert(published.Publication?.State == PublicationState.Published, "publish should transition to published");
        Assert(published.Publication?.ImmutableRetentionRequired == true, "published artifacts should require immutable retention");
        Assert(published.Publication?.PublishedAtUtc is not null, "published artifacts should stamp publication time");

        var delisted = workflow.Moderate(created.PublicationId, new PublicationModerationRequest(
            Moderator: "moderator.demo",
            Action: "delist",
            Reason: "policy hold"), published.Publication!.ConcurrencyToken);
        Assert(delisted.Status == PublicationMutationStatus.Success, "delist should succeed for published artifacts");
        Assert(delisted.Publication?.State == PublicationState.Delisted, "moderation should delist published item");
        Assert(delisted.Publication?.ImmutableRetentionRequired == true, "delisted publications must remain retained");

        var deprecated = workflow.Moderate(created.PublicationId, new PublicationModerationRequest(
            Moderator: "moderator.demo",
            Action: "deprecate",
            Reason: "replace with newer build"), delisted.Publication!.ConcurrencyToken);
        Assert(deprecated.Status == PublicationMutationStatus.Success, "deprecate should succeed for delisted artifacts");
        Assert(deprecated.Publication?.State == PublicationState.Deprecated, "moderation should deprecate delisted item");

        var supersedeConflict = workflow.Moderate(created.PublicationId, new PublicationModerationRequest(
            Moderator: "moderator.demo",
            Action: "supersede",
            Reason: "missing replacement"), deprecated.Publication!.ConcurrencyToken);
        Assert(supersedeConflict.Status == PublicationMutationStatus.Conflict, "supersede should require a replacement artifact id");

        var superseded = workflow.Moderate(created.PublicationId, new PublicationModerationRequest(
            Moderator: "moderator.demo",
            Action: "supersede",
            SupersededByArtifactId: $"{created.ArtifactId}_v2",
            Reason: "new canonical version"), deprecated.Publication!.ConcurrencyToken);
        Assert(superseded.Status == PublicationMutationStatus.Success, "supersede should succeed for deprecated artifacts once replacement metadata exists");
        Assert(superseded.Publication?.State == PublicationState.Superseded, "moderation should supersede deprecated item");
        Assert(superseded.Publication?.SupersededByArtifactId == $"{created.ArtifactId}_v2", "superseded publications should carry replacement artifact id");
        Assert(superseded.Publication!.Events.Count == 6, "publication should keep append-only lifecycle events");

        var postPublishReview = workflow.Review(created.PublicationId, new PublicationReviewRequest(
            Reviewer: "moderator.demo",
            Approved: false,
            Notes: "too late"), superseded.Publication.ConcurrencyToken);
        Assert(postPublishReview.Status == PublicationMutationStatus.Conflict, "immutable lifecycle publications cannot return to review");
    }

    await Task.CompletedTask;
}

void VerifyPublicationControllerHardening()
{
    var workflow = new PublicationWorkflowService();
    var controller = new PublicationsController(workflow)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        }
    };

    var submit = controller.Submit(new PublicationSubmissionRequest(
        ArtifactId: "artifact_controller",
        ArtifactKind: "NpcVault",
        Title: "Controller Smoke",
        SubmittedBy: "author.controller",
        Notes: "controller path"));

    var createdResult = submit.Result as CreatedAtActionResult;
    Assert(createdResult is not null, "submit should return CreatedAtActionResult");
    var created = createdResult!.Value as PublicationRecordResponse;
    Assert(created is not null, "submit should return a publication payload");
    Assert(controller.Response.Headers[HeaderNames.ETag] == created!.ConcurrencyToken, "submit should emit the current ETag");

    controller.ControllerContext = new ControllerContext
    {
        HttpContext = new DefaultHttpContext()
    };

    var staleReview = controller.Review(
        created.PublicationId,
        new PublicationReviewRequest("reviewer.controller", Approved: true, Notes: "stale token"),
        "\"pub:stale:v1\"");

    var staleProblem = staleReview.Result as ObjectResult;
    Assert(staleProblem?.StatusCode == StatusCodes.Status412PreconditionFailed, "stale review requests should map to HTTP 412");

    controller.ControllerContext = new ControllerContext
    {
        HttpContext = new DefaultHttpContext()
    };

    var publishConflict = controller.Publish(
        created.PublicationId,
        new PublicationPublishRequest("publisher.controller", "too early"),
        created.ConcurrencyToken);

    var conflictProblem = publishConflict.Result as ObjectResult;
    Assert(conflictProblem?.StatusCode == StatusCodes.Status409Conflict, "publishing before approval should map to HTTP 409");
}

void VerifyIdentityWorkflow()
{
    var identity = new IdentityAccessService();
    var issued = identity.IssueSession(new IdentitySessionIssueRequest(
        SubjectId: "runner.demo",
        DisplayName: "Runner Demo",
        Email: "runner@example.invalid",
        RequestedRoles: new[] { "player", "gm" }));

    Assert(issued.Roles.SequenceEqual(new[] { "gm", "player" }), "issued session should normalize and sort roles");

    var introspection = identity.Introspect(new IdentityIntrospectionRequest(issued.AccessToken));
    Assert(introspection.Active, "introspection should mark new session active");
    Assert(introspection.Roles?.SequenceEqual(new[] { "gm", "player" }) == true, "introspection should return assigned roles");

    var updated = identity.SetRoles("runner.demo", new IdentityRoleSetRequest(new[] { "publisher" }));
    Assert(updated.Roles.SequenceEqual(new[] { "publisher" }), "role updates should replace prior role grants");
}

void VerifyRegistryWorkflow()
{
    var registry = new HubArtifactStore();
    var kinds = new[]
    {
        HubArtifactKind.RulePack,
        HubArtifactKind.RuleProfile,
        HubArtifactKind.BuildKit,
        HubArtifactKind.NpcVault,
        HubArtifactKind.RuntimeBundle
    };

    foreach (var kind in kinds)
    {
        var created = registry.UpsertArtifact(new HubArtifactCreateRequest(
            Name: $"{kind} Smoke Bundle",
            Kind: kind,
            Version: "1.0.0",
            Owner: "hub.demo",
            Summary: "clean-room smoke artifact",
            RuntimeFingerprint: kind == HubArtifactKind.RuntimeBundle ? "scene-ledger:v1" : null));

        var reviews = registry.AddReview(created.Id, new RegistryHubReviewRequest(
            ArtifactId: created.Id,
            Score: 8,
            Comment: "solid"));
        Assert(reviews.ReviewCount == 1 && reviews.AverageScore >= 8d, "review aggregates should update");

        var stateAfterDeprecation = registry.ChangeState(created.Id, new HubArtifactStateChangeRequest(
            RequestedBy: "publisher.demo",
            TargetState: HubArtifactState.Deprecated,
            SupersededByArtifactId: null,
            Reason: "scheduled replacement"));
        Assert(stateAfterDeprecation.State == HubArtifactState.Deprecated, "artifacts should support deprecate lifecycle state");

        var stateAfterSupersede = registry.ChangeState(created.Id, new HubArtifactStateChangeRequest(
            RequestedBy: "publisher.demo",
            TargetState: HubArtifactState.Superseded,
            SupersededByArtifactId: $"{created.Id}-v2",
            Reason: "replacement published"));
        Assert(stateAfterSupersede.State == HubArtifactState.Superseded, "artifacts should support supersede lifecycle state");
        Assert(stateAfterSupersede.SupersededByArtifactId == $"{created.Id}-v2", "superseded artifacts should expose replacement id");

        registry.RegisterInstall(created.Id, new RegistryHubInstallEvent(
            ArtifactId: created.Id,
            UserId: "runner.demo",
            InstalledAtUtc: DateTimeOffset.UtcNow,
            ActiveRuntimeRef: true));

        var deleteAttempt = registry.AttemptDelete(created.Id);
        Assert(deleteAttempt.Accepted is false, "hub artifacts should never hard-delete");

        var projection = registry.GetProjection(created.Id);
        Assert(projection is not null, "registry should expose stable artifact projections");
        Assert(projection!.State == HubArtifactState.Superseded.ToString(), "projection should reflect the lifecycle state");
        Assert(projection.SupersededByArtifactId == $"{created.Id}-v2", "projection should carry supersession metadata");
        Assert(projection.ImmutableRetentionRequired, "projection should expose retention invariants");

        var installProjection = registry.GetInstallProjection(created.Id);
        Assert(installProjection is not null, "registry should expose install projections");
        Assert(installProjection!.HasInstallReferences, "install projections should preserve install references");
        Assert(installProjection.HasRuntimeReferences, "install projections should preserve runtime references");
        Assert(!installProjection.AcceptingNewInstalls, "superseded artifacts should stop accepting new installs");
        Assert(installProjection.ImmutableRetentionRequired, "install projections should expose immutable retention invariants");
    }
}

void VerifyRegistryControllerHardening()
{
    var registry = new HubArtifactStore();
    var controller = new HubRegistryController(registry)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        }
    };

    var create = controller.CreateArtifact(new HubArtifactCreateRequest(
        Name: "Runtime Bundle Projection",
        Kind: HubArtifactKind.RuntimeBundle,
        Version: "2.0.0",
        Owner: "hub.controller",
        Summary: "projection endpoint smoke",
        RuntimeFingerprint: "scene-ledger:v2"));
    var createdResult = create.Result as CreatedAtActionResult;
    Assert(createdResult is not null, "registry create should return CreatedAtActionResult");
    var created = createdResult!.Value as HubArtifactMetadata;
    Assert(created is not null, "registry create should return metadata");

    var search = controller.SearchArtifacts(query: "Projection", kind: "RuntimeBundle", state: "Active", page: 1, pageSize: 10);
    var searchResult = search.Result as OkObjectResult;
    var searchPayload = searchResult?.Value as RegistrySearchResponse;
    Assert(searchPayload?.Items.Count == 1, "registry search should support kind/state filtered projections");
    Assert(searchPayload?.Items[0].ImmutableRetentionRequired == true, "registry search items should advertise immutable retention");

    controller.RegisterInstall(created!.Id, new RegistryHubInstallEvent(
        ArtifactId: created.Id,
        UserId: "runner.controller",
        InstalledAtUtc: DateTimeOffset.UtcNow,
        ActiveRuntimeRef: true));
    controller.ChangeState(created.Id, new HubArtifactStateChangeRequest(
        RequestedBy: "publisher.controller",
        TargetState: HubArtifactState.Superseded,
        SupersededByArtifactId: $"{created.Id}-replacement",
        Reason: "replacement bundle"));

    var projection = controller.GetProjection(created.Id).Result as OkObjectResult;
    var projectionPayload = projection?.Value as RegistryProjectionResponse;
    Assert(projectionPayload?.SupersededByArtifactId == $"{created.Id}-replacement", "projection endpoint should expose supersession metadata");
    Assert(projectionPayload?.RuntimeFingerprint == "scene-ledger:v2", "projection endpoint should preserve runtime fingerprint");

    var installProjection = controller.GetInstallProjection(created.Id).Result as OkObjectResult;
    var installProjectionPayload = installProjection?.Value as HubArtifactInstallProjection;
    Assert(installProjectionPayload?.HasInstallReferences == true, "install projection endpoint should preserve install references");
    Assert(installProjectionPayload?.HasRuntimeReferences == true, "install projection endpoint should preserve runtime references");
    Assert(installProjectionPayload?.AcceptingNewInstalls == false, "install projection endpoint should stop new installs after supersession");

    var badStateSearch = controller.SearchArtifacts(query: null, kind: null, state: "UnknownState", page: 1, pageSize: 10);
    var badStateResult = badStateSearch.Result as BadRequestObjectResult;
    Assert(badStateResult is not null, "invalid registry state filters should fail fast");
}

async Task VerifyAiGatewayWorkflowAsync()
{
    var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiGateway:Providers:AiMagicx:Enabled"] = "true",
            ["AiGateway:Providers:OneMinAi:Enabled"] = "true",
            ["AiGateway:Providers:ChatPlayground:Enabled"] = "false",
            ["AiGateway:MonthlyAllowance"] = "240",
            ["AiGateway:BurstAllowancePerMinute"] = "40"
        })
        .Build();
    var router = new ProviderRouter(configuration);
    var prompts = new PromptRegistry();
    var budget = new AiBudgetService(configuration);
    var gateway = new AiGatewayService(
        router,
        new IProviderAdapter[]
        {
            new MockProviderAdapter(AiProvider.AiMagicx, enabled: true, primaryForStructuredOutput: true),
            new MockProviderAdapter(AiProvider.OneMinAi, enabled: true, primaryForStructuredOutput: true)
        },
        budget,
        prompts);
    var evaluations = new EvaluationStore(prompts, router);

    var render = prompts.Render(new PromptRenderRequest(
        TemplateName: "coach.system",
        Inputs: "{\"query\":\"best ingress\",\"packProfileIds\":\"pack_redmond\",\"retrievalScope\":\"legwork\",\"evidence\":\"camera feed\"}",
        Version: "1.1.0",
        GroundingContext: new PromptGroundingContext(
            RuntimeFingerprint: "runtime:scene_01",
            PackProfileIds: new[] { "pack_redmond" },
            EvidencePointers: new[] { "camera feed" },
            RetrievalScope: "legwork",
            SceneId: "scene_01"),
        EvaluationLabel: "smoke"));
    Assert(render.Lineage.TemplateVersion == "1.1.0", "prompt registry should resolve the requested template version");
    Assert(render.Lineage.DraftOnly, "grounded feature prompts should remain draft-first");
    Assert(render.Lineage.Grounding == PromptGroundingKind.RuntimeFacts, "coach prompt should advertise runtime grounding");
    Assert(render.UnresolvedPlaceholders.Count == 0, "render should satisfy all required placeholders for grounded prompts");

    var invocation = await gateway.ExecuteRouteAsync(new ProviderRouteRequest(
        Purpose: "coach.answer",
        Prompt: render.RenderedText,
        StructuredOutput: true,
        MaxTokens: 1200,
        SessionId: "session_ai",
        PromptLineage: render.Lineage), CancellationToken.None);
    Assert(invocation.Success, "gateway should execute routed grounded prompts");
    Assert(invocation.Prompt?.Lineage.PromptHash == render.Lineage.PromptHash, "gateway invocations should preserve prompt lineage");
    Assert(invocation.Decision.SelectedModel == "gpt-5.4", "complex grounded prompts should route to the complex model tier");

    var evaluation = evaluations.Add(new EvaluationRequest(
        RequestId: "eval_feedback_01",
        Provider: "AiMagicx",
        Prompt: render.RenderedText,
        Response: invocation.Output ?? string.Empty,
        Rating: 5,
        Notes: "grounded and traceable",
        PromptLineage: render.Lineage,
        EvaluationSuiteId: "suite_smoke"));
    Assert(evaluation.Accepted, "human evaluation feedback should accept valid ratings");
    Assert(evaluation.Flags.Contains("draft_first_prompt"), "feedback records should preserve draft-first traceability");

    var run = evaluations.Run(new PromptEvaluationRunRequest(
        SuiteId: "suite_smoke",
        TemplateName: "coach.system",
        Version: "1.1.0",
        Cases: new[]
        {
            new PromptEvaluationCase(
                CaseId: "coach_case_01",
                Label: "grounded coach baseline",
                TemplateName: "coach.system",
                Inputs: "{\"query\":\"best ingress\",\"packProfileIds\":\"pack_redmond\",\"retrievalScope\":\"legwork\",\"evidence\":\"camera feed\"}",
                ExpectedSignals: "runtime:scene_01, camera feed, best ingress",
                Version: "1.1.0",
                GroundingContext: new PromptGroundingContext(
                    RuntimeFingerprint: "runtime:scene_01",
                    PackProfileIds: new[] { "pack_redmond" },
                    EvidencePointers: new[] { "camera feed" },
                    RetrievalScope: "legwork",
                    SceneId: "scene_01"))
        }));
    Assert(run.Passed, "prompt-lab runs should pass when all expected grounded signals are present");
    Assert(run.PassedCases == 1 && run.TotalCases == 1, "evaluation runs should report pass/fail counts");
    Assert(evaluations.TryGetRun(run.RunId)?.SuiteId == "suite_smoke", "evaluation runs should be queryable after execution");
}

async Task VerifySessionWorkflowAsync()
{
    var ledger = new SessionLedgerService();
    var runtimeBundles = new SessionRuntimeBundleService(ledger);
    var memory = new SessionMemoryService(ledger);
    var now = DateTimeOffset.UtcNow;

    var merge = await ledger.MergeEventsAsync(new[]
    {
        new SessionOverlayEventDto("session_demo", "scene_01", "relationship.shift", "trust increased", now.AddSeconds(4), "evt_02"),
        new SessionOverlayEventDto("session_demo", "scene_01", "objective.unresolved", "unresolved lead", now, "evt_01"),
        new SessionOverlayEventDto("session_demo", "scene_01", "objective.unresolved", "unresolved lead", now, "evt_01"),
        new SessionOverlayEventDto("session_demo", "scene_02", "objective.unresolved", "wrong scene", now.AddSeconds(9), "evt_03")
    });
    var projection = merge.Projection;

    Assert(merge.AcceptedEvents == 2, "session relay should accept only new events for the matching scene");
    Assert(merge.DuplicateEvents == 1, "session relay should report duplicate event ids");
    Assert(merge.IgnoredEvents == 1, "session relay should ignore cross-scene payloads");
    Assert(projection.Version == 2, "session ledger should deduplicate repeated event ids");
    Assert(projection.Events[0].EventId == "evt_01", "session ledger should order events chronologically");
    Assert(!string.IsNullOrWhiteSpace(projection.ProjectionFingerprint) && projection.ProjectionFingerprint != "empty", "session projections should expose a stable fingerprint");

    var bundle = runtimeBundles.ResolveBundle("session_demo", "scene_01");
    Assert(bundle.Ready, "runtime bundle should become ready once events exist");
    Assert(bundle.BundleVersion.StartsWith("bundle-2-", StringComparison.Ordinal), "runtime bundle should derive a version from event history");
    Assert(bundle.ProjectionVersion == projection.Version, "runtime bundle should align to the current projection version");
    Assert(bundle.ProjectionFingerprint == projection.ProjectionFingerprint, "runtime bundle should carry the projection fingerprint");
    Assert(bundle.InvalidationSignals.Contains("event-stream:session_demo:scene_01"), "runtime bundle should emit event-stream invalidation signals");
    Assert(bundle.IncludedEventTypes.SequenceEqual(new[] { "objective.unresolved", "relationship.shift" }), "runtime bundle should expose the included event types");
    Assert(bundle.OfflineCapable, "runtime bundle should advertise offline-capable delivery");
    Assert(bundle.CollaborationMode == "local-first", "runtime bundle should advertise local-first collaboration");
    Assert(bundle.SupportedExchangeFormats.Contains("foundry-vtt.scene-ledger.v1"), "runtime bundle should advertise stable exchange seams");

    var cachedBundle = runtimeBundles.ResolveBundle("session_demo", "scene_01");
    Assert(cachedBundle.GeneratedAtUtc == bundle.GeneratedAtUtc, "runtime bundle timestamps should remain stable while the projection is unchanged");

    var draft = memory.Draft(new SessionMemoryDraftRequest(
        SessionId: "session_demo",
        SceneId: "scene_01",
        Notes: "GM note",
        Transcript: "GM: Players entered the site.\nFace: unresolved lead",
        PlayerMessages: new[] { "Keep the decker covered" }));

    Assert(draft.UnresolvedHooks.Count == 1, "memory drafts should lift unresolved hooks from the event log");
    Assert(draft.RelationshipChanges.Count == 1, "memory drafts should surface relationship shifts");
    Assert(draft.RecapDraft.DraftState == "draft", "session recap output should remain a draft until approved");
    Assert(draft.RecapDraft.Evidence.Count >= 2, "session recap drafts should carry evidence from the ledger and transcript");
    Assert(draft.UnresolvedThreadDrafts.Count == 1, "memory drafts should emit structured unresolved thread drafts");
    Assert(draft.UnresolvedThreadDrafts[0].Evidence.Count >= 2, "unresolved thread drafts should preserve both ledger and transcript evidence when available");
    Assert(draft.TimelineEntries.Any(entry => entry.SourceKind == "ledger-event"), "timeline drafts should include ledger-backed entries");
    Assert(draft.TimelineEntries.Any(entry => entry.SourceKind == "transcript"), "timeline drafts should include transcript-backed entries");
    Assert(draft.ProposedCanonTargets.Contains("canon.session-recap.v1"), "session memory drafts should advertise recap canon write-back targets");
    Assert(draft.ProposedCanonTargets.Contains("canon.session-timeline.v1"), "session memory drafts should advertise timeline canon write-back targets");
    Assert(draft.ProposedCanonTargets.Contains("canon.unresolved-thread.v1"), "session memory drafts should advertise unresolved-thread canon write-back targets");
}

void VerifySpiderWorkflow()
{
    var ledger = new SessionLedgerService();
    var runtimeBundles = new SessionRuntimeBundleService(ledger);
    ledger.MergeEventsAsync(new[]
    {
        new SessionOverlayEventDto("session_spider", "dockside", "matrix.heat", "overwatch building", DateTimeOffset.UtcNow, "evt_heat"),
        new SessionOverlayEventDto("session_spider", "dockside", "security.drone", "drone response converging", DateTimeOffset.UtcNow.AddSeconds(1), "evt_drone")
    }).GetAwaiter().GetResult();

    var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
    var promptRegistry = new PromptRegistry();
    var outbox = new DeliveryOutboxService();
    var actionService = new SpiderCardActionService(outbox, ledger);
    var controller = new SpiderController(
        new FastSignalDetector(),
        new SpiderDeepIngestionService(new AiGatewayService(
            new ProviderRouter(configuration),
            new IProviderAdapter[]
            {
                new MockProviderAdapter(AiProvider.AiMagicx, enabled: true, primaryForStructuredOutput: true),
                new MockProviderAdapter(AiProvider.OneMinAi, enabled: true, primaryForStructuredOutput: true)
            },
            new AiBudgetService(configuration),
            promptRegistry),
            promptRegistry,
            ledger),
        new DirectorPolicyEngine(),
        outbox,
        actionService,
        new InterruptionBudgetService(),
        runtimeBundles);

    var observation = new SpiderObservation(
        SessionId: "session_spider",
        Source: "ops-board",
        Payload: "scene:dockside|scene-revision:rev-7|god alert with drone response",
        ObservedAtUtc: DateTimeOffset.UtcNow,
        SceneId: "dockside",
        SceneRevision: "rev-7");

    var result = controller.Observe(observation, CancellationToken.None).GetAwaiter().GetResult();
    var delivered = result.Result as OkObjectResult;
    Assert(delivered is not null, "spider should deliver a tactical decision for elevated signals");
    var decision = delivered!.Value as PolicyDecision;
    Assert(decision is not null, "spider observe should return a policy decision payload");
    Assert(decision!.DecisionTier == "deep", "spider should escalate through the deep-ingestion tier for elevated signals");
    Assert(decision.DeepAnalysis is not null, "deep-ingestion should attach route and grounding details to the decision");
    Assert(decision.DeepAnalysis!.RouteDecision.Tier == "complex", "deep Spider routing should choose the complex tier");
    Assert(decision.DeepAnalysis.RouteDecision.SelectedModel == "gpt-5.4", "deep Spider routing should select the complex model");
    Assert(decision.DeepAnalysis.RouteDecision.ReasoningEffort == "medium", "deep Spider routing should request medium reasoning effort");
    Assert(Math.Abs(decision.DeepAnalysis.RouteDecision.EstimatedCostUsd - 0.0753d) < 0.0001d, "deep Spider routing should advertise the selected cost posture");
    Assert(decision.DeepAnalysis.PromptLineage?.TemplateName == "spider.tactical-card", "deep Spider routing should preserve prompt lineage");

    var messages = outbox.GetForScene("session_spider", "dockside", "rev-7");
    Assert(messages.Count == 1, "spider should queue exactly one tactical outbox item");

    var message = messages[0];
    Assert(message.CollaborationMode == "local-first", "spider outbox should preserve collaboration mode");
    Assert(message.ProjectionFingerprint != "empty", "spider outbox should bind cards to the session projection");
    Assert(message.Card is not null, "spider outbox should deliver tactical cards rather than plain chat");
    Assert(message.Card!.CardKind == "heat", "matrix/GOD observations should surface a heat card");
    Assert(message.Card.SceneRevision == "rev-7", "spider cards should remain bound to the current scene revision");
    Assert(message.Card.Actions.Any(action => action.ActionId == "prep-matrix-exit"), "spider cards should expose one-tap tactical actions");
    Assert(message.Card.Actions.Any(action => action.ActionId == "reveal-threat"), "deep Spider routing should preserve threat reveal actions");
    Assert(message.Card.Evidence.Any(pointer => pointer.Kind == "observation"), "spider cards should carry provenance pointers");
    Assert(message.Content.Contains("tier=deep", StringComparison.Ordinal), "spider outbox payload should note the deep-decision tier");

    var prepResult = controller.ExecuteAction(
            message.Id,
            "prep-matrix-exit",
            new SpiderActionExecuteRequest(
                SessionId: "session_spider",
                SceneId: "dockside",
                SceneRevision: "rev-7",
                RequestedBy: "gm.ops"),
            CancellationToken.None)
        .GetAwaiter()
        .GetResult();
    var prepExecuted = prepResult.Result as OkObjectResult;
    Assert(prepExecuted is not null, "spider actions should execute through the controller surface");
    var prepPayload = prepExecuted!.Value as SpiderActionExecutionResult;
    Assert(prepPayload is not null, "spider actions should return an execution payload");
    var resolvedPrepPayload = prepPayload!;
    Assert(resolvedPrepPayload.Outcome == "executed", "non-approval spider actions should execute immediately");
    Assert(resolvedPrepPayload.AuditEventId is { Length: > 0 }, "executed spider actions should emit an audit event");
    Assert(resolvedPrepPayload.FollowUpMessage?.Card?.Title == "Matrix exit prepared", "matrix-exit actions should queue a follow-up outbox card");

    var revealPendingResult = controller.ExecuteAction(
            message.Id,
            "reveal-threat",
            new SpiderActionExecuteRequest(
                SessionId: "session_spider",
                SceneId: "dockside",
                SceneRevision: "rev-7",
                RequestedBy: "gm.ops"),
            CancellationToken.None)
        .GetAwaiter()
        .GetResult();
    var revealPending = (revealPendingResult.Result as OkObjectResult)?.Value as SpiderActionExecutionResult;
    Assert(revealPending is not null, "approval-aware spider actions should return a pending payload");
    var resolvedRevealPending = revealPending!;
    Assert(resolvedRevealPending.Outcome == "approval-required", "approval-aware spider actions should not auto-execute without approval");
    Assert(resolvedRevealPending.UpdatedMessage?.Card?.ActionExecutions?.Any(item => item.ActionId == "reveal-threat" && item.Status == "approval-required") == true, "approval-aware actions should record pending approval on the originating card");

    var revealApprovedResult = controller.ExecuteAction(
            message.Id,
            "reveal-threat",
            new SpiderActionExecuteRequest(
                SessionId: "session_spider",
                SceneId: "dockside",
                SceneRevision: "rev-7",
                RequestedBy: "gm.ops",
                ApprovalState: "approved",
                Notes: "player-safe wording confirmed"),
            CancellationToken.None)
        .GetAwaiter()
        .GetResult();
    var revealApproved = (revealApprovedResult.Result as OkObjectResult)?.Value as SpiderActionExecutionResult;
    Assert(revealApproved is not null, "approved spider actions should return an execution payload");
    var resolvedRevealApproved = revealApproved!;
    Assert(resolvedRevealApproved.Outcome == "executed", "approved spider actions should execute");
    Assert(resolvedRevealApproved.FollowUpMessage?.Card?.CardKind == "player-reveal", "approved reveal actions should queue a player reveal follow-up card");

    var actionEvents = ledger.GetEvents("session_spider", "dockside");
    Assert(actionEvents.Any(evt => evt.EventType == "spider.action.matrix-exit-prep"), "spider actions should write audit events into the session ledger");
    Assert(actionEvents.Any(evt => evt.EventType == "spider.action.threat-reveal"), "approved reveal actions should become auditable session events");

    var actionMessages = outbox.GetForScene("session_spider", "dockside", "rev-7");
    Assert(actionMessages.Count == 3, "spider action follow-ups should stay inside the scene outbox flow");
    Assert(actionMessages.Count(item => item.Card?.Tags.Contains("action-follow-up", StringComparer.Ordinal) == true) == 2, "follow-up spider actions should be represented as outbox cards");
}

void VerifyLoreAndPersonaWorkflow()
{
    var lore = new LoreService();
    lore.Ingest(new LoreIngestionRequest(
        ChunkId: "chunk_redmond_matrix",
        Source: "grid_index",
        Jurisdiction: "Seattle Metroplex",
        District: "Redmond",
        TopicTags: "matrix,security",
        CampaignScope: "legwork",
        PackProfileLinkage: "pack_redmond",
        Content: "Matrix security chatter spikes around the Redmond exchange."));
    lore.Ingest(new LoreIngestionRequest(
        ChunkId: "chunk_bellevue_social",
        Source: "social_feed",
        Jurisdiction: "Seattle Metroplex",
        District: "Bellevue",
        TopicTags: "social,corp",
        CampaignScope: "downtime",
        PackProfileLinkage: "pack_bellevue",
        Content: "Corporate gala activity remains elevated in Bellevue."));

    var loreResult = lore.Search(new LoreSearchRequest(
        District: "Redmond",
        TopicTag: "matrix",
        CampaignScope: "legwork",
        MaxItems: 2));
    Assert(loreResult.Chunks.Count == 1, "lore search should stay selective when filters are supplied");
    Assert(loreResult.Chunks[0].ChunkId == "chunk_redmond_matrix", "lore search should rank the most relevant chunk first");

    lore.Upsert("session_demo", new PersonaMemoryCard(
        PersonaId: "fixer_alpha",
        StaticCard: "Dockside fixer with a heavy comms footprint.",
        RelationshipState: "Trusted contact.",
        EpisodicMemory: "Helped the crew at dockside scene_01.",
        HiddenPlotMemory: "Tracking a matrix leak near Tacoma.",
        UpdatedAtUtc: DateTimeOffset.UtcNow,
        CardId: "fixer_alpha_docks",
        LocationId: "loc_tacoma_docks",
        Location: "Tacoma Docks",
        SceneIds: new[] { "scene_01", "dockside" },
        SessionContextTags: new[] { "legwork", "matrix", "ingress" }));
    lore.Upsert("session_demo", new PersonaMemoryCard(
        PersonaId: "exec_beta",
        StaticCard: "Bellevue corporate liaison.",
        RelationshipState: "Cold and transactional.",
        EpisodicMemory: "Met the team at a Bellevue gala.",
        HiddenPlotMemory: "Protecting a board seat.",
        UpdatedAtUtc: DateTimeOffset.UtcNow.AddMinutes(-10),
        CardId: "exec_beta_gala",
        LocationId: "loc_bellevue_gala",
        Location: "Bellevue Gala",
        SceneIds: new[] { "scene_02", "gala-floor" },
        SessionContextTags: new[] { "social", "corp", "cover" }));
    lore.Upsert("session_demo", new PersonaMemoryCard(
        PersonaId: "fixer_alpha",
        StaticCard: "Same fixer, different operating posture.",
        RelationshipState: "Watching the team carefully.",
        EpisodicMemory: "Brokered a quiet meet in Touristville after a messy extraction.",
        HiddenPlotMemory: "Selling selective intel to keep Knight Errant off balance.",
        UpdatedAtUtc: DateTimeOffset.UtcNow.AddMinutes(-5),
        CardId: "fixer_alpha_touristville",
        LocationId: "loc_touristville",
        Location: "Touristville",
        SceneIds: new[] { "scene_03", "touristville-meet" },
        SessionContextTags: new[] { "heat", "cleanup", "matrix" }));

    var personaResult = lore.Search("session_demo", new PersonaMemoryQuery(
        SessionId: "session_demo",
        SceneId: "dockside scene_01",
        TopK: 1));
    Assert(personaResult.Retrieved == 1, "persona retrieval should honor top-k selection");
    Assert(personaResult.Cards[0].PersonaId == "fixer_alpha", "persona retrieval should rank scene-relevant memory first");
    Assert(personaResult.Cards[0].CardId == "fixer_alpha_docks", "persona retrieval should keep distinct scoped memories for the same NPC");

    var personaScopedByNpcAndLocation = lore.Search("session_demo", new PersonaMemoryQuery(
        SessionId: "session_demo",
        TopK: 2,
        PersonaId: "fixer_alpha",
        LocationId: "loc_touristville",
        SessionContext: new[] { "cleanup" }));
    Assert(personaScopedByNpcAndLocation.Retrieved == 1, "persona retrieval should scope by npc and location");
    Assert(personaScopedByNpcAndLocation.Cards[0].CardId == "fixer_alpha_touristville", "persona retrieval should return the matching location-scoped memory");

    var personaScopedByContext = lore.Search("session_demo", new PersonaMemoryQuery(
        SessionId: "session_demo",
        TopK: 1,
        Location: "Bellevue",
        SessionContext: new[] { "corp", "cover" }));
    Assert(personaScopedByContext.Retrieved == 1, "persona retrieval should stay selective for location and session context scope");
    Assert(personaScopedByContext.Cards[0].PersonaId == "exec_beta", "persona retrieval should favor the context-matching card");
}

async Task VerifyCreativeWorkflowAsync()
{
    var assets = new AssetLifecycleService();
    var jobs = new MediaRenderJobService(assets);
    var outbox = new DeliveryOutboxService();
    var ledger = new SessionLedgerService();
    var memory = new SessionMemoryService(ledger);
    var routeCinema = new RouteCinemaService(jobs);
    var npcVideo = new NpcMessageVideoService(jobs, assets, outbox);
    var news = new NewsNetworkService(jobs, assets, ledger, memory, outbox);
    var packets = new PacketFactoryService(jobs);

    await ledger.MergeEventsAsync(new[]
    {
        new SessionOverlayEventDto(
            "session_demo",
            "scene_01",
            "threat.alert",
            "Knight Errant patrols converged on the Tacoma docks after a grid flicker.",
            DateTimeOffset.UtcNow.AddMinutes(-7),
            "news_evt_01"),
        new SessionOverlayEventDto(
            "session_demo",
            "scene_01",
            "fallout.thread",
            "The commlink courier is still missing after the handoff.",
            DateTimeOffset.UtcNow.AddMinutes(-4),
            "news_evt_02")
    });

    var route = await routeCinema.GenerateAsync(new RouteCinemaRequest(
        CampaignId: "cmp_demo",
        SourceNode: "Tacoma Docks",
        TargetNode: "Auburn Safehouse",
        SceneContext: "stealth extraction"));
    Assert(!string.IsNullOrWhiteSpace(route.RouteVideoJobId), "route cinema should enqueue a render job");

    var routeAgain = await routeCinema.GenerateAsync(new RouteCinemaRequest(
        CampaignId: "cmp_demo",
        SourceNode: "Tacoma Docks",
        TargetNode: "Auburn Safehouse",
        SceneContext: "stealth extraction"));
    Assert(route.RouteVideoJobId == routeAgain.RouteVideoJobId, "route cinema should deduplicate identical render jobs");

    var npc = await npcVideo.CreateAsync(new NpcVideoMessageRequest(
        SessionId: "session_demo",
        SceneId: "scene_01",
        NpcId: "npc_johnson",
        MessageText: "Package is live. Burn after reading.",
        Style: "cold_corporate"));
    Assert(!string.IsNullOrWhiteSpace(npc.VideoJobId), "npc messages should enqueue a render job");
    Assert(!string.IsNullOrWhiteSpace(npc.MessageId), "npc messages should project a stable orchestration id");
    Assert(npc.PublishState == "draft", "npc messages should begin as unpublished drafts");

    var npcAgain = await npcVideo.CreateAsync(new NpcVideoMessageRequest(
        SessionId: "session_demo",
        SceneId: "scene_01",
        NpcId: "npc_johnson",
        MessageText: "Package is live. Burn after reading.",
        Style: "cold_corporate"));
    Assert(npc.MessageId == npcAgain.MessageId, "npc messages should deduplicate identical orchestration requests");

    var briefing = await news.BuildNewsBriefAsync(new NewsBriefRequest(
        CampaignId: "cmp_demo",
        SessionId: "session_demo",
        SceneId: "scene_01",
        SceneRevision: "rev_02",
        Transcript: "GM: The grid flicker drew attention.\nRigger: The courier never checked in.",
        Notes: "Approved recap should stay grounded on verified patrol movement.",
        ApprovedNotes: new[] { "Err on concise public-safe phrasing." },
        SeedItems: new[]
        {
            new NewsItem(
                Title: "Grid flicker reported",
                Source: "Matrix Watch",
                Summary: "The district grid dipped for three seconds before stabilizing.",
                Url: "https://example.invalid/grid-flicker")
        }));
    Assert(!string.IsNullOrWhiteSpace(briefing.NewsBriefId), "news briefs should project a persistent brief id");
    Assert(briefing.Facts.Count >= 3, "news briefs should ground recap output on multiple facts");
    Assert(!string.IsNullOrWhiteSpace(briefing.RecapAssetId), "news briefs should store a reviewable recap asset");
    Assert(briefing.ApprovalState == AssetApprovalState.Draft, "news recap assets should begin in draft approval state");
    Assert(!string.IsNullOrWhiteSpace(briefing.VideoJobId), "news briefs should enqueue a render job when video is enabled");

    var pendingNewsDelivery = await news.DeliverAsync(
        briefing.NewsBriefId,
        new NewsBriefDeliveryRequest(
            SessionId: "session_demo",
            SceneId: "scene_01",
            SceneRevision: "rev_02",
            RequestedBy: "gm"));
    Assert(pendingNewsDelivery.Outcome == "approval-required", "news brief delivery should be gated on approved recap assets");

    var pendingNpcPublish = await npcVideo.PublishAsync(
        npc.MessageId,
        new NpcVideoMessagePublishRequest(
            SessionId: "session_demo",
            SceneId: "scene_01",
            SceneRevision: "rev_02",
            RequestedBy: "gm",
            Surfaces: new[] { "players" },
            Archive: false));
    Assert(pendingNpcPublish.Outcome == "approval-required", "npc video publication should be gated on approved assets");

    var packet = await packets.CreateAsync(new PacketFactoryRequest(
        Title: "Johnson Briefing Packet",
        Subject: "Recover the stolen commlink before dawn.",
        SceneId: "scene_01",
        References: new[] { "npc_johnson", "cargo_manifest_a12" },
        Attachments: new[]
        {
            new PacketAttachmentRequest(PacketAttachmentTargetKind.Campaign, "cmp_demo", "Campaign briefcase"),
            new PacketAttachmentRequest(PacketAttachmentTargetKind.Message, "msg_0042", "Johnson ping")
        }));
    var packetArtifacts = NotNull(packet.Artifacts, "packet factory should return artifact projections");
    var packetAttachments = NotNull(packet.Attachments, "packet factory should return attachment projections");
    Assert(packetArtifacts.Count == 3, "packet factory should enqueue preview, pdf, and thumbnail jobs");
    Assert(packetAttachments.Count == 2, "packet factory should project requested attachments");
    Assert(packetArtifacts.Any(static artifact => artifact.Role == PacketArtifactRole.Pdf && !string.IsNullOrWhiteSpace(artifact.JobId)), "packet factory should route pdf generation through the shared job pipeline");

    var exportAttachments = await packets.AttachAsync(
        packet.PacketId,
        new PacketAttachmentBatchRequest(new[]
        {
            new PacketAttachmentRequest(PacketAttachmentTargetKind.Export, "export_bundle_01", "GM export"),
            new PacketAttachmentRequest(PacketAttachmentTargetKind.Campaign, "cmp_demo", "duplicate ignored")
        }));
    Assert(exportAttachments.Count == 3, "packet attachments should deduplicate repeated targets while allowing later export attachment");

    var completedRouteJob = await WaitForSucceededJobAsync(jobs, route.RouteVideoJobId);
    var completedNpcJob = await WaitForSucceededJobAsync(jobs, npc.VideoJobId);
    var completedNewsJob = await WaitForSucceededJobAsync(jobs, briefing.VideoJobId!);
    var previewPacketJob = await WaitForSucceededJobAsync(jobs, packetArtifacts.First(static artifact => artifact.Role == PacketArtifactRole.Preview).JobId);
    var pdfPacketJob = await WaitForSucceededJobAsync(jobs, packetArtifacts.First(static artifact => artifact.Role == PacketArtifactRole.Pdf).JobId);
    var thumbnailPacketJob = await WaitForSucceededJobAsync(jobs, packetArtifacts.First(static artifact => artifact.Role == PacketArtifactRole.Thumbnail).JobId);

    var routeAsset = assets.Resolve(completedRouteJob.AssetId!);
    var npcAsset = assets.Resolve(completedNpcJob.AssetId!);
    var newsAsset = assets.Resolve(completedNewsJob.AssetId!);
    var newsRecapAsset = assets.Resolve(briefing.RecapAssetId);
    var packetPreviewAsset = assets.Resolve(previewPacketJob.AssetId!);
    var packetPdfAsset = assets.Resolve(pdfPacketJob.AssetId!);
    var packetThumbnailAsset = assets.Resolve(thumbnailPacketJob.AssetId!);
    Assert(routeAsset is not null, "route cinema asset should resolve before TTL expiry");
    Assert(npcAsset is not null, "npc video asset should resolve before TTL expiry");
    Assert(newsAsset is not null, "news asset should resolve before TTL expiry");
    Assert(newsRecapAsset is not null, "news recap asset should resolve before approval");
    Assert(packetPreviewAsset is not null, "packet preview asset should resolve before TTL expiry");
    Assert(packetPdfAsset is not null, "packet pdf asset should resolve before TTL expiry");
    Assert(packetThumbnailAsset is not null, "packet thumbnail asset should resolve before TTL expiry");
    var resolvedRouteAsset = NotNull(routeAsset, "route cinema asset should resolve before TTL expiry");
    var resolvedNewsRecapAsset = NotNull(newsRecapAsset, "news recap asset should resolve before approval");
    var resolvedNpcAsset = NotNull(npcAsset, "npc video asset should resolve before TTL expiry");
    Assert(resolvedRouteAsset.StorageKey?.StartsWith("r2://creative-assets/active/", StringComparison.Ordinal) == true, "heavy assets should project object-storage keys instead of app-server blobs");
    Assert(resolvedRouteAsset.ApprovalState == AssetApprovalState.Draft, "generated heavy assets should begin as drafts before approval");
    Assert(resolvedRouteAsset.RetentionState == AssetRetentionState.ApprovalPending, "generated heavy assets should remain evictable until approved");
    Assert(resolvedNpcAsset.ApprovalState == AssetApprovalState.Draft, "npc message videos should begin in draft approval state");
    Assert(resolvedNpcAsset.RetentionState == AssetRetentionState.ApprovalPending, "npc message videos should remain disposable until approved");
    Assert(resolvedNewsRecapAsset.ApprovalState == AssetApprovalState.Draft, "news recap packages should require approval before delivery");
    Assert(resolvedNewsRecapAsset.RetentionState == AssetRetentionState.ApprovalPending, "news recap packages should remain pending until approved");

    var approvedNpc = await assets.ApplyLifecycleAsync(
        completedNpcJob.AssetId!,
        new AssetLifecycleMutationRequest(ApprovalState: AssetApprovalState.Approved));
    Assert(approvedNpc?.RetentionState == AssetRetentionState.Persisted, "approved npc videos should persist for later publish surfaces");

    var approvedNewsRecap = await assets.ApplyLifecycleAsync(
        briefing.RecapAssetId,
        new AssetLifecycleMutationRequest(ApprovalState: AssetApprovalState.Approved));
    Assert(approvedNewsRecap?.RetentionState == AssetRetentionState.Persisted, "approved news recap packages should persist for later archive delivery");

    var deliveredNews = await news.DeliverAsync(
        briefing.NewsBriefId,
        new NewsBriefDeliveryRequest(
            SessionId: "session_demo",
            SceneId: "scene_01",
            SceneRevision: "rev_02",
            RequestedBy: "gm",
            Channel: "players",
            Archive: true));
    Assert(deliveredNews.Outcome == "delivered", "approved news briefs should deliver to configured channels");
    Assert(deliveredNews.Messages.Count == 2, "news brief delivery should fan out to player and archive channels");
    Assert(deliveredNews.Messages.Any(static message => message.Channel == "players"), "news brief delivery should include the player-facing recap");
    Assert(deliveredNews.Messages.Any(static message => message.Channel == "archive"), "news brief delivery should include the archive copy");
    Assert(outbox.GetForScene("session_demo", "scene_01", "rev_02").Count >= 2, "approved news brief delivery should publish outbox messages");

    var publishedNpc = await npcVideo.PublishAsync(
        npc.MessageId,
        new NpcVideoMessagePublishRequest(
            SessionId: "session_demo",
            SceneId: "scene_01",
            SceneRevision: "rev_02",
            RequestedBy: "gm",
            Surfaces: new[] { "players", "gm-ops" },
            Archive: true,
            Notes: "Release after confirming the courier handoff."));
    Assert(publishedNpc.Outcome == "published", "approved npc videos should publish to requested surfaces");
    Assert(publishedNpc.Messages.Count == 3, "npc video publication should fan out to requested surfaces plus archive");
    Assert(publishedNpc.Messages.Any(static message => message.Channel == "players"), "npc video publication should include player-facing delivery");
    Assert(publishedNpc.Messages.Any(static message => message.Channel == "gm-ops"), "npc video publication should include gm ops delivery");
    Assert(publishedNpc.Messages.Any(static message => message.Channel == "archive"), "npc video publication should include archive delivery when requested");

    var resolvedBriefing = news.Get(briefing.NewsBriefId);
    Assert(resolvedBriefing is not null, "news brief lookup should return stored draft state");
    Assert(resolvedBriefing!.DeliveryState == "delivered", "news brief lookup should reflect delivery state");
    Assert(resolvedBriefing.DeliveryMessageIds.Count == 2, "news brief lookup should project delivery message ids");

    var resolvedNpc = npcVideo.Get(npc.MessageId);
    Assert(resolvedNpc is not null, "npc video lookup should return stored orchestration state");
    Assert(resolvedNpc!.PublishState == "published", "npc video lookup should reflect publish state");
    Assert(resolvedNpc.PublishedMessageIds.Count == 3, "npc video lookup should project published message ids");

    var resolvedPacket = packets.Get(packet.PacketId);
    Assert(resolvedPacket is not null, "packet factory should retain packet projection state");
    Assert(resolvedPacket!.PreviewAssetId == previewPacketJob.AssetId, "packet projection should hydrate preview asset id after job completion");
    Assert(resolvedPacket.PdfAssetId == pdfPacketJob.AssetId, "packet projection should hydrate pdf asset id after job completion");
    Assert(resolvedPacket.ThumbnailAssetId == thumbnailPacketJob.AssetId, "packet projection should hydrate thumbnail asset id after job completion");
    var resolvedPacketAttachments = NotNull(resolvedPacket.Attachments, "packet projection should retain attachment projections");
    Assert(resolvedPacketAttachments.Count == 3, "packet projection should surface all attachment targets");
    Assert(resolvedPacketAttachments.Any(static attachment => attachment.TargetKind == PacketAttachmentTargetKind.Export), "packet projection should allow export attachments without bespoke orchestration");
    Assert(resolvedPacketAttachments.All(static attachment => attachment.Artifacts.All(artifact => artifact.JobState == MediaRenderJobState.Succeeded)), "packet attachments should track shared job completion state");

    await AssertThrowsInvalidOperationAsync(
        () => assets.ApplyLifecycleAsync(
            completedRouteJob.AssetId!,
            new AssetLifecycleMutationRequest(Pin: true)),
        "pinning should require prior approval");

    var approvedRoute = await assets.ApplyLifecycleAsync(
        completedRouteJob.AssetId!,
        new AssetLifecycleMutationRequest(ApprovalState: AssetApprovalState.Approved, Pin: true));
    Assert(approvedRoute is not null, "approved route asset should still be addressable");
    var resolvedApprovedRoute = NotNull(approvedRoute, "approved route asset should still be addressable");
    Assert(resolvedApprovedRoute.ApprovalState == AssetApprovalState.Approved, "approval mutation should promote the asset");
    Assert(resolvedApprovedRoute.IsPinned, "approved asset should allow pinning");
    Assert(resolvedApprovedRoute.RetentionState == AssetRetentionState.Pinned, "pinned approved asset should stop being evictable");
    Assert(resolvedApprovedRoute.StorageClass == AssetStorageClass.LongTermObjectStorage, "approved pinned assets should move to long-term object storage posture");
    Assert(assets.Resolve(completedRouteJob.AssetId!)?.RetentionState == AssetRetentionState.Pinned, "pinned assets should remain resolvable");

    var cachedPolicy = new AssetLifecyclePolicy(
        CacheTtl: TimeSpan.FromMinutes(5),
        LongTermCache: false,
        MaxBytes: 1024,
        RequiresApproval: false,
        PersistOnApproval: false,
        StorageClass: AssetStorageClass.ObjectStorage,
        AllowPersistentPinning: true);
    var cachedFirst = await assets.StoreAsync("portrait/cache", "<portrait>same</portrait>", "entity-cache", cachedPolicy);
    var cachedSecond = await assets.StoreAsync("portrait/cache", "<portrait>same</portrait>", "entity-cache", cachedPolicy);
    Assert(cachedFirst.AssetId == cachedSecond.AssetId, "asset lifecycle should reuse identical active cache entries");
    Assert(cachedSecond.CacheReused, "second store should report cache reuse");

    var shortDraftPolicy = new AssetLifecyclePolicy(
        CacheTtl: TimeSpan.FromMilliseconds(50),
        LongTermCache: false,
        MaxBytes: 2048,
        RequiresApproval: true,
        PersistOnApproval: true,
        StorageClass: AssetStorageClass.ObjectStorage,
        AllowPersistentPinning: true);
    var expiringDraft = await assets.StoreAsync("news/video", "<draft>expire</draft>", "campaign-expire", shortDraftPolicy);
    var expiringDraftCatalog = assets.Resolve(expiringDraft.AssetId);
    Assert(expiringDraftCatalog is not null, "new draft asset should resolve before sweep");
    var resolvedExpiringDraft = NotNull(expiringDraftCatalog, "new draft asset should resolve before sweep");
    var draftSweep = assets.SweepExpired(resolvedExpiringDraft.CreatedAtUtc + shortDraftPolicy.CacheTtl + TimeSpan.FromMilliseconds(1));
    Assert(draftSweep.ExpiredAssetCount >= 1, "sweep should expire draft assets once TTL elapses");
    Assert(assets.Resolve(expiringDraft.AssetId) is null, "expired draft asset should become unavailable");

    var persistentAsset = await assets.StoreAsync("packet/brief", "<html>persist</html>", "packet-demo", shortDraftPolicy);
    var persistentCatalog = assets.Resolve(persistentAsset.AssetId);
    Assert(persistentCatalog is not null, "persistent candidate should resolve before approval");
    var resolvedPersistentCatalog = NotNull(persistentCatalog, "persistent candidate should resolve before approval");
    var persisted = await assets.ApplyLifecycleAsync(
        persistentAsset.AssetId,
        new AssetLifecycleMutationRequest(ApprovalState: AssetApprovalState.Approved));
    Assert(persisted?.RetentionState == AssetRetentionState.Persisted, "approval should persist assets configured for approval-aware retention");
    assets.SweepExpired(resolvedPersistentCatalog.CreatedAtUtc + shortDraftPolicy.CacheTtl + TimeSpan.FromMilliseconds(1));
    Assert(assets.Resolve(persistentAsset.AssetId)?.ApprovalState == AssetApprovalState.Approved, "approved persisted asset should survive TTL sweep");

    var expiringNpc = await npcVideo.CreateAsync(new NpcVideoMessageRequest(
        SessionId: "session_demo",
        SceneId: "scene_01",
        NpcId: "npc_burner",
        MessageText: "This line self-destructs in fourteen days.",
        Style: "grim_warning"));
    var completedExpiringNpcJob = await WaitForSucceededJobAsync(jobs, expiringNpc.VideoJobId);
    var expiringNpcCatalog = assets.Resolve(completedExpiringNpcJob.AssetId!);
    Assert(expiringNpcCatalog is not null, "expiring npc video should resolve before sweep");
    var resolvedExpiringNpcCatalog = NotNull(expiringNpcCatalog, "expiring npc video should resolve before sweep");
    assets.SweepExpired(resolvedExpiringNpcCatalog.CreatedAtUtc + TimeSpan.FromDays(14) + TimeSpan.FromMinutes(1));
    Assert(assets.Resolve(completedExpiringNpcJob.AssetId!) is null, "draft npc video should expire after TTL when left unapproved");
    var expiredNpc = npcVideo.Get(expiringNpc.MessageId);
    Assert(expiredNpc is not null, "npc orchestration record should remain queryable after TTL expiry");
    Assert(expiredNpc!.RetentionState == AssetRetentionState.Expired, "npc orchestration should project expired retention once TTL elapses");
    Assert(expiredNpc.PublishState == "draft-expired", "npc orchestration should surface draft expiry when unpublished assets lapse");

    var expiredNpcPublish = await npcVideo.PublishAsync(
        expiringNpc.MessageId,
        new NpcVideoMessagePublishRequest(
            SessionId: "session_demo",
            SceneId: "scene_01",
            SceneRevision: "rev_02",
            RequestedBy: "gm",
            Surfaces: new[] { "players" },
            Archive: false));
    Assert(expiredNpcPublish.Outcome == "expired", "expired npc video drafts should not publish");
    Assert(jobs.List().Count >= 6, "media job service should retain job status history for all creative artifact types");
}

async Task<MediaRenderJobStatus> WaitForSucceededJobAsync(IMediaRenderJobService jobs, string jobId)
{
    for (var attempt = 0; attempt < 40; attempt++)
    {
        var job = jobs.Get(jobId) ?? throw new InvalidOperationException($"job '{jobId}' was not found");
        if (job.State == MediaRenderJobState.Succeeded)
        {
            Assert(!string.IsNullOrWhiteSpace(job.AssetId), $"job '{jobId}' should publish an asset id on success");
            return job;
        }

        if (job.State == MediaRenderJobState.Failed)
        {
            throw new InvalidOperationException($"job '{jobId}' failed: {job.Error}");
        }

        await Task.Delay(25);
    }

    throw new TimeoutException($"job '{jobId}' did not finish in time");
}

async Task AssertThrowsInvalidOperationAsync(Func<Task> action, string message)
{
    try
    {
        await action();
    }
    catch (InvalidOperationException)
    {
        return;
    }

    throw new InvalidOperationException(message);
}

T NotNull<T>(T? value, string message)
    where T : class
{
    if (value is null)
    {
        throw new InvalidOperationException(message);
    }

    return value;
}

void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
