using Chummer.Run.Contracts.AI;
using Chummer.Run.AI.Services.Gateway;
using Chummer.Run.AI.Services.Assets;
using Chummer.Run.AI.Services.Creative;
using Chummer.Run.AI.Services.Lore;
using Chummer.Run.AI.Services.Session;
using Chummer.Run.AI.Services.Spider;
using Chummer.Run.AI.Services.Transcription;
using Chummer.Run.AI.Services.Newspaper;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSingleton<IProviderRouter, ProviderRouter>();
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.AiMagicx, section.GetValue<bool?>("AiMagicx:Enabled") ?? true, true);
});
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.OneMinAi, section.GetValue<bool?>("OneMinAi:Enabled") ?? true, true);
});
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.BrowserAct, section.GetValue<bool?>("BrowserAct:Enabled") ?? false, false);
});
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.ChatPlayground, section.GetValue<bool?>("ChatPlayground:Enabled") ?? false, false);
});
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.PromptingSystems, section.GetValue<bool?>("PromptingSystems:Enabled") ?? false, false);
});
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.MarkupGo, section.GetValue<bool?>("MarkupGo:Enabled") ?? false, false);
});
builder.Services.AddSingleton<IProviderAdapter>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var section = ResolveProviderSection(configuration);
    return new MockProviderAdapter(AiProvider.PeekShot, section.GetValue<bool?>("PeekShot:Enabled") ?? false, false);
});
builder.Services.AddSingleton<IPromptRegistry, PromptRegistry>();
builder.Services.AddSingleton<IAiGatewayService, AiGatewayService>();
builder.Services.AddSingleton<IAiBudgetService, AiBudgetService>();
builder.Services.AddSingleton<IConversationStore, ConversationStore>();
builder.Services.AddSingleton<IEvaluationStore, EvaluationStore>();
builder.Services.AddSingleton<IAssetLifecycleService, AssetLifecycleService>();
builder.Services.AddSingleton<IMediaRenderJobService, MediaRenderJobService>();
builder.Services.AddSingleton<IPortraitForgeService, PortraitForgeService>();
builder.Services.AddSingleton<IPacketFactoryService, PacketFactoryService>();
builder.Services.AddSingleton<INewsNetworkService, NewsNetworkService>();
builder.Services.AddSingleton<IRouteCinemaService, RouteCinemaService>();
builder.Services.AddSingleton<IShadowfeedService, ShadowfeedService>();
builder.Services.AddSingleton<INpcMessageVideoService, NpcMessageVideoService>();
builder.Services.AddSingleton<ISessionLedgerService, SessionLedgerService>();
builder.Services.AddSingleton<ISessionMemoryService, SessionMemoryService>();
builder.Services.AddSingleton<ISessionRuntimeBundleService, SessionRuntimeBundleService>();
builder.Services.AddSingleton<IFastSignalDetector, FastSignalDetector>();
builder.Services.AddSingleton<ISpiderDeepIngestionService, SpiderDeepIngestionService>();
builder.Services.AddSingleton<IDirectorPolicyEngine, DirectorPolicyEngine>();
builder.Services.AddSingleton<IInterruptionBudgetService, InterruptionBudgetService>();
builder.Services.AddSingleton<IDeliveryOutboxService, DeliveryOutboxService>();
builder.Services.AddSingleton<ISpiderCardActionService, SpiderCardActionService>();
builder.Services.AddSingleton<LoreService>();
builder.Services.AddSingleton<ILoreService>(sp => sp.GetRequiredService<LoreService>());
builder.Services.AddSingleton<IPersonaMemoryService>(sp => sp.GetRequiredService<LoreService>());
builder.Services.AddSingleton<INewspaperValidationService, NewspaperValidationService>();
builder.Services.AddSingleton<INewspaperCompositionService, NewspaperCompositionService>();
builder.Services.AddSingleton<INewspaperHtmlRenderer, NewspaperHtmlRenderer>();
builder.Services.AddSingleton<ITranscriptionProvider, LocalTranscriptionProvider>();

builder.Services.AddHttpClient<IBrowserActClient, BrowserActClient>(client =>
{
    var baseUrl = ResolveProviderSetting(builder.Configuration, "BrowserAct", "BaseUrl", "https://api.browseract.example");
    client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
});

builder.Services.AddHttpClient<IPeekShotClient, PeekShotClient>(client =>
{
    var baseUrl = ResolveProviderSetting(builder.Configuration, "PeekShot", "BaseUrl", "https://api.peekshot.example");
    client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
});

builder.Services.AddHttpClient<IMarkupGoClient, MarkupGoClient>(client =>
{
    var baseUrl = ResolveProviderSetting(builder.Configuration, "MarkupGo", "BaseUrl", "https://api.markupgo.example");
    client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
});

var app = builder.Build();

// Configure the HTTP request pipeline.

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

static IConfigurationSection ResolveProviderSection(IConfiguration configuration)
{
    var section = configuration.GetSection("AiGateway:Providers");
    if (section.Exists())
    {
        return section;
    }

    return configuration.GetSection("Providers");
}

static string ResolveProviderSetting(
    IConfiguration configuration,
    string provider,
    string key,
    string fallback)
{
    var section = ResolveProviderSection(configuration);
    return section[$"{provider}:{key}"] ?? fallback;
}
