using System.Text.Json;
using Chummer.Run.Contracts.AI;

namespace Chummer.Run.AI.Services.Gateway;

public interface IProviderAdapter
{
    AiProvider Provider { get; }
    bool Enabled { get; }
    bool PrimaryForStructuredOutput { get; }
    Task<string> GenerateAsync(ProviderRouteRequest request, CancellationToken cancellationToken);
}

public interface IProviderRouter
{
    ProviderRouteDecision Resolve(ProviderRouteRequest request);
}

public sealed class ProviderRouter : IProviderRouter
{
    private readonly IReadOnlyDictionary<AiProvider, bool> _providerEnabled;

    public ProviderRouter(IConfiguration configuration)
    {
        var section = ResolveProvidersSection(configuration);
        _providerEnabled = new Dictionary<AiProvider, bool>
        {
            [AiProvider.AiMagicx] = IsEnabled(section, AiProvider.AiMagicx),
            [AiProvider.OneMinAi] = IsEnabled(section, AiProvider.OneMinAi),
            [AiProvider.BrowserAct] = IsEnabled(section, AiProvider.BrowserAct),
            [AiProvider.ChatPlayground] = IsEnabled(section, AiProvider.ChatPlayground),
            [AiProvider.PromptingSystems] = IsEnabled(section, AiProvider.PromptingSystems),
            [AiProvider.MarkupGo] = IsEnabled(section, AiProvider.MarkupGo),
            [AiProvider.PeekShot] = IsEnabled(section, AiProvider.PeekShot)
        };
    }

    public ProviderRouteDecision Resolve(ProviderRouteRequest request)
    {
        if (_providerEnabled.Values.All(enabled => !enabled))
        {
            return new ProviderRouteDecision(
                Provider: AiProvider.AiMagicx,
                Reason: "No provider adapters are enabled in config.",
                FallbackUsed: true);
        }

        var preferred = ParsePreferred(request.PreferredProvider);
        if (preferred.HasValue && IsEnabled(preferred.Value))
        {
            return new ProviderRouteDecision(
                Provider: preferred.Value,
                Reason: "Preferred provider requested and enabled.",
                FallbackUsed: false);
        }

        if (request.StructuredOutput && IsEnabled(AiProvider.AiMagicx))
        {
            return new ProviderRouteDecision(
                Provider: AiProvider.AiMagicx,
                Reason: "Structured request uses primary AI Magicx adapter.",
                FallbackUsed: false);
        }

        if (IsEnabled(AiProvider.AiMagicx))
        {
            return new ProviderRouteDecision(
                Provider: AiProvider.AiMagicx,
                Reason: "Default primary adapter for tool-rich workflow.",
                FallbackUsed: false);
        }

        if (IsEnabled(AiProvider.OneMinAi))
        {
            return new ProviderRouteDecision(
                Provider: AiProvider.OneMinAi,
                Reason: "AI Magicx disabled; fallback to 1min.AI for lower-cost path.",
                FallbackUsed: true);
        }

        if (IsEnabled(AiProvider.ChatPlayground))
        {
            return new ProviderRouteDecision(
                Provider: AiProvider.ChatPlayground,
                Reason: "Both primary and fallback adapters are disabled; using eval-only adapter.",
                FallbackUsed: true);
        }

        if (IsEnabled(AiProvider.BrowserAct))
        {
            return new ProviderRouteDecision(
                Provider: AiProvider.BrowserAct,
                Reason: "No preferred provider available; browser adapter selected as last-chance path.",
                FallbackUsed: true);
        }

        return new ProviderRouteDecision(
            Provider: AiProvider.AiMagicx,
            Reason: "No configured fallback enabled; routed to primary provider for evaluation only.",
            FallbackUsed: true);
    }

    private bool IsEnabled(AiProvider provider)
    {
        if (_providerEnabled.TryGetValue(provider, out var enabled))
        {
            return enabled;
        }

        return false;
    }

    private static AiProvider? ParsePreferred(string? preferredProvider)
    {
        if (string.IsNullOrWhiteSpace(preferredProvider))
        {
            return null;
        }

        if (Enum.TryParse<AiProvider>(preferredProvider, true, out var parsed))
        {
            return parsed;
        }

        return preferredProvider.Equals("aimagicx", StringComparison.OrdinalIgnoreCase)
            ? AiProvider.AiMagicx
            : preferredProvider.Equals("1minai", StringComparison.OrdinalIgnoreCase)
                ? AiProvider.OneMinAi
                : null;
    }

    private static IConfigurationSection ResolveProvidersSection(IConfiguration configuration)
    {
        var section = configuration.GetSection("AiGateway:Providers");
        if (section.Exists())
        {
            return section;
        }

        return configuration.GetSection("Providers");
    }

    private static bool IsEnabled(IConfigurationSection section, AiProvider provider)
    {
        var providerKey = provider switch
        {
            AiProvider.AiMagicx => "AiMagicx",
            AiProvider.OneMinAi => "OneMinAi",
            AiProvider.BrowserAct => "BrowserAct",
            AiProvider.ChatPlayground => "ChatPlayground",
            AiProvider.PromptingSystems => "PromptingSystems",
            AiProvider.MarkupGo => "MarkupGo",
            AiProvider.PeekShot => "PeekShot",
            _ => provider.ToString()
        };

        var defaultEnabled = provider switch
        {
            AiProvider.AiMagicx => true,
            AiProvider.OneMinAi => true,
            _ => false
        };

        return section.GetValue<bool?>($"{providerKey}:Enabled") ?? defaultEnabled;
    }
}

public sealed class MockProviderAdapter : IProviderAdapter
{
    private readonly AiProvider _provider;
    private readonly bool _enabled;
    private readonly bool _primaryForStructuredOutput;

    public MockProviderAdapter(AiProvider provider, bool enabled, bool primaryForStructuredOutput)
    {
        _provider = provider;
        _enabled = enabled;
        _primaryForStructuredOutput = primaryForStructuredOutput;
    }

    public AiProvider Provider => _provider;

    public bool Enabled => _enabled;

    public bool PrimaryForStructuredOutput => _primaryForStructuredOutput;

    public Task<string> GenerateAsync(ProviderRouteRequest request, CancellationToken cancellationToken)
    {
        if (!_enabled)
        {
            throw new InvalidOperationException($"{_provider} is disabled in this environment.");
        }

        var payload = new
        {
            provider = _provider.ToString(),
            purpose = request.Purpose,
            structured = request.StructuredOutput,
            temperature = request.Temperature,
            maxTokens = request.MaxTokens,
            promptPreview = request.Prompt.Length <= 120 ? request.Prompt : request.Prompt[..120],
            timestamp = DateTimeOffset.UtcNow,
            signature = $"{_provider}:{request.Purpose}:{request.Prompt.GetHashCode():X8}"
        };

        if (request.StructuredOutput)
        {
            return Task.FromResult(
                JsonSerializer.Serialize(new { success = true, provider = _provider.ToString(), payload = payload, evidence = new[] { "mock-grounding", request.Purpose } }));
        }

        var renderedPrompt = request.Prompt.Replace("\n", " ", StringComparison.Ordinal);
        return Task.FromResult(
            $"[{_provider}] scaffold output for '{request.Purpose}' using signature {payload.signature}. Prompt preview: {renderedPrompt}");
    }
}
