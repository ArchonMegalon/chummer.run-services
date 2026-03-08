using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Assets;

public interface IAssetLifecycleService
{
    Task<AssetRenderResult> StoreAsync(string category, string content, string? source = null, AssetLifecyclePolicy? policy = null, CancellationToken cancellationToken = default);
    AssetCatalogItem? Resolve(string assetId);
    IReadOnlyList<AssetCatalogItem> List();
}

public sealed class AssetLifecycleService : IAssetLifecycleService
{
    private sealed class AssetState
    {
        public required string AssetId { get; init; }
        public required string Url { get; init; }
        public required string Category { get; init; }
        public required string Source { get; init; }
        public required AssetLifecyclePolicy Policy { get; init; }
        public required DateTimeOffset CreatedAtUtc { get; init; }
        public required string Version { get; init; }
        public required string Content { get; init; }
    }

    private readonly ConcurrentDictionary<string, AssetState> _assets = new();
    private readonly TimeSpan _defaultCacheTtl = TimeSpan.FromDays(30);

    public Task<AssetRenderResult> StoreAsync(string category, string content, string? source = null, AssetLifecyclePolicy? policy = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            throw new ArgumentException("Category is required.", nameof(category));
        }

        var normalizedPolicy = policy ?? new AssetLifecyclePolicy(_defaultCacheTtl, LongTermCache: false, MaxBytes: Math.Max(0, content?.Length ?? 0) * 2);
        var assetId = $"asset_{Guid.NewGuid():N}";
        var version = "1.0";
        var assetState = new AssetState
        {
            AssetId = assetId,
            Url = $"/api/v1/ai/assets/{assetId}",
            Category = category,
            Source = source ?? "runtime-scaffold",
            Policy = normalizedPolicy,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            Version = version,
            Content = content
        };

        _assets[assetId] = assetState;

        DateTimeOffset? expiresAtUtc = normalizedPolicy.CacheTtl > TimeSpan.Zero
            ? assetState.CreatedAtUtc + normalizedPolicy.CacheTtl
            : null;

        var catalogItem = new AssetCatalogItem(
            AssetId: assetState.AssetId,
            Url: assetState.Url,
            Category: assetState.Category,
            Version: version,
            Source: assetState.Source,
            Policy: normalizedPolicy,
            CreatedAtUtc: assetState.CreatedAtUtc,
            ExpiresAtUtc: expiresAtUtc);

        return Task.FromResult(new AssetRenderResult(assetState.AssetId, catalogItem.Url, normalizedPolicy));
    }

    public AssetCatalogItem? Resolve(string assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId) || !_assets.TryGetValue(assetId, out var assetState))
        {
            return null;
        }

        DateTimeOffset? expiresAtUtc = assetState.Policy.CacheTtl > TimeSpan.Zero
            ? assetState.CreatedAtUtc + assetState.Policy.CacheTtl
            : null;

        if (expiresAtUtc is not null && DateTimeOffset.UtcNow > expiresAtUtc.Value && !assetState.Policy.LongTermCache)
        {
            return null;
        }

        return new AssetCatalogItem(
            AssetId: assetState.AssetId,
            Url: assetState.Url,
            Category: assetState.Category,
            Version: assetState.Version,
            Source: assetState.Source,
            Policy: assetState.Policy,
            CreatedAtUtc: assetState.CreatedAtUtc,
            ExpiresAtUtc: expiresAtUtc);
    }

    public IReadOnlyList<AssetCatalogItem> List() =>
        _assets
            .Values
            .Select(state => new AssetCatalogItem(
                AssetId: state.AssetId,
                Url: state.Url,
                Category: state.Category,
                Version: state.Version,
                Source: state.Source,
                Policy: state.Policy,
                CreatedAtUtc: state.CreatedAtUtc,
                ExpiresAtUtc: state.Policy.CacheTtl > TimeSpan.Zero ? state.CreatedAtUtc + state.Policy.CacheTtl : null))
            .ToList();
}
