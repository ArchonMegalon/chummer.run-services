using Chummer.Run.Contracts.Registry;
using System.Collections.Concurrent;
namespace Chummer.Run.Registry.Services;

public interface IHubArtifactStore
{
    HubArtifactMetadata UpsertArtifact(HubArtifactCreateRequest request);
    HubArtifactMetadata? GetArtifact(string id);
    IReadOnlyList<HubArtifactMetadata> Search(string? query, int page, int pageSize);
    int SearchCount(string? query);
    HubArtifactStateResponse ChangeState(string id, HubArtifactStateChangeRequest request);
    IReadOnlyList<HubArtifactMetadata> ListByState(HubArtifactState state);
    HubArtifactDeleteAttemptResponse AttemptDelete(string id);
    HubArtifactIdentifier RegisterInstall(string id, HubInstallEvent installEvent);
    HubReviewListResponse AddReview(string artifactId, HubReviewRequest request);
}

public sealed class HubArtifactStore : IHubArtifactStore
{
    private sealed class HubArtifactInternal
    {
        public required string Id { get; init; }
        public required string Name { get; set; }
        public required HubArtifactKind Kind { get; set; }
        public required string Version { get; set; }
        public HubArtifactState State { get; set; }
        public string? Owner { get; set; }
        public string? Summary { get; set; }
        public string? RuntimeFingerprint { get; set; }
        public string? StateReason { get; set; }
        public required DateTimeOffset CreatedAtUtc { get; init; }
        public int InstallCount { get; set; }
        public int ActiveRuntimeRefCount { get; set; }
        public List<double> ReviewScores { get; set; } = new();
    }

    private readonly ConcurrentDictionary<string, HubArtifactInternal> _artifacts = new(StringComparer.OrdinalIgnoreCase);

    public HubArtifactMetadata UpsertArtifact(HubArtifactCreateRequest request)
    {
        var id = $"artifact_{Guid.NewGuid():N}";

        var metadata = _artifacts.AddOrUpdate(
            id,
            _ => new HubArtifactInternal
            {
                Id = id,
                Name = request.Name,
                Kind = request.Kind,
                Version = request.Version,
                State = HubArtifactState.Active,
                Owner = request.Owner,
                Summary = request.Summary,
                RuntimeFingerprint = request.RuntimeFingerprint,
                StateReason = request.StateReason,
                CreatedAtUtc = DateTimeOffset.UtcNow
            },
            (_, existing) =>
            {
                existing.Name = request.Name;
                existing.Kind = request.Kind;
                existing.Version = request.Version;
                existing.Owner = request.Owner;
                existing.Summary = request.Summary;
                existing.RuntimeFingerprint = request.RuntimeFingerprint;
                existing.StateReason = request.StateReason;
                return existing;
            });

        return ToMetadata(metadata);
    }

    public HubArtifactMetadata? GetArtifact(string id)
    {
        return _artifacts.TryGetValue(id, out var metadata) ? ToMetadata(metadata) : null;
    }

    public IReadOnlyList<HubArtifactMetadata> Search(string? query, int page, int pageSize)
    {
        var normalized = NormalizeQuery(query);
        var filtered = _artifacts.Values.Where(item =>
            string.IsNullOrWhiteSpace(normalized) ||
            item.Id.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
            item.Name.Contains(normalized, StringComparison.OrdinalIgnoreCase));
        return filtered.Select(ToMetadata)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Max(1, pageSize))
            .ToList();
    }

    public int SearchCount(string? query)
    {
        var normalized = NormalizeQuery(query);
        return _artifacts.Values.Count(item =>
            string.IsNullOrWhiteSpace(normalized) ||
            item.Id.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
            item.Name.Contains(normalized, StringComparison.OrdinalIgnoreCase));
    }

    public HubArtifactStateResponse ChangeState(string id, HubArtifactStateChangeRequest request)
    {
        if (!_artifacts.TryGetValue(id, out var entry))
        {
            entry = new HubArtifactInternal
            {
                Id = id,
                Name = "Unknown",
                Kind = HubArtifactKind.RulePack,
                Version = "0.0.0",
                State = HubArtifactState.Active,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _artifacts[id] = entry;
        }

        entry.State = request.TargetState;
        entry.StateReason = request.Reason;
        return new HubArtifactStateResponse(
            Id: id,
            Kind: entry.Kind,
            Version: entry.Version,
            State: entry.State,
            StateReason: entry.StateReason);
    }

    public IReadOnlyList<HubArtifactMetadata> ListByState(HubArtifactState state) =>
        _artifacts.Values
            .Where(item => item.State == state)
            .Select(ToMetadata)
            .ToList();

    public HubArtifactDeleteAttemptResponse AttemptDelete(string id)
    {
        if (!_artifacts.TryGetValue(id, out var entry))
        {
            return new HubArtifactDeleteAttemptResponse(
                Id: id,
                Accepted: false,
                Message: "Artifact not found.",
                State: HubArtifactState.Active);
        }

        if (entry.InstallCount > 0 || entry.ActiveRuntimeRefCount > 0)
        {
            return new HubArtifactDeleteAttemptResponse(
                Id: id,
                Accepted: false,
                Message: "Immutable policy prevents hard-delete after active installs or runtime references.",
                State: entry.State);
        }

        entry.State = HubArtifactState.BannedButRetained;
        return new HubArtifactDeleteAttemptResponse(
            Id: id,
            Accepted: false,
            Message: "Hard-delete is disabled. Artifact marked for retention.",
            State: entry.State);
        }

    public HubArtifactIdentifier RegisterInstall(string id, HubInstallEvent installEvent)
    {
        if (!_artifacts.TryGetValue(id, out var entry))
        {
            entry = new HubArtifactInternal
            {
                Id = id,
                Name = "Unknown",
                Kind = HubArtifactKind.RulePack,
                Version = "0.0.0",
                State = HubArtifactState.Active,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _artifacts[id] = entry;
        }

        entry.InstallCount++;
        if (installEvent.ActiveRuntimeRef)
        {
            entry.ActiveRuntimeRefCount++;
        }

        return new HubArtifactIdentifier(
            Id: id,
            Kind: entry.Kind,
            Version: entry.Version);
    }

    public HubReviewListResponse AddReview(string artifactId, HubReviewRequest request)
    {
        if (!_artifacts.TryGetValue(artifactId, out var entry))
        {
            entry = new HubArtifactInternal
            {
                Id = artifactId,
                Name = "Unknown",
                Kind = HubArtifactKind.RulePack,
                Version = "0.0.0",
                State = HubArtifactState.Active,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _artifacts[artifactId] = entry;
        }

        if (request.Score is >= 0 and <= 10)
        {
            entry.ReviewScores.Add(request.Score);
        }

        var average = entry.ReviewScores.Count == 0 ? 0 : entry.ReviewScores.Average();
        var reviews = new List<HubReviewResponse>
        {
            new(
                ArtifactId: artifactId,
                AverageScore: average,
                ReviewCount: entry.ReviewScores.Count)
        };
        return new HubReviewListResponse(
            ArtifactId: artifactId,
            AverageScore: average,
            ReviewCount: entry.ReviewScores.Count,
            Reviews: reviews);
    }

    private static string NormalizeQuery(string? query) => (query ?? string.Empty).Trim();

    private static HubArtifactMetadata ToMetadata(HubArtifactInternal internalState)
    {
        var averageScore = internalState.ReviewScores.Count == 0 ? 0 : internalState.ReviewScores.Average();
        return new HubArtifactMetadata(
            Id: internalState.Id,
            Name: internalState.Name,
            Kind: internalState.Kind,
            Version: internalState.Version,
            State: internalState.State,
            Owner: internalState.Owner,
            Summary: internalState.Summary,
            RuntimeFingerprint: internalState.RuntimeFingerprint,
            StateReason: internalState.StateReason,
            InstallCount: internalState.InstallCount,
            ActiveRuntimeRefCount: internalState.ActiveRuntimeRefCount,
            ReviewCount: internalState.ReviewScores.Count,
            AverageReviewScore: averageScore,
            CreatedAtUtc: internalState.CreatedAtUtc);
    }
}
