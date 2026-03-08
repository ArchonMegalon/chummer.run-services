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
    private readonly Dictionary<string, List<LoreChunk>> _loreByJurisdiction = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, PersonaMemoryCard>> _sessionPersonaIndex = new();
    private readonly object _guard = new();

    public void Ingest(LoreIngestionRequest request)
    {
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
            if (!_loreByJurisdiction.TryGetValue(request.Jurisdiction, out var list))
            {
                list = new List<LoreChunk>();
                _loreByJurisdiction[request.Jurisdiction] = list;
            }

            list.Add(lore);
        }
    }

    public LoreSearchResult Search(LoreSearchRequest request)
    {
        lock (_guard)
        {
            var requestedDistrict = request.District?.Trim();
            var queryPieces = new[]
            {
                request.TopicTag,
                request.CampaignScope
            }.Where(item => !string.IsNullOrWhiteSpace(item))
             .ToArray();

            var chunks = _loreByJurisdiction.Values
                .SelectMany(section => section)
                .Where(chunk =>
                    (string.IsNullOrWhiteSpace(requestedDistrict) || chunk.District.Contains(requestedDistrict, StringComparison.OrdinalIgnoreCase))
                    && (queryPieces.Length == 0 || queryPieces.Any(piece => chunk.TopicTags.Contains(piece!, StringComparison.OrdinalIgnoreCase) || chunk.CampaignScope.Contains(piece!, StringComparison.OrdinalIgnoreCase))))
                .Take(request.MaxItems)
                .ToList();

            return new LoreSearchResult(
                Query: string.Join(", ", request.TopicTag, request.CampaignScope),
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
                .OrderByDescending(card => card.UpdatedAtUtc)
                .ThenBy(card => card.PersonaId)
                .Take(Math.Max(0, query.TopK))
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
}
