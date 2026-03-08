using Chummer.Run.Contracts.AI;
using Chummer.Run.AI.Services.Assets;
using System.Text;
using System.Net;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Creative;

public interface IPortraitForgeService
{
    Task<PortraitForgeResult> ForgeAsync(PortraitForgeRequest request, CancellationToken cancellationToken = default);
}

public sealed class PortraitForgeService : IPortraitForgeService
{
    private readonly IAssetLifecycleService _assetLifecycle;
    private readonly ConcurrentDictionary<string, List<string>> _personaConsistency = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] Variants = ["canonical", "undercover", "damaged", "dossier_headshot", "wanted_poster"];

    public PortraitForgeService(IAssetLifecycleService assetLifecycle)
    {
        _assetLifecycle = assetLifecycle;
    }

    public async Task<PortraitForgeResult> ForgeAsync(PortraitForgeRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.EntityId))
        {
            throw new ArgumentException("EntityId is required.");
        }

        var styleTokens = _personaConsistency.GetOrAdd(request.EntityId, _ => new List<string>());
        lock (styleTokens)
        {
            styleTokens.Add(request.Style.Trim());
        }

        var created = new List<PortraitVariant>();
        var policy = new AssetLifecyclePolicy(
            CacheTtl: TimeSpan.FromDays(180),
            LongTermCache: false,
            MaxBytes: 2_000_000,
            RequiresApproval: true,
            PersistOnApproval: true,
            StorageClass: AssetStorageClass.ObjectStorage,
            AllowPersistentPinning: true);
        foreach (var variant in Variants)
        {
            var isUnderscover = variant.Contains("undercover", StringComparison.OrdinalIgnoreCase) && request.AllowUnderscover;
            string styleLine;
            lock (styleTokens)
            {
                styleLine = $"{request.Style}|{string.Join(',', styleTokens.Distinct(StringComparer.OrdinalIgnoreCase))}{(isUnderscover ? "|undercover" : string.Empty)}";
            }

            var html = RenderVariantAsset(request.EntityId, variant, styleLine, request.Notes);
            var rendered = await _assetLifecycle.StoreAsync(
                category: $"portrait/{request.EntityId}",
                content: html,
                source: $"style={request.Style}",
                policy: policy,
                cancellationToken: cancellationToken);
            created.Add(new PortraitVariant(
                Variant: variant,
                AssetId: rendered.AssetId,
                PromptLineage: styleLine,
                StyleToken: request.Style));
        }

        var canonical = created.First(variant => string.Equals(variant.Variant, "canonical", StringComparison.OrdinalIgnoreCase));

        return new PortraitForgeResult(
            EntityId: request.EntityId,
            CanonicalPortraitId: canonical.AssetId,
            Variants: created,
            CacheTtl: policy.CacheTtl,
            Confidence: 0.82d);
    }

    private static string RenderVariantAsset(string entityId, string variant, string styleLine, string? note)
    {
        var noteText = WebUtility.HtmlEncode(note ?? string.Empty);
        var style = WebUtility.HtmlEncode(styleLine);
        var payload = $"Entity:{WebUtility.HtmlEncode(entityId)} Variant:{variant} Style:{style} Note:{noteText}";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
        return $"<div class=\"portrait-variant\"><h1>{variant}</h1><p>{WebUtility.HtmlEncode(payload)}</p><img src=\"data:text/plain;base64,{encoded}\" /></div>";
    }
}
