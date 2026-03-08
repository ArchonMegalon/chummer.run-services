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
                return new PersonaMemoryResult(query.SessionId ?? string.Empty, Array.Empty<PersonaMemoryCard>(), 0);
            }

            if (!_sessionPersonaIndex.TryGetValue(sessionId, out var sessions))
            {
                return new PersonaMemoryResult(query.SessionId ?? string.Empty, Array.Empty<PersonaMemoryCard>(), 0);
            }

            var byRelevance = sessions.Values
                .Select(card => new
                {
                    Card = card,
                    Score = ScorePersonaCard(card, query)
                })
                .OrderByDescending(candidate => candidate.Score)
                .ThenByDescending(candidate => candidate.Card.UpdatedAtUtc)
                .ThenBy(candidate => candidate.Card.PersonaId)
                .Take(Math.Max(0, query.TopK))
                .Select(candidate => candidate.Card)
                .ToList();

            return new PersonaMemoryResult(
                PersonaId: query.SessionId ?? string.Empty,
                Cards: byRelevance,
                Retrieved: byRelevance.Count);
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
            if (!_sessionPersonaIndex.TryGetValue(sessionId, out var scenes))
            {
                scenes = new Dictionary<string, PersonaMemoryCard>(StringComparer.OrdinalIgnoreCase);
                _sessionPersonaIndex[sessionId] = scenes;
            }

            scenes[card.PersonaId] = card;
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
        var score = 1;
        var sceneTokens = Tokenize(query.SceneId);
        if (sceneTokens.Length == 0)
        {
            return score;
        }

        var searchable = string.Join(' ', new[]
        {
            card.StaticCard,
            card.RelationshipState,
            card.EpisodicMemory,
            card.HiddenPlotMemory
        });

        foreach (var token in sceneTokens)
        {
            score += MatchText(searchable, token, exactWeight: 5, containsWeight: 3);
        }

        return score;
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
