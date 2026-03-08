using Chummer.Run.AI.Services.Assets;
using Chummer.Run.AI.Services.Creative;
using Chummer.Run.AI.Services.Session;
using Chummer.Run.Api.Services;
using Chummer.Run.Contracts.AI;
using Chummer.Run.Contracts.Identity;
using Chummer.Run.Contracts.Publication;
using Chummer.Run.Contracts.Registry;
using Chummer.Run.Identity.Services;
using Chummer.Run.Registry.Services;
using System;
using System.Linq;
using System.Threading.Tasks;
using RegistryHubInstallEvent = Chummer.Run.Contracts.Registry.HubInstallEvent;
using RegistryHubReviewRequest = Chummer.Run.Contracts.Registry.HubReviewRequest;

await VerifyPublicationWorkflowAsync();
VerifyIdentityWorkflow();
VerifyRegistryWorkflow();
await VerifySessionWorkflowAsync();
await VerifyCreativeWorkflowAsync();

Console.WriteLine("run-services in-process smoke passed");

async Task VerifyPublicationWorkflowAsync()
{
    var workflow = new PublicationWorkflowService();
    var created = workflow.Submit(new PublicationSubmissionRequest(
        ArtifactId: "artifact_demo",
        ArtifactKind: "RulePack",
        Title: "Seattle Shadows",
        SubmittedBy: "author.demo",
        Notes: "initial submission"));

    Assert(created.State == PublicationState.PendingReview, "publication should begin in pending review");

    var reviewed = workflow.Review(created.PublicationId, new PublicationReviewRequest(
        Reviewer: "moderator.demo",
        Approved: true,
        Notes: "clean-room ready"));
    Assert(reviewed?.State == PublicationState.Approved, "review should approve publication");

    var published = workflow.Publish(created.PublicationId, new PublicationPublishRequest(
        PublishedBy: "publisher.demo",
        Notes: "live"));
    Assert(published?.State == PublicationState.Published, "publish should transition to published");

    var delisted = workflow.Moderate(created.PublicationId, new PublicationModerationRequest(
        Moderator: "moderator.demo",
        Action: "delist",
        Reason: "policy simulation"));
    Assert(delisted?.State == PublicationState.Delisted, "moderation should delist published item");
    Assert(delisted!.Events.Count == 4, "publication should keep an append-only event history");

    await Task.CompletedTask;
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
    var created = registry.UpsertArtifact(new HubArtifactCreateRequest(
        Name: "Night City Bundle",
        Kind: HubArtifactKind.RulePack,
        Version: "1.0.0",
        Owner: "hub.demo",
        Summary: "clean-room smoke artifact",
        RuntimeFingerprint: null));

    var reviews = registry.AddReview(created.Id, new RegistryHubReviewRequest(
        ArtifactId: created.Id,
        Score: 8,
        Comment: "solid"));
    Assert(reviews.ReviewCount == 1 && reviews.AverageScore >= 8d, "review aggregates should update");

    registry.RegisterInstall(created.Id, new RegistryHubInstallEvent(
        ArtifactId: created.Id,
        UserId: "runner.demo",
        InstalledAtUtc: DateTimeOffset.UtcNow,
        ActiveRuntimeRef: true));

    var deleteAttempt = registry.AttemptDelete(created.Id);
    Assert(deleteAttempt.Accepted is false, "installed artifacts should not be hard-deleted");
}

async Task VerifySessionWorkflowAsync()
{
    var ledger = new SessionLedgerService();
    var runtimeBundles = new SessionRuntimeBundleService(ledger);
    var memory = new SessionMemoryService(ledger);
    var now = DateTimeOffset.UtcNow;

    var projection = await ledger.MergeEventsAsync(new[]
    {
        new SessionOverlayEventDto("session_demo", "scene_01", "relationship.shift", "trust increased", now.AddSeconds(4), "evt_02"),
        new SessionOverlayEventDto("session_demo", "scene_01", "objective.unresolved", "unresolved lead", now, "evt_01"),
        new SessionOverlayEventDto("session_demo", "scene_01", "objective.unresolved", "unresolved lead", now, "evt_01")
    });

    Assert(projection.Version == 2, "session ledger should deduplicate repeated event ids");
    Assert(projection.Events[0].EventId == "evt_01", "session ledger should order events chronologically");

    var bundle = runtimeBundles.ResolveBundle("session_demo", "scene_01");
    Assert(bundle.Ready, "runtime bundle should become ready once events exist");
    Assert(bundle.BundleVersion.StartsWith("bundle-2-", StringComparison.Ordinal), "runtime bundle should derive a version from event history");

    var draft = memory.Draft(new SessionMemoryDraftRequest(
        SessionId: "session_demo",
        SceneId: "scene_01",
        Notes: "GM note",
        Transcript: "Players entered the site.",
        PlayerMessages: new[] { "Keep the decker covered" }));

    Assert(draft.UnresolvedHooks.Count == 1, "memory drafts should lift unresolved hooks from the event log");
    Assert(draft.RelationshipChanges.Count == 1, "memory drafts should surface relationship shifts");
}

async Task VerifyCreativeWorkflowAsync()
{
    var assets = new AssetLifecycleService();
    var jobs = new MediaRenderJobService(assets);
    var routeCinema = new RouteCinemaService(jobs);
    var npcVideo = new NpcMessageVideoService(jobs);
    var news = new NewsNetworkService(jobs);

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

    var briefing = await news.BuildNewsBriefAsync(new NewsBriefRequest(
        CampaignId: "cmp_demo",
        SeedItems: new[]
        {
            new NewsItem(
                Title: "Grid flicker reported",
                Source: "Matrix Watch",
                Summary: "The district grid dipped for three seconds before stabilizing.",
                Url: "https://example.invalid/grid-flicker")
        }));
    Assert(!string.IsNullOrWhiteSpace(briefing.VideoJobId), "news briefs should enqueue a render job");

    var completedRouteJob = await WaitForSucceededJobAsync(jobs, route.RouteVideoJobId);
    var completedNpcJob = await WaitForSucceededJobAsync(jobs, npc.VideoJobId);
    var completedNewsJob = await WaitForSucceededJobAsync(jobs, briefing.VideoJobId);

    Assert(assets.Resolve(completedRouteJob.AssetId!) is not null, "route cinema asset should resolve before TTL expiry");
    Assert(assets.Resolve(completedNpcJob.AssetId!) is not null, "npc video asset should resolve before TTL expiry");
    Assert(assets.Resolve(completedNewsJob.AssetId!) is not null, "news asset should resolve before TTL expiry");
    Assert(jobs.List().Count >= 3, "media job service should retain job status history");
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

void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
