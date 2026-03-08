using Chummer.Run.AI.Services.Assets;
using Chummer.Run.Contracts.AI;

namespace Chummer.Run.AI.Services.Creative;

public interface IRouteCinemaService
{
    Task<RouteCinemaResult> GenerateAsync(
        RouteCinemaRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class RouteCinemaService : IRouteCinemaService
{
    private readonly IMediaRenderJobService _mediaRenderJobs;

    public RouteCinemaService(IMediaRenderJobService mediaRenderJobs)
    {
        _mediaRenderJobs = mediaRenderJobs;
    }

    public async Task<RouteCinemaResult> GenerateAsync(
        RouteCinemaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.CampaignId))
        {
            throw new ArgumentException("CampaignId is required.");
        }

        if (string.IsNullOrWhiteSpace(request.SourceNode) || string.IsNullOrWhiteSpace(request.TargetNode))
        {
            throw new ArgumentException("SourceNode and TargetNode are required.");
        }

        var waypoints = BuildWaypoints(request.SourceNode, request.TargetNode);
        var script = BuildScript(request, waypoints);

        var routePayload = new
        {
            CampaignId = request.CampaignId,
            request.SourceNode,
            request.TargetNode,
            request.SceneContext,
            Waypoints = waypoints,
            Script = script
        };

        var serialized = System.Text.Json.JsonSerializer.Serialize(routePayload);
        var job = await _mediaRenderJobs.EnqueueAsync(
            new MediaRenderJobEnqueueRequest(
                JobType: MediaRenderJobType.RouteCinemaVideo,
                DeduplicationKey: BuildDeduplicationKey(request),
                Category: "route-cinema/asset",
                Payload: serialized,
                Source: request.CampaignId,
                CacheTtl: TimeSpan.FromDays(7),
                MaxBytes: 5_000_000,
                RequiresApproval: true,
                PersistOnApproval: true,
                AllowPersistentPinning: true),
            cancellationToken);

        return new RouteCinemaResult(
            CampaignId: request.CampaignId,
            SourceNode: request.SourceNode,
            TargetNode: request.TargetNode,
            SceneContext: request.SceneContext,
            Waypoints: waypoints,
            WaypointScript: script,
            RouteVideoAssetId: job.AssetId,
            RouteVideoJobId: job.JobId,
            RouteVideoJobState: job.State,
            CacheTtl: TimeSpan.FromDays(7));
    }

    private static string BuildDeduplicationKey(RouteCinemaRequest request) =>
        $"route-cinema::{request.CampaignId.Trim()}::{request.SourceNode.Trim()}::{request.TargetNode.Trim()}::{request.SceneContext.Trim()}";

    private static List<string> BuildWaypoints(string source, string target)
    {
        var normalizedSource = string.Join(' ', source.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var normalizedTarget = string.Join(' ', target.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        if (string.Equals(normalizedSource, normalizedTarget, StringComparison.OrdinalIgnoreCase))
        {
            return new List<string> { normalizedSource };
        }

        var mid = MidpointHash(normalizedSource, normalizedTarget);
        return new List<string>
        {
            normalizedSource,
            mid,
            normalizedTarget
        };
    }

    private static List<string> BuildScript(RouteCinemaRequest request, IReadOnlyList<string> waypoints)
    {
        var points = waypoints.Select((point, index) => $"[SEGMENT {index + 1}] {point}").ToList();
        points.Add($"Context cue: {request.SceneContext}");
        points.Add($"End at {request.TargetNode}");
        return points;
    }

    private static string MidpointHash(string source, string target)
    {
        var sourceHash = Math.Abs(source.GetHashCode());
        var targetHash = Math.Abs(target.GetHashCode());
        var seed = unchecked(sourceHash ^ targetHash);
        return $"WayPoint-{seed & 0x7FFF:X4}";
    }
}
