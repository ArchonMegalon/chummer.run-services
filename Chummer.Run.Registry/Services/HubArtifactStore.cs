using Chummer.Run.Contracts.Registry;
using System.Collections.Concurrent;

namespace Chummer.Run.Registry.Services;

public interface IHubArtifactStore
{
    HubArtifactMetadata UpsertArtifact(HubArtifactCreateRequest request);
    HubArtifactMetadata? GetArtifact(string id);
    IReadOnlyList<HubArtifactMetadata> Search(string? query, HubArtifactKind? kind, HubArtifactState? state, int page, int pageSize);
    int SearchCount(string? query, HubArtifactKind? kind, HubArtifactState? state);
    RegistryProjectionResponse? GetProjection(string id);
    IReadOnlyList<RegistryProjectionResponse> SearchProjections(string? query, HubArtifactKind? kind, HubArtifactState? state, int page, int pageSize);
    int SearchProjectionCount(string? query, HubArtifactKind? kind, HubArtifactState? state);
    HubArtifactInstallProjection? GetInstallProjection(string id);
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
        public string? SupersededByArtifactId { get; set; }
        public required DateTimeOffset CreatedAtUtc { get; init; }
        public DateTimeOffset UpdatedAtUtc { get; set; }
        public DateTimeOffset? LifecycleChangedAtUtc { get; set; }
        public int InstallCount { get; set; }
        public int ActiveRuntimeRefCount { get; set; }
        public DateTimeOffset LastInstalledAtUtc { get; set; }
        public List<double> ReviewScores { get; } = new();
    }

    private readonly ConcurrentDictionary<string, HubArtifactInternal> _artifacts = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();

    public HubArtifactMetadata UpsertArtifact(HubArtifactCreateRequest request)
    {
        var id = $"artifact_{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;

        var metadata = new HubArtifactInternal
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
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            LifecycleChangedAtUtc = null,
            LastInstalledAtUtc = DateTimeOffset.MinValue
        };
        _artifacts[id] = metadata;
        return ToMetadata(metadata);
    }

    public HubArtifactMetadata? GetArtifact(string id)
    {
        return _artifacts.TryGetValue(id, out var metadata) ? ToMetadata(metadata) : null;
    }

    public IReadOnlyList<HubArtifactMetadata> Search(string? query, HubArtifactKind? kind, HubArtifactState? state, int page, int pageSize) =>
        FilterArtifacts(query, kind, state)
            .Select(ToMetadata)
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Max(1, pageSize))
            .ToList();

    public int SearchCount(string? query, HubArtifactKind? kind, HubArtifactState? state) =>
        FilterArtifacts(query, kind, state).Count();

    public RegistryProjectionResponse? GetProjection(string id)
    {
        return _artifacts.TryGetValue(id, out var entry) ? ToProjection(entry) : null;
    }

    public IReadOnlyList<RegistryProjectionResponse> SearchProjections(string? query, HubArtifactKind? kind, HubArtifactState? state, int page, int pageSize) =>
        FilterArtifacts(query, kind, state)
            .Select(ToProjection)
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Max(1, pageSize))
            .ToList();

    public int SearchProjectionCount(string? query, HubArtifactKind? kind, HubArtifactState? state) =>
        SearchCount(query, kind, state);

    public HubArtifactInstallProjection? GetInstallProjection(string id)
    {
        return _artifacts.TryGetValue(id, out var entry) ? ToInstallProjection(entry) : null;
    }

    public HubArtifactStateResponse ChangeState(string id, HubArtifactStateChangeRequest request)
    {
        if (!_artifacts.TryGetValue(id, out var entry))
        {
            return new HubArtifactStateResponse(
                Id: id,
                Kind: HubArtifactKind.RulePack,
                Version: "0.0.0",
                State: HubArtifactState.Active,
                StateReason: $"Artifact '{id}' was not found.",
                SupersededByArtifactId: null,
                ChangedAtUtc: DateTimeOffset.UtcNow);
        }

        lock (_sync)
        {
            if (!IsTransitionAllowed(entry.State, request.TargetState))
            {
                return new HubArtifactStateResponse(
                    Id: entry.Id,
                    Kind: entry.Kind,
                    Version: entry.Version,
                    State: entry.State,
                    StateReason: $"Transition from {entry.State} to {request.TargetState} is not allowed.",
                    SupersededByArtifactId: entry.SupersededByArtifactId,
                    ChangedAtUtc: entry.LifecycleChangedAtUtc ?? entry.UpdatedAtUtc);
            }

            if (request.TargetState == HubArtifactState.Superseded && string.IsNullOrWhiteSpace(request.SupersededByArtifactId))
            {
                return new HubArtifactStateResponse(
                    Id: entry.Id,
                    Kind: entry.Kind,
                    Version: entry.Version,
                    State: entry.State,
                    StateReason: "Superseded state requires a replacement artifact id.",
                    SupersededByArtifactId: entry.SupersededByArtifactId,
                    ChangedAtUtc: entry.LifecycleChangedAtUtc ?? entry.UpdatedAtUtc);
            }

            entry.State = request.TargetState;
            entry.StateReason = request.Reason;
            entry.SupersededByArtifactId = request.TargetState == HubArtifactState.Superseded
                ? request.SupersededByArtifactId?.Trim()
                : entry.SupersededByArtifactId;
            entry.UpdatedAtUtc = DateTimeOffset.UtcNow;
            entry.LifecycleChangedAtUtc = entry.UpdatedAtUtc;
        }

        return new HubArtifactStateResponse(
            Id: entry.Id,
            Kind: entry.Kind,
            Version: entry.Version,
            State: entry.State,
            StateReason: entry.StateReason,
            SupersededByArtifactId: entry.SupersededByArtifactId,
            ChangedAtUtc: entry.LifecycleChangedAtUtc ?? entry.UpdatedAtUtc);
    }

    public IReadOnlyList<HubArtifactMetadata> ListByState(HubArtifactState state) =>
        _artifacts.Values
            .Where(item => item.State == state)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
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

        return new HubArtifactDeleteAttemptResponse(
            Id: id,
            Accepted: false,
            Message: "Hard-delete is disabled for Hub artifacts. Use delist, deprecate, or supersede lifecycle states instead.",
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
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                LastInstalledAtUtc = installEvent.InstalledAtUtc
            };
            _artifacts[id] = entry;
        }

        lock (_sync)
        {
            entry.InstallCount++;
            if (installEvent.ActiveRuntimeRef)
            {
                entry.ActiveRuntimeRefCount++;
            }

            if (installEvent.InstalledAtUtc > entry.LastInstalledAtUtc)
            {
                entry.LastInstalledAtUtc = installEvent.InstalledAtUtc;
            }

            entry.UpdatedAtUtc = DateTimeOffset.UtcNow;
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
            return new HubReviewListResponse(
                ArtifactId: artifactId,
                AverageScore: 0,
                ReviewCount: 0,
                Reviews: Array.Empty<HubReviewResponse>());
        }

        if (request.Score is >= 0 and <= 10)
        {
            lock (_sync)
            {
                entry.ReviewScores.Add(request.Score);
                entry.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }
        }

        double average;
        int reviewCount;
        lock (_sync)
        {
            reviewCount = entry.ReviewScores.Count;
            average = reviewCount == 0 ? 0 : entry.ReviewScores.Average();
        }

        var reviews = new List<HubReviewResponse>
        {
            new(
                ArtifactId: artifactId,
                AverageScore: average,
                ReviewCount: reviewCount)
        };
        return new HubReviewListResponse(
            ArtifactId: artifactId,
            AverageScore: average,
            ReviewCount: reviewCount,
            Reviews: reviews);
    }

    private IEnumerable<HubArtifactInternal> FilterArtifacts(string? query, HubArtifactKind? kind, HubArtifactState? state)
    {
        var normalized = NormalizeQuery(query);
        return _artifacts.Values
            .Where(item =>
                (string.IsNullOrWhiteSpace(normalized)
                 || item.Id.Contains(normalized, StringComparison.OrdinalIgnoreCase)
                 || item.Name.Contains(normalized, StringComparison.OrdinalIgnoreCase))
                && (kind is null || item.Kind == kind.Value)
                && (state is null || item.State == state.Value))
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Version, StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeQuery(string? query) => (query ?? string.Empty).Trim();

    private static bool AcceptingNewInstalls(HubArtifactInternal artifact) =>
        artifact.State == HubArtifactState.Active;

    private static bool IsTransitionAllowed(HubArtifactState current, HubArtifactState target)
    {
        if (current == target)
        {
            return true;
        }

        return current switch
        {
            HubArtifactState.Active => target is HubArtifactState.Delisted or HubArtifactState.Deprecated or HubArtifactState.Superseded or HubArtifactState.BannedButRetained,
            HubArtifactState.Delisted => target is HubArtifactState.Deprecated or HubArtifactState.Superseded or HubArtifactState.BannedButRetained,
            HubArtifactState.Deprecated => target is HubArtifactState.Delisted or HubArtifactState.Superseded or HubArtifactState.BannedButRetained,
            HubArtifactState.Superseded => target is HubArtifactState.Delisted or HubArtifactState.Deprecated or HubArtifactState.BannedButRetained,
            HubArtifactState.BannedButRetained => false,
            _ => false
        };
    }

    private HubArtifactMetadata ToMetadata(HubArtifactInternal internalState)
    {
        int reviewCount;
        double averageScore;
        lock (_sync)
        {
            reviewCount = internalState.ReviewScores.Count;
            averageScore = reviewCount == 0 ? 0 : internalState.ReviewScores.Average();
        }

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
            SupersededByArtifactId: internalState.SupersededByArtifactId,
            ImmutableRetentionRequired: true,
            InstallCount: internalState.InstallCount,
            ActiveRuntimeRefCount: internalState.ActiveRuntimeRefCount,
            ReviewCount: reviewCount,
            AverageReviewScore: averageScore,
            CreatedAtUtc: internalState.CreatedAtUtc,
            UpdatedAtUtc: internalState.UpdatedAtUtc,
            LifecycleChangedAtUtc: internalState.LifecycleChangedAtUtc);
    }

    private RegistryProjectionResponse ToProjection(HubArtifactInternal internalState) =>
        new(
            Id: internalState.Id,
            Name: internalState.Name,
            Kind: internalState.Kind.ToString(),
            Version: internalState.Version,
            Summary: internalState.Summary ?? string.Empty,
            State: internalState.State.ToString(),
            StateReason: internalState.StateReason,
            RuntimeFingerprint: internalState.RuntimeFingerprint,
            SupersededByArtifactId: internalState.SupersededByArtifactId,
            AcceptingNewInstalls: AcceptingNewInstalls(internalState),
            ImmutableRetentionRequired: true,
            InstallCount: internalState.InstallCount,
            ActiveRuntimeRefCount: internalState.ActiveRuntimeRefCount,
            CreatedAtUtc: internalState.CreatedAtUtc,
            UpdatedAtUtc: internalState.UpdatedAtUtc,
            LifecycleChangedAtUtc: internalState.LifecycleChangedAtUtc);

    private HubArtifactInstallProjection ToInstallProjection(HubArtifactInternal internalState) =>
        new(
            ArtifactId: internalState.Id,
            Kind: internalState.Kind,
            Version: internalState.Version,
            State: internalState.State,
            SupersededByArtifactId: internalState.SupersededByArtifactId,
            ImmutableRetentionRequired: true,
            AcceptingNewInstalls: AcceptingNewInstalls(internalState),
            InstallCount: internalState.InstallCount,
            ActiveRuntimeRefCount: internalState.ActiveRuntimeRefCount,
            HasInstallReferences: internalState.InstallCount > 0,
            HasRuntimeReferences: internalState.ActiveRuntimeRefCount > 0,
            LastInstalledAtUtc: internalState.LastInstalledAtUtc);
}
