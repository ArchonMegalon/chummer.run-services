
using Chummer.Run.Contracts.Observability;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Gateway;

public interface IAiGatewayService
{
    Task<GatewayInvocation> ExecuteRouteAsync(ProviderRouteRequest request, CancellationToken cancellationToken);
    GatewayRoutePreview Preview(ProviderRouteRequest request);
    Task<GatewayStatus> GetStatusAsync();
    PipelineProjection GetGatewayPipelineProjection();
}

public sealed class AiGatewayService : IAiGatewayService
{
    private readonly IProviderRouter _router;
    private readonly IReadOnlyList<IProviderAdapter> _providers;
    private readonly IAiBudgetService _budget;
    private readonly IPromptRegistry _prompts;
    private readonly ConcurrentDictionary<string, byte> _idempotencyKeys = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<PipelineDeadLetterEntry> _deadLetters = new();
    private long _processedCount;
    private long _successCount;
    private long _failureCount;
    private long _replayCount;
    private DateTimeOffset? _lastReplayAtUtc;
    private double _estimatedCostUsd;
    private int _budgetUnitsConsumed;

    public AiGatewayService(
        IProviderRouter router,
        IEnumerable<IProviderAdapter> providers,
        IAiBudgetService budget,
        IPromptRegistry prompts)
    {
        _router = router;
        _providers = providers.ToList();
        _budget = budget;
        _prompts = prompts;
    }

    public async Task<GatewayInvocation> ExecuteRouteAsync(ProviderRouteRequest request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _processedCount);
        TrackIdempotency(request);
        var decision = _router.Resolve(request);
        var budgetSessionId = ResolveBudgetSessionId(request.SessionId, request);
        var budgetRequest = new BudgetCheckRequest(
            SessionId: budgetSessionId,
            EstimatedTokens: request.MaxTokens,
            Provider: decision.Provider);
        var budgetResult = _budget.Check(budgetRequest);
        if (!budgetResult.Allowed)
        {
            Interlocked.Increment(ref _failureCount);
            EnqueueDeadLetter(request, budgetResult.RejectedReason ?? "budget rejected");
            return new GatewayInvocation(
                Request: request,
                Decision: decision,
                Output: null,
                Success: false,
                Error: budgetResult.RejectedReason,
                Prompt: ResolvePromptResult(request));
        }

        var provider = _providers.FirstOrDefault(x => x.Provider == decision.Provider)
                       ?? throw new InvalidOperationException($"Provider adapter {decision.Provider} is not registered.");
        if (!provider.Enabled)
        {
            Interlocked.Increment(ref _failureCount);
            EnqueueDeadLetter(request, $"{decision.Provider} disabled");
            return new GatewayInvocation(
                Request: request,
                Decision: decision,
                Output: null,
                Success: false,
                Error: $"{decision.Provider} is not enabled in the current runtime configuration.",
                Prompt: ResolvePromptResult(request));
        }

        try
        {
            var output = await provider.GenerateAsync(request, cancellationToken);
            Interlocked.Increment(ref _successCount);
            Interlocked.Add(ref _budgetUnitsConsumed, Math.Max(1, request.MaxTokens / 512));
            AddEstimatedCost(decision.EstimatedCostUsd);
            return new GatewayInvocation(
                Request: request,
                Decision: decision,
                Output: output,
                Success: true,
                Error: null,
                Prompt: ResolvePromptResult(request));
        }
        catch (Exception exception)
        {
            Interlocked.Increment(ref _failureCount);
            EnqueueDeadLetter(request, exception.Message);
            return new GatewayInvocation(
                Request: request,
                Decision: decision,
                Output: null,
                Success: false,
                Error: exception.Message,
                Prompt: ResolvePromptResult(request));
        }
    }

    public GatewayRoutePreview Preview(ProviderRouteRequest request)
    {
        var decision = _router.Resolve(request);
        var budgetSessionId = ResolveBudgetSessionId(request.SessionId, request);
        var budgetResult = _budget.Preview(new BudgetCheckRequest(
            SessionId: budgetSessionId,
            EstimatedTokens: request.MaxTokens,
            Provider: decision.Provider));
        return new GatewayRoutePreview(
            Request: request,
            Decision: decision,
            EstimatedAllowed: budgetResult.Allowed,
            Reason: budgetResult.RejectedReason ?? "preview pass");
    }

    public Task<GatewayStatus> GetStatusAsync()
    {
        var budgetStatuses = _budget.AllStatuses();
        var providers = _providers
            .Select(provider => new ProviderDescriptor(
                Id: provider.Provider.ToString(),
                DisplayName: provider.Provider.ToString(),
                Enabled: provider.Enabled,
                PrimaryForTooling: provider.PrimaryForStructuredOutput))
            .ToList();

        var status = new GatewayStatus(
            Enabled: true,
            DryRunOnly: false,
            ActiveConversations: 0,
            RegisteredProviders: providers,
            PromptTemplates: _prompts.List().ToArray(),
            BudgetStatuses: budgetStatuses,
            UtcNow: DateTimeOffset.UtcNow);

        return Task.FromResult(status);
    }

    public PipelineProjection GetGatewayPipelineProjection()
    {
        var statuses = _budget.AllStatuses();
        var activeBudgetLedgers = statuses.Count(static status => status.MonthlyUsed > 0 || status.BurstUsedThisMinute > 0);
        return new PipelineProjection(
            Pipeline: "ai-gateway",
            Observability: new PipelineObservabilityProjection(
                ProcessedCount: ToInt(_processedCount),
                ActiveCount: activeBudgetLedgers,
                SucceededCount: ToInt(_successCount),
                FailedCount: ToInt(_failureCount),
                DuplicateCount: ToInt(_replayCount),
                IgnoredCount: 0),
            Idempotency: new PipelineIdempotencyProjection(
                TrackedKeys: _idempotencyKeys.Count,
                ReplayCount: ToInt(_replayCount),
                LastReplayAtUtc: _lastReplayAtUtc),
            Cost: new PipelineCostProjection(
                EstimatedUsd: Math.Round(Interlocked.CompareExchange(ref _estimatedCostUsd, 0, 0), 4),
                BudgetUnitsConsumed: _budgetUnitsConsumed),
            DeadLetter: new PipelineDeadLetterProjection(
                Count: _deadLetters.Count,
                Recent: _deadLetters.Take(25).ToArray()));
    }

    private static string ResolveBudgetSessionId(string? requestedSessionId, ProviderRouteRequest request) =>
        !string.IsNullOrWhiteSpace(requestedSessionId)
            ? requestedSessionId
            : $"route:{request.Purpose}";

    private PromptRenderResult? ResolvePromptResult(ProviderRouteRequest request)
    {
        if (request.PromptLineage is null)
        {
            return null;
        }

        return new PromptRenderResult(
            TemplateName: request.PromptLineage.TemplateName,
            Version: request.PromptLineage.TemplateVersion,
            RenderedText: request.Prompt,
            Lineage: request.PromptLineage,
            MissingInputs: false,
            UnresolvedPlaceholders: Array.Empty<string>());
    }

    private void TrackIdempotency(ProviderRouteRequest request)
    {
        var key = $"{request.SessionId ?? "none"}|{request.Purpose}|{request.MaxTokens}|{request.StructuredOutput}|{request.Prompt}";
        if (!_idempotencyKeys.TryAdd(key, 0))
        {
            Interlocked.Increment(ref _replayCount);
            _lastReplayAtUtc = DateTimeOffset.UtcNow;
        }
    }

    private void EnqueueDeadLetter(ProviderRouteRequest request, string reason)
    {
        _deadLetters.Enqueue(new PipelineDeadLetterEntry(
            ItemId: $"{request.SessionId ?? "route"}:{request.Purpose}",
            Reason: reason,
            OccurredAtUtc: DateTimeOffset.UtcNow,
            Fingerprint: request.Prompt.Length <= 64 ? request.Prompt : request.Prompt[..64]));
        while (_deadLetters.Count > 200 && _deadLetters.TryDequeue(out _))
        {
        }
    }

    private void AddEstimatedCost(double delta)
    {
        double initial, computed;
        do
        {
            initial = _estimatedCostUsd;
            computed = initial + delta;
        } while (Math.Abs(Interlocked.CompareExchange(ref _estimatedCostUsd, computed, initial) - initial) > double.Epsilon);
    }

    private static int ToInt(long value) => value > int.MaxValue ? int.MaxValue : (int)value;
}
