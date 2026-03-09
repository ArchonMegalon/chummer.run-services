using Chummer.Run.Contracts.AI;

namespace Chummer.Run.AI.Services.Lore;

public interface ILoreService
{
    void Ingest(LoreIngestionRequest request);
    LoreSearchResult Search(LoreSearchRequest request);
}

public interface IPersonaMemoryService
{
    PersonaMemoryResult Search(string sessionId, PersonaMemoryQuery query);
    void Upsert(string sessionId, PersonaMemoryCard card);
}

public sealed class LoreService : ILoreService, IPersonaMemoryService
{
    private sealed record LoreChunkState(
        LoreChunk Chunk,
        DateTimeOffset IngestedAtUtc);

    private readonly Dictionary<string, LoreChunkState> _loreByChunkId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, PersonaMemoryCard>> _sessionPersonaIndex = new();
    private readonly object _guard = new();

    public void Ingest(LoreIngestionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChunkId) || string.IsNullOrWhiteSpace(request.Content))
        {
            return;
        }

        var lore = new LoreChunk(
            request.ChunkId,
            request.Source,
            request.Jurisdiction,
            request.District,
            request.TopicTags,
            request.CampaignScope,
            request.PackProfileLinkage,
            request.Content);

        lock (_guard)
        {
            _loreByChunkId[request.ChunkId] = new LoreChunkState(
                Chunk: lore,
                IngestedAtUtc: DateTimeOffset.UtcNow);
        }
    }

    public LoreSearchResult Search(LoreSearchRequest request)
    {
        lock (_guard)
        {
            var requestedDistrict = request.District?.Trim();
            var requestedTopic = request.TopicTag?.Trim();
            var requestedCampaign = request.CampaignScope?.Trim();
            var maxItems = Math.Max(1, request.MaxItems);
            var hasFilters = !string.IsNullOrWhiteSpace(requestedDistrict)
                || !string.IsNullOrWhiteSpace(requestedTopic)
                || !string.IsNullOrWhiteSpace(requestedCampaign);

            var chunks = _loreByChunkId.Values
                .Select(state => new
                {
                    state.Chunk,
                    state.IngestedAtUtc,
                    Score = ScoreLoreChunk(state.Chunk, requestedDistrict, requestedTopic, requestedCampaign)
                })
                .Where(candidate => !hasFilters || candidate.Score > 0)
                .OrderByDescending(candidate => candidate.Score)
                .ThenByDescending(candidate => candidate.IngestedAtUtc)
                .Take(maxItems)
                .Select(candidate => candidate.Chunk)
                .ToList();

            return new LoreSearchResult(
                Query: string.Join(" | ", new[] { requestedDistrict, requestedTopic, requestedCampaign }.Where(static item => !string.IsNullOrWhiteSpace(item))),
                Chunks: chunks,
                GeneratedAtUtc: DateTimeOffset.UtcNow);
        }
    }

    public PersonaMemoryResult Search(string sessionId, PersonaMemoryQuery query)
    {
        lock (_guard)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                return EmptyPersonaResult(query);
            }

            if (!_sessionPersonaIndex.TryGetValue(sessionId, out var cardsById))
            {
                return EmptyPersonaResult(query);
            }

            var scopeRequested = HasContextScope(query);
            var byRelevance = cardsById.Values
                .Select(card => new
                {
                    Card = card,
                    Score = ScorePersonaCard(card, query),
                    MatchesScope = MatchesPersonaScope(card, query)
                })
                .Where(candidate => candidate.MatchesScope)
                .Where(candidate => !scopeRequested || candidate.Score > 0)
                .OrderByDescending(candidate => candidate.Score)
                .ThenByDescending(candidate => candidate.Card.UpdatedAtUtc)
                .ThenBy(candidate => candidate.Card.CardId ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => candidate.Card.PersonaId)
                .Take(Math.Max(0, query.TopK))
                .Select(candidate => candidate.Card)
                .ToList();

            return new PersonaMemoryResult(
                SessionId: query.SessionId ?? string.Empty,
                Cards: byRelevance,
                Retrieved: byRelevance.Count,
                PersonaId: query.PersonaId,
                LocationId: query.LocationId,
                Location: query.Location,
                SessionContext: NormalizeValues(query.SessionContext));
        }
    }

    public void Upsert(string sessionId, PersonaMemoryCard card)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(card.PersonaId))
        {
            return;
        }

        lock (_guard)
        {
            if (!_sessionPersonaIndex.TryGetValue(sessionId, out var cardsById))
            {
                cardsById = new Dictionary<string, PersonaMemoryCard>(StringComparer.OrdinalIgnoreCase);
                _sessionPersonaIndex[sessionId] = cardsById;
            }

            cardsById[ResolveCardKey(card)] = card with
            {
                SceneIds = NormalizeValues(card.SceneIds),
                SessionContextTags = NormalizeValues(card.SessionContextTags)
            };
        }
    }

    private static int ScoreLoreChunk(
        LoreChunk chunk,
        string? district,
        string? topicTag,
        string? campaignScope)
    {
        var score = 0;

        if (!string.IsNullOrWhiteSpace(district))
        {
            if (string.Equals(chunk.District, district, StringComparison.OrdinalIgnoreCase))
            {
                score += 8;
            }
            else if (chunk.District.Contains(district, StringComparison.OrdinalIgnoreCase))
            {
                score += 5;
            }
            else
            {
                return 0;
            }
        }

        if (!string.IsNullOrWhiteSpace(topicTag))
        {
            score += MatchText(chunk.TopicTags, topicTag, exactWeight: 6, containsWeight: 4);
            score += MatchText(chunk.Content, topicTag, exactWeight: 3, containsWeight: 2);
        }

        if (!string.IsNullOrWhiteSpace(campaignScope))
        {
            score += MatchText(chunk.CampaignScope, campaignScope, exactWeight: 5, containsWeight: 3);
            score += MatchText(chunk.Content, campaignScope, exactWeight: 2, containsWeight: 1);
        }

        return score == 0 && string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(topicTag) && string.IsNullOrWhiteSpace(campaignScope)
            ? 1
            : score;
    }

    private static int ScorePersonaCard(PersonaMemoryCard card, PersonaMemoryQuery query)
    {
        var score = 0;
        if (!string.IsNullOrWhiteSpace(query.PersonaId)
            && string.Equals(card.PersonaId, query.PersonaId, StringComparison.OrdinalIgnoreCase))
        {
            score += 40;
        }

        if (!string.IsNullOrWhiteSpace(query.LocationId))
        {
            score += MatchText(card.LocationId, query.LocationId, exactWeight: 18, containsWeight: 12);
        }

        if (!string.IsNullOrWhiteSpace(query.Location))
        {
            score += MatchText(card.Location, query.Location, exactWeight: 16, containsWeight: 10);
            score += MatchText(string.Join(' ', card.SceneIds ?? Array.Empty<string>()), query.Location, exactWeight: 8, containsWeight: 5);
        }

        var searchable = string.Join(' ', new[]
        {
            card.StaticCard,
            card.RelationshipState,
            card.EpisodicMemory,
            card.HiddenPlotMemory,
            card.LocationId,
            card.Location,
            string.Join(' ', card.SceneIds ?? Array.Empty<string>()),
            string.Join(' ', card.SessionContextTags ?? Array.Empty<string>())
        });
        foreach (var token in Tokenize(query.SceneId))
        {
            score += MatchText(searchable, token, exactWeight: 6, containsWeight: 4);
        }

        foreach (var token in EnumerateQueryContextTokens(query))
        {
            score += MatchText(searchable, token, exactWeight: 7, containsWeight: 5);
        }

        return score == 0 && !HasContextScope(query) ? 1 : score;
    }

    private static PersonaMemoryResult EmptyPersonaResult(PersonaMemoryQuery query) =>
        new(
            SessionId: query.SessionId ?? string.Empty,
            Cards: Array.Empty<PersonaMemoryCard>(),
            Retrieved: 0,
            PersonaId: query.PersonaId,
            LocationId: query.LocationId,
            Location: query.Location,
            SessionContext: NormalizeValues(query.SessionContext));

    private static bool MatchesPersonaScope(PersonaMemoryCard card, PersonaMemoryQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.PersonaId)
            && !string.Equals(card.PersonaId, query.PersonaId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(query.LocationId)
            && !MatchesScopedText(card.LocationId, query.LocationId))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(query.Location)
            && !MatchesScopedText(card.Location, query.Location)
            && !(card.SceneIds?.Any(scene => scene.Contains(query.Location, StringComparison.OrdinalIgnoreCase)) ?? false)
            && !card.EpisodicMemory.Contains(query.Location, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool MatchesScopedText(string? candidate, string scope) =>
        !string.IsNullOrWhiteSpace(candidate)
        && (string.Equals(candidate.Trim(), scope, StringComparison.OrdinalIgnoreCase)
            || candidate.Contains(scope, StringComparison.OrdinalIgnoreCase));

    private static bool HasContextScope(PersonaMemoryQuery query) =>
        !string.IsNullOrWhiteSpace(query.SceneId)
        || !string.IsNullOrWhiteSpace(query.PersonaId)
        || !string.IsNullOrWhiteSpace(query.LocationId)
        || !string.IsNullOrWhiteSpace(query.Location)
        || (query.SessionContext?.Count ?? 0) > 0;

    private static string ResolveCardKey(PersonaMemoryCard card)
    {
        if (!string.IsNullOrWhiteSpace(card.CardId))
        {
            return card.CardId;
        }

        var sceneScope = string.Join('|', NormalizeValues(card.SceneIds));
        var contextScope = string.Join('|', NormalizeValues(card.SessionContextTags));
        return string.Join("::", new[]
        {
            card.PersonaId.Trim(),
            card.LocationId?.Trim() ?? string.Empty,
            card.Location?.Trim() ?? string.Empty,
            sceneScope,
            contextScope
        });
    }

    private static IReadOnlyList<string> NormalizeValues(IReadOnlyList<string>? values) =>
        values is null
            ? Array.Empty<string>()
            : values
                .Where(static value => !string.IsNullOrWhiteSpace(value))
                .Select(static value => value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

    private static IEnumerable<string> EnumerateQueryContextTokens(PersonaMemoryQuery query)
    {
        foreach (var token in Tokenize(query.SceneId))
        {
            yield return token;
        }

        foreach (var token in NormalizeValues(query.SessionContext).SelectMany(Tokenize))
        {
            yield return token;
        }
    }

    private static int MatchText(string? source, string target, int exactWeight, int containsWeight)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
        {
            return 0;
        }

        if (string.Equals(source.Trim(), target, StringComparison.OrdinalIgnoreCase))
        {
            return exactWeight;
        }

        return source.Contains(target, StringComparison.OrdinalIgnoreCase)
            ? containsWeight
            : 0;
    }

    private static string[] Tokenize(string? source) =>
        string.IsNullOrWhiteSpace(source)
            ? Array.Empty<string>()
            : source.Split([' ', ',', ';', '|', '/', '\\', '-', '_'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
