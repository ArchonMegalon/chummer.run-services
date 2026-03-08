using Chummer.Run.Contracts.AI;
using Chummer.Run.AI.Services.Assets;
using System.Text;
using System.Net;

namespace Chummer.Run.AI.Services.Creative;

public interface IPacketFactoryService
{
    Task<PacketFactoryResult> CreateAsync(PacketFactoryRequest request, CancellationToken cancellationToken = default);
}

public sealed class PacketFactoryService : IPacketFactoryService
{
    private readonly IAssetLifecycleService _assetLifecycle;

    public PacketFactoryService(IAssetLifecycleService assetLifecycle)
    {
        _assetLifecycle = assetLifecycle;
    }

    public async Task<PacketFactoryResult> CreateAsync(PacketFactoryRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new ArgumentException("Title is required.");
        }

        var packetId = Guid.NewGuid().ToString("N");
        var referenceText = request.References is null || request.References.Count == 0
            ? "No external references were passed."
            : string.Join(", ", request.References);

        var html = BuildHtml(request.Title, request.Subject, request.SceneId, referenceText);
        var preview = await _assetLifecycle.StoreAsync(
            category: "packet/brief",
            content: html,
            source: packetId,
            policy: new AssetLifecyclePolicy(TimeSpan.FromDays(30), false, 2_000_000),
            cancellationToken: cancellationToken);

        var thumbnail = await _assetLifecycle.StoreAsync(
            category: "packet/thumb",
            content: $"<div>{WebUtility.HtmlEncode(request.Title)} thumbnail</div>",
            source: packetId,
            policy: new AssetLifecyclePolicy(TimeSpan.FromDays(30), true, 1_000_000),
            cancellationToken: cancellationToken);

        return new PacketFactoryResult(
            PacketId: packetId,
            Title: request.Title,
            Subject: request.Subject,
            Html: html,
            PreviewAssetId: preview.AssetId,
            PdfAssetId: null,
            Evidence: new[]
            {
                $"scene={request.SceneId ?? "n/a"}",
                $"references={request.References?.Count ?? 0}"
            });
    }

    private static string BuildHtml(string title, string subject, string? sceneId, string references)
    {
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeSubject = WebUtility.HtmlEncode(subject);
        var safeScene = WebUtility.HtmlEncode(sceneId ?? "unbound");
        var body = new StringBuilder()
            .Append("<html><head><meta charset='utf-8' />")
            .Append($"<title>{safeTitle}</title></head><body>")
            .Append($"<h1>{safeTitle}</h1>")
            .Append($"<p><strong>{safeSubject}</strong></p>")
            .Append($"<p>Scene context: {safeScene}</p>")
            .Append($"<p>{references}</p>")
            .Append("</body></html>")
            .ToString();

        return body;
    }
}
