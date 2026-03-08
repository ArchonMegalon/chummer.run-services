using System.Net.Http.Json;

namespace Chummer.Run.AI.Services.Newspaper;

public interface IBrowserActClient
{
    Task<string> SubmitExtractionAsync(string url, CancellationToken cancellationToken);
}

public interface IPeekShotClient
{
    Task<string> CaptureScreenshotAsync(string url, CancellationToken cancellationToken);
}

public interface IMarkupGoClient
{
    Task<byte[]> RenderPdfAsync(string html, CancellationToken cancellationToken);
}

public sealed class BrowserActClient : IBrowserActClient
{
    private readonly HttpClient _httpClient;

    public BrowserActClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> SubmitExtractionAsync(string url, CancellationToken cancellationToken)
    {
        var payload = new { url };
        using var response = await _httpClient.PostAsJsonAsync("/v1/extract", payload, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}

public sealed class PeekShotClient : IPeekShotClient
{
    private readonly HttpClient _httpClient;

    public PeekShotClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> CaptureScreenshotAsync(string url, CancellationToken cancellationToken)
    {
        var payload = new { url };
        using var response = await _httpClient.PostAsJsonAsync("/v1/screenshot", payload, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}

public sealed class MarkupGoClient : IMarkupGoClient
{
    private readonly HttpClient _httpClient;

    public MarkupGoClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<byte[]> RenderPdfAsync(string html, CancellationToken cancellationToken)
    {
        var payload = new
        {
            htmlSource = new { html }
        };

        using var response = await _httpClient.PostAsJsonAsync("/pdf", payload, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }
}
