using Chummer.Run.Contracts.AI;

namespace Chummer.Run.AI.Services.Gateway;

public interface IAiGatewayService
{
    Task<GatewayInvocation> ExecuteRouteAsync(ProviderRouteRequest request, CancellationToken cancellationToken);
    GatewayRoutePreview Preview(ProviderRouteRequest request);
    Task<GatewayStatus> GetStatusAsync();
}

public sealed class AiGatewayService : IAiGatewayService
{
    private readonly IProviderRouter _router;
    private readonly IReadOnlyList<IProviderAdapter> _providers;
    private readonly IAiBudgetService _budget;
    private readonly IPromptRegistry _prompts;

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
        var decision = _router.Resolve(request);
        var budgetSessionId = ResolveBudgetSessionId(request.SessionId, request);
        var budgetRequest = new BudgetCheckRequest(
            SessionId: budgetSessionId,
            EstimatedTokens: request.MaxTokens,
            Provider: decision.Provider);
        var budgetResult = _budget.Check(budgetRequest);
        if (!budgetResult.Allowed)
        {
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
            return new GatewayInvocation(
                Request: request,
                Decision: decision,
                Output: null,
                Success: false,
                Error: $"{decision.Provider} is not enabled in the current runtime configuration.",
                Prompt: ResolvePromptResult(request));
        }

        var output = await provider.GenerateAsync(request, cancellationToken);

        return new GatewayInvocation(
            Request: request,
            Decision: decision,
            Output: output,
            Success: true,
            Error: null,
            Prompt: ResolvePromptResult(request));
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
}
