using System.Net;
using System.Text.Json;
using Jellyfin.Plugin.SuggestArrHome.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SuggestArrHome.Suggestions;

public enum SuggestArrFailure
{
    NotConfigured,
    Unreachable,
    Unauthorized,
    RateLimited,
    BadResponse
}

public sealed class SuggestArrException : Exception
{
    public SuggestArrException(SuggestArrFailure failure, string message, Exception? inner = null)
        : base(message, inner)
    {
        Failure = failure;
    }

    public SuggestArrFailure Failure { get; }
}

public sealed record MeInfo(string? Role, string? Username);

public interface ISettingsProvider
{
    PluginConfiguration Current { get; }
}

public sealed class PluginSettingsProvider : ISettingsProvider
{
    public PluginConfiguration Current => Plugin.Instance?.Configuration ?? new PluginConfiguration();
}

public interface ISuggestArrClient
{
    /// <summary>Open suggestions (awaiting approval) that SuggestArr attributes to the given media user.</summary>
    Task<IReadOnlyList<Suggestion>> GetAwaitingForUserAsync(string normalizedUserId, int perPage, CancellationToken ct);

    Task<MeInfo> GetMeAsync(CancellationToken ct);

    /// <summary>POST /api/v1/suggestions/actions for one suggestion. Returns the "updated" count (0 = no longer open).</summary>
    Task<int> PostActionAsync(string action, int suggestionId, CancellationToken ct);
}

/// <summary>Talks to the SuggestArr public API v1 with the configured key. The key stays on the server.</summary>
public sealed class SuggestArrClient : ISuggestArrClient
{
    public const string HttpClientName = "SuggestArrHome";

    private readonly IHttpClientFactory _factory;
    private readonly ISettingsProvider _settings;
    private readonly ILogger<SuggestArrClient> _logger;

    public SuggestArrClient(IHttpClientFactory factory, ISettingsProvider settings, ILogger<SuggestArrClient> logger)
    {
        _factory = factory;
        _settings = settings;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Suggestion>> GetAwaitingForUserAsync(string normalizedUserId, int perPage, CancellationToken ct)
    {
        var path = $"/api/v1/suggestions?status=awaiting_approval&page=1&per_page={Math.Clamp(perPage, 1, 100)}&user_id={Uri.EscapeDataString(normalizedUserId)}";
        var body = await SendAsync(path, ct).ConfigureAwait(false);
        try
        {
            return SuggestionParser.Parse(body);
        }
        catch (JsonException ex)
        {
            throw new SuggestArrException(SuggestArrFailure.BadResponse, "SuggestArr returned invalid JSON", ex);
        }
    }

    public async Task<MeInfo> GetMeAsync(CancellationToken ct)
    {
        var body = await SendAsync("/api/v1/me", ct).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            {
                root = data;
            }

            string? Str(string n) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            return new MeInfo(Str("role"), Str("username"));
        }
        catch (JsonException ex)
        {
            throw new SuggestArrException(SuggestArrFailure.BadResponse, "SuggestArr returned invalid JSON", ex);
        }
    }

    public async Task<int> PostActionAsync(string action, int suggestionId, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(new { action, ids = new[] { suggestionId } });
        var body = await SendAsync("/api/v1/suggestions/actions", ct, new StringContent(json, System.Text.Encoding.UTF8, "application/json")).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
                && data.TryGetProperty("updated", out var u) && u.TryGetInt32(out var n))
            {
                return n;
            }
        }
        catch (JsonException)
        {
            // falls through to BadResponse
        }

        throw new SuggestArrException(SuggestArrFailure.BadResponse, "SuggestArr returned an unexpected action response");
    }

    private async Task<string> SendAsync(string pathAndQuery, CancellationToken ct, HttpContent? content = null)
    {
        var cfg = _settings.Current;
        if (string.IsNullOrWhiteSpace(cfg.ApiKey)
            || !Uri.TryCreate(cfg.SuggestArrUrl?.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new SuggestArrException(SuggestArrFailure.NotConfigured, "SuggestArr URL or API key is not configured");
        }

        using var request = new HttpRequestMessage(content is null ? HttpMethod.Get : HttpMethod.Post, new Uri(baseUri, pathAndQuery.TrimStart('/'))) { Content = content };
        if (!request.Headers.TryAddWithoutValidation("X-API-Key", cfg.ApiKey))
        {
            throw new SuggestArrException(SuggestArrFailure.NotConfigured, "The API key cannot be sent as a header");
        }

        request.Headers.Accept.ParseAdd("application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            using var client = _factory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new SuggestArrException(SuggestArrFailure.RateLimited, "SuggestArr rate limit reached");
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new SuggestArrException(SuggestArrFailure.Unauthorized, "SuggestArr rejected the API key");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new SuggestArrException(SuggestArrFailure.BadResponse, $"SuggestArr answered HTTP {(int)response.StatusCode}");
            }

            return await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or FormatException or InvalidOperationException)
        {
            _logger.LogWarning("SuggestArr is not reachable: {Message}", ex.Message);
            throw new SuggestArrException(SuggestArrFailure.Unreachable, "SuggestArr is not reachable", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new SuggestArrException(SuggestArrFailure.Unreachable, "SuggestArr timed out", ex);
        }
    }
}
