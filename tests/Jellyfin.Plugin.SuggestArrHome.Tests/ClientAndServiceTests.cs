using System.Net;
using Jellyfin.Plugin.SuggestArrHome.Configuration;
using Jellyfin.Plugin.SuggestArrHome.Suggestions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.SuggestArrHome.Tests;

internal sealed class Settings : ISettingsProvider
{
    public PluginConfiguration Current { get; set; } = new() { SuggestArrUrl = "https://suggestarr.test:5000/", ApiKey = "k", MaxItems = 20 };
}

internal sealed class StubHandler : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);
    public List<HttpRequestMessage> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(Respond(request));
    }
}

internal sealed class StubFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;
    public StubFactory(HttpMessageHandler handler) => _handler = handler;
    public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
}

internal sealed class ManualTime : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

public class SuggestArrClientTests
{
    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body) };

    [Fact]
    public async Task Sends_key_header_and_expected_query()
    {
        var h = new StubHandler { Respond = _ => Json("""{"data":[]}""") };
        var client = new SuggestArrClient(new StubFactory(h), new Settings(), NullLogger<SuggestArrClient>.Instance);

        await client.GetAwaitingForUserAsync("0a1b2c3d4e5f60718293a4b5c6d7e8f9", 20, default);

        var req = Assert.Single(h.Requests);
        Assert.Equal("k", Assert.Single(req.Headers.GetValues("X-API-Key")));
        Assert.Equal("suggestarr.test", req.RequestUri!.Host);
        Assert.Equal("/api/v1/suggestions", req.RequestUri.AbsolutePath);
        Assert.Equal("?status=awaiting_approval&page=1&per_page=20&user_id=0a1b2c3d4e5f60718293a4b5c6d7e8f9", req.RequestUri.Query);
    }

    [Theory]
    [InlineData(429, SuggestArrFailure.RateLimited)]
    [InlineData(401, SuggestArrFailure.Unauthorized)]
    [InlineData(403, SuggestArrFailure.Unauthorized)]
    [InlineData(500, SuggestArrFailure.BadResponse)]
    public async Task Maps_http_errors(int status, SuggestArrFailure expected)
    {
        var h = new StubHandler { Respond = _ => Json("{}", (HttpStatusCode)status) };
        var client = new SuggestArrClient(new StubFactory(h), new Settings(), NullLogger<SuggestArrClient>.Instance);
        var ex = await Assert.ThrowsAsync<SuggestArrException>(() => client.GetAwaitingForUserAsync("a", 5, default));
        Assert.Equal(expected, ex.Failure);
    }

    [Fact]
    public async Task Network_failure_is_unreachable()
    {
        var h = new StubHandler { Respond = _ => throw new HttpRequestException("down") };
        var client = new SuggestArrClient(new StubFactory(h), new Settings(), NullLogger<SuggestArrClient>.Instance);
        var ex = await Assert.ThrowsAsync<SuggestArrException>(() => client.GetAwaitingForUserAsync("a", 5, default));
        Assert.Equal(SuggestArrFailure.Unreachable, ex.Failure);
    }

    [Theory]
    [InlineData("", "https://suggestarr.test")]
    [InlineData("k", "")]
    [InlineData("k", "ftp://suggestarr.test")]
    [InlineData("k", "not a url")]
    public async Task Missing_or_invalid_config_is_not_configured(string key, string url)
    {
        var s = new Settings { Current = new PluginConfiguration { ApiKey = key, SuggestArrUrl = url } };
        var h = new StubHandler();
        var client = new SuggestArrClient(new StubFactory(h), s, NullLogger<SuggestArrClient>.Instance);
        var ex = await Assert.ThrowsAsync<SuggestArrException>(() => client.GetMeAsync(default));
        Assert.Equal(SuggestArrFailure.NotConfigured, ex.Failure);
        Assert.Empty(h.Requests);
    }

    [Fact]
    public async Task Post_action_sends_json_and_reads_updated()
    {
        string? sent = null;
        var h = new StubHandler { Respond = r => { sent = r.Content!.ReadAsStringAsync().Result; return Json("""{"data":{"action":"approve","updated":1}}"""); } };
        var client = new SuggestArrClient(new StubFactory(h), new Settings(), NullLogger<SuggestArrClient>.Instance);
        Assert.Equal(1, await client.PostActionAsync("approve", 42, default));
        var req = Assert.Single(h.Requests);
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal("/api/v1/suggestions/actions", req.RequestUri!.AbsolutePath);
        Assert.Equal("""{"action":"approve","ids":[42]}""", sent);
    }

    [Fact]
    public async Task Post_action_with_unexpected_body_is_bad_response()
    {
        var h = new StubHandler { Respond = _ => Json("{}") };
        var client = new SuggestArrClient(new StubFactory(h), new Settings(), NullLogger<SuggestArrClient>.Instance);
        var ex = await Assert.ThrowsAsync<SuggestArrException>(() => client.PostActionAsync("approve", 1, default));
        Assert.Equal(SuggestArrFailure.BadResponse, ex.Failure);
    }

    [Theory]
    [InlineData("""{"role":"admin","username":"a"}""", "admin")]
    [InlineData("""{"data":{"role":"user"}}""", "user")]
    public async Task Me_reads_role(string body, string role)
    {
        var h = new StubHandler { Respond = _ => Json(body) };
        var client = new SuggestArrClient(new StubFactory(h), new Settings(), NullLogger<SuggestArrClient>.Instance);
        Assert.Equal(role, (await client.GetMeAsync(default)).Role);
    }
}

public class SuggestionServiceTests
{
    private const string Alice = "0a1b2c3d4e5f60718293a4b5c6d7e8f9";
    private const string Bob = "ffffffffffffffffffffffffffffffff";

    private sealed class FakeClient : ISuggestArrClient
    {
        public int Calls;
        public Func<IReadOnlyList<Suggestion>> Rows = () => Array.Empty<Suggestion>();
        public Task<IReadOnlyList<Suggestion>> GetAwaitingForUserAsync(string id, int perPage, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(Rows());
        }
        public Task<MeInfo> GetMeAsync(CancellationToken ct) => Task.FromResult(new MeInfo("admin", null));
        public List<(string Action, int Id)> Posted { get; } = new();
        public Func<int> PostResult = () => 1;
        public Task<int> PostActionAsync(string action, int id, CancellationToken ct)
        {
            Posted.Add((action, id));
            return Task.FromResult(PostResult());
        }
    }

    private static Suggestion S(int id, string? user) => new(id, null, "movie", $"T{id}", null, null, null, user);

    private static (SuggestionService, FakeClient, ManualTime) Make(Settings? s = null)
    {
        var c = new FakeClient();
        var t = new ManualTime();
        return (new SuggestionService(c, s ?? new Settings(), t, NullLogger<SuggestionService>.Instance), c, t);
    }

    [Fact]
    public async Task Drops_rows_of_other_users_and_unparsable_ids()
    {
        var (svc, c, _) = Make();
        c.Rows = () => new[] { S(1, Alice.ToUpperInvariant()), S(2, Bob), S(3, null), S(4, "garbage"), S(5, "0a1b2c3d-4e5f-6071-8293-a4b5c6d7e8f9") };
        var r = await svc.GetOpenForUserAsync(Guid.Parse(Alice), default);
        Assert.Equal(new[] { 1, 5 }, r.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Applies_max_items()
    {
        var s = new Settings { Current = new PluginConfiguration { SuggestArrUrl = "https://x.test", ApiKey = "k", MaxItems = 2 } };
        var (svc, c, _) = Make(s);
        c.Rows = () => Enumerable.Range(1, 5).Select(i => S(i, Alice)).ToList();
        Assert.Equal(2, (await svc.GetOpenForUserAsync(Guid.Parse(Alice), default)).Items.Count);
    }

    [Fact]
    public async Task Caches_until_ttl_then_refetches()
    {
        var (svc, c, t) = Make();
        var u = Guid.Parse(Alice);
        await svc.GetOpenForUserAsync(u, default);
        await svc.GetOpenForUserAsync(u, default);
        Assert.Equal(1, c.Calls);
        t.Now += TimeSpan.FromSeconds(16);
        await svc.GetOpenForUserAsync(u, default);
        Assert.Equal(2, c.Calls);
    }

    [Fact]
    public async Task Invalidate_forces_refetch()
    {
        var (svc, c, _) = Make();
        var u = Guid.Parse(Alice);
        await svc.GetOpenForUserAsync(u, default);
        svc.Invalidate(u);
        await svc.GetOpenForUserAsync(u, default);
        Assert.Equal(2, c.Calls);
    }

    [Fact]
    public async Task Users_are_cached_separately()
    {
        var (svc, c, _) = Make();
        await svc.GetOpenForUserAsync(Guid.Parse(Alice), default);
        await svc.GetOpenForUserAsync(Guid.Parse(Bob), default);
        Assert.Equal(2, c.Calls);
    }

    [Fact]
    public async Task Failure_gives_empty_list_with_reason_and_is_cached_briefly()
    {
        var c = new ThrowingClient();
        var t = new ManualTime();
        var svc = new SuggestionService(c, new Settings(), t, NullLogger<SuggestionService>.Instance);
        var u = Guid.Parse(Alice);
        var r = await svc.GetOpenForUserAsync(u, default);
        Assert.Empty(r.Items);
        Assert.Equal(SuggestArrFailure.Unreachable, r.Failure);
        await svc.GetOpenForUserAsync(u, default);
        Assert.Equal(1, c.Calls);
        t.Now += TimeSpan.FromSeconds(11);
        await svc.GetOpenForUserAsync(u, default);
        Assert.Equal(2, c.Calls);
    }

    private sealed class ThrowingClient : ISuggestArrClient
    {
        public int Calls;
        public Task<IReadOnlyList<Suggestion>> GetAwaitingForUserAsync(string id, int perPage, CancellationToken ct)
        {
            Calls++;
            throw new SuggestArrException(SuggestArrFailure.Unreachable, "down");
        }
        public Task<MeInfo> GetMeAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<int> PostActionAsync(string action, int id, CancellationToken ct) => throw new NotImplementedException();
    }

    [Fact]
    public async Task Decide_foreign_or_unknown_id_is_not_found_and_sends_nothing()
    {
        var (svc, c, _) = Make();
        c.Rows = () => new[] { S(1, Alice), S(2, Bob) };
        var r = await svc.DecideAsync(Guid.Parse(Alice), 2, DecideAction.Approve, default);
        Assert.Equal(DecideOutcome.NotFound, r.Outcome);
        r = await svc.DecideAsync(Guid.Parse(Alice), 999, DecideAction.Reject, default);
        Assert.Equal(DecideOutcome.NotFound, r.Outcome);
        Assert.Empty(c.Posted);
    }

    [Fact]
    public async Task Decide_own_id_posts_whitelisted_action_and_refreshes_cache()
    {
        var (svc, c, _) = Make();
        c.Rows = () => new[] { S(1, Alice) };
        var r = await svc.DecideAsync(Guid.Parse(Alice), 1, DecideAction.Approve, default);
        Assert.Equal(DecideOutcome.Done, r.Outcome);
        Assert.Equal(("approve", 1), Assert.Single(c.Posted));
        await svc.GetOpenForUserAsync(Guid.Parse(Alice), default);
        Assert.Equal(2, c.Calls);
        await svc.DecideAsync(Guid.Parse(Alice), 1, DecideAction.Reject, default);
        Assert.Equal("reject", c.Posted[1].Action);
    }

    [Fact]
    public async Task Decide_with_zero_updated_is_already_handled()
    {
        var (svc, c, _) = Make();
        c.Rows = () => new[] { S(1, Alice) };
        c.PostResult = () => 0;
        Assert.Equal(DecideOutcome.AlreadyHandled, (await svc.DecideAsync(Guid.Parse(Alice), 1, DecideAction.Approve, default)).Outcome);
    }

    [Fact]
    public async Task Decide_fails_when_listing_fails()
    {
        var svc = new SuggestionService(new ThrowingClient(), new Settings(), new ManualTime(), NullLogger<SuggestionService>.Instance);
        var r = await svc.DecideAsync(Guid.Parse(Alice), 1, DecideAction.Approve, default);
        Assert.Equal(DecideOutcome.Failed, r.Outcome);
    }

    [Theory]
    [InlineData("approve", true)]
    [InlineData("reject", true)]
    [InlineData("blacklist", false)]
    [InlineData("retry", false)]
    [InlineData("request_again", false)]
    [InlineData("Approve", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Action_whitelist(string? input, bool ok)
    {
        Assert.Equal(ok, SuggestionService.TryParseAction(input, out _));
    }

    [Fact]
    public async Task Concurrent_reads_share_one_call()
    {
        var (svc, c, _) = Make();
        var u = Guid.Parse(Alice);
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => svc.GetOpenForUserAsync(u, default)));
        Assert.Equal(1, c.Calls);
    }
}
