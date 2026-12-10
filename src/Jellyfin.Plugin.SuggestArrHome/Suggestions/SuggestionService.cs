using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SuggestArrHome.Suggestions;

public sealed record SuggestionResult(IReadOnlyList<Suggestion> Items, SuggestArrFailure? Failure);

/// <summary>
/// Returns a user's own open suggestions. SuggestArr's rate limits are per API key (shared by all users),
/// so results are cached briefly and concurrent reads for one user share a single upstream call.
/// Rows are re-checked against the user id even though the API was asked to filter.
/// </summary>
public sealed class SuggestionService
{
    private static readonly TimeSpan SuccessTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan FailureTtl = TimeSpan.FromSeconds(10);

    private readonly ISuggestArrClient _client;
    private readonly ISettingsProvider _settings;
    private readonly TimeProvider _time;
    private readonly ILogger<SuggestionService> _logger;
    private readonly ConcurrentDictionary<string, Entry> _cache = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public SuggestionService(ISuggestArrClient client, ISettingsProvider settings, TimeProvider time, ILogger<SuggestionService> logger)
    {
        _client = client;
        _settings = settings;
        _time = time;
        _logger = logger;
    }

    public async Task<SuggestionResult> GetOpenForUserAsync(Guid userId, CancellationToken ct)
    {
        var key = UserIds.Normalize(userId);
        if (TryGetFresh(key, out var cached))
        {
            return cached;
        }

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (TryGetFresh(key, out cached))
            {
                return cached;
            }

            var max = _settings.Current.EffectiveMaxItems;
            SuggestionResult result;
            TimeSpan ttl;
            try
            {
                var rows = await _client.GetAwaitingForUserAsync(key, max, ct).ConfigureAwait(false);
                var own = rows.Where(r => UserIds.Normalize(r.MediaUserId) == key).Take(max).ToList();
                result = new SuggestionResult(own, null);
                ttl = SuccessTtl;
            }
            catch (SuggestArrException ex)
            {
                _logger.LogWarning("Could not load suggestions: {Failure}", ex.Failure);
                result = new SuggestionResult(Array.Empty<Suggestion>(), ex.Failure);
                ttl = FailureTtl;
            }

            _cache[key] = new Entry(result, _time.GetUtcNow() + ttl);
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate(Guid userId) => _cache.TryRemove(UserIds.Normalize(userId), out _);

    private bool TryGetFresh(string key, out SuggestionResult result)
    {
        if (_cache.TryGetValue(key, out var e) && e.Expires > _time.GetUtcNow())
        {
            result = e.Result;
            return true;
        }

        result = null!;
        return false;
    }

    private sealed record Entry(SuggestionResult Result, DateTimeOffset Expires);
}
