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
    private readonly IAssetLifecycleService _assetLifecycle;

    public NpcMessageVideoService(IAssetLifecycleService assetLifecycle)
    {
        _assetLifecycle = assetLifecycle;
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

        var stored = await _assetLifecycle.StoreAsync(
            category: "npc/video",
            content: rendered,
            source: request.SessionId,
            policy: new AssetLifecyclePolicy(TimeSpan.FromDays(14), true, 12_000_000),
            cancellationToken: cancellationToken);

        return new NpcVideoMessageResult(
            SessionId: request.SessionId,
            SceneId: request.SceneId,
            NpcId: request.NpcId,
            VideoAssetId: stored.AssetId,
            Script: System.Text.Json.JsonSerializer.Serialize(payload),
            Confidence: 0.77d,
            CacheTtl: TimeSpan.FromDays(14));
    }

    private static string BuildScript(string npcId, string message, string style, string sceneId) =>
        $"NPC[{npcId}] in scene {sceneId}: speak with {style} tone. Message: '{message}'. Include 2-second hold before send.";
}
