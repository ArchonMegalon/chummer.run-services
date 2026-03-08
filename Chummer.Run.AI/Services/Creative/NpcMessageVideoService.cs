using Chummer.Run.AI.Services.Assets;
using Chummer.Run.Contracts.AI;
using System.Text;

namespace Chummer.Run.AI.Services.Creative;

public interface INpcMessageVideoService
{
    Task<NpcVideoMessageResult> CreateAsync(
        NpcVideoMessageRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class NpcMessageVideoService : INpcMessageVideoService
{
    private readonly IMediaRenderJobService _mediaRenderJobs;

    public NpcMessageVideoService(IMediaRenderJobService mediaRenderJobs)
    {
        _mediaRenderJobs = mediaRenderJobs;
    }

    public async Task<NpcVideoMessageResult> CreateAsync(
        NpcVideoMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.SessionId) || string.IsNullOrWhiteSpace(request.NpcId))
        {
            throw new ArgumentException("SessionId and NpcId are required.");
        }

        var safeStyle = string.IsNullOrWhiteSpace(request.Style)
            ? "corporate_direct"
            : request.Style;

        var script = BuildScript(request.NpcId, request.MessageText, safeStyle, request.SceneId);
        var payload = new
        {
            request.SessionId,
            request.SceneId,
            request.NpcId,
            request.Style,
            Message = request.MessageText,
            Script = script,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var rendered = new StringBuilder()
            .AppendLine("<npc-video>")
            .AppendLine($"  <npc id=\"{System.Net.WebUtility.HtmlEncode(request.NpcId)}\" />")
            .AppendLine($"  <style>{System.Net.WebUtility.HtmlEncode(safeStyle)}</style>")
            .AppendLine($"  <script>{System.Net.WebUtility.HtmlEncode(script)}</script>")
            .AppendLine("</npc-video>")
            .ToString();

        var job = await _mediaRenderJobs.EnqueueAsync(
            new MediaRenderJobEnqueueRequest(
                JobType: MediaRenderJobType.NpcMessageVideo,
                DeduplicationKey: BuildDeduplicationKey(request, safeStyle),
                Category: "npc/video",
                Payload: rendered,
                Source: request.SessionId,
                CacheTtl: TimeSpan.FromDays(14),
                MaxBytes: 12_000_000,
                RequiresApproval: true,
                PersistOnApproval: true,
                AllowPersistentPinning: true),
            cancellationToken);

        return new NpcVideoMessageResult(
            SessionId: request.SessionId,
            SceneId: request.SceneId,
            NpcId: request.NpcId,
            VideoAssetId: job.AssetId,
            VideoJobId: job.JobId,
            VideoJobState: job.State,
            Script: System.Text.Json.JsonSerializer.Serialize(payload),
            Confidence: 0.77d,
            CacheTtl: TimeSpan.FromDays(14));
    }

    private static string BuildDeduplicationKey(NpcVideoMessageRequest request, string style) =>
        $"npc-video::{request.SessionId.Trim()}::{request.SceneId.Trim()}::{request.NpcId.Trim()}::{style.Trim()}::{request.MessageText.Trim()}";

    private static string BuildScript(string npcId, string message, string style, string sceneId) =>
        $"NPC[{npcId}] in scene {sceneId}: speak with {style} tone. Message: '{message}'. Include 2-second hold before send.";
}
