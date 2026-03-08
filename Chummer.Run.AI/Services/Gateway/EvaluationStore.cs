using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Gateway;

public interface IEvaluationStore
{
    EvaluationResult Add(EvaluationRequest request);
    EvaluationResult? TryGet(string requestId);
    IReadOnlyList<EvaluationResult> GetAll();
}

public sealed class EvaluationStore : IEvaluationStore
{
    private readonly ConcurrentDictionary<string, EvaluationResult> _results = new();

    public EvaluationResult Add(EvaluationRequest request)
    {
        var accepted = request.Rating is >= 1 and <= 5;
        var flags = accepted
            ? Array.Empty<string>()
            : new[] { "rating_out_of_range" };

        var result = new EvaluationResult(request.RequestId, accepted, flags);
        _results.AddOrUpdate(request.RequestId, result, static (_, existing) => result);

        return result;
    }

    public EvaluationResult? TryGet(string requestId) =>
        _results.TryGetValue(requestId, out var result) ? result : null;

    public IReadOnlyList<EvaluationResult> GetAll() => _results.Values.ToList();
}
