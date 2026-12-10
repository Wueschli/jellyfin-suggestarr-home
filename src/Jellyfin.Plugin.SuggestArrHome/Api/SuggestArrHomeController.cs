using System.Net.Mime;
using System.Text.Json.Serialization;
using Jellyfin.Plugin.SuggestArrHome.Integration;
using Jellyfin.Plugin.SuggestArrHome.Suggestions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.SuggestArrHome.Api;

public sealed class ItemDto
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("tmdbId")] public int? TmdbId { get; init; }
    [JsonPropertyName("mediaType")] public string MediaType { get; init; } = "movie";
    [JsonPropertyName("title")] public string Title { get; init; } = string.Empty;
    [JsonPropertyName("year")] public int? Year { get; init; }
    [JsonPropertyName("rationale")] public string? Rationale { get; init; }
    [JsonPropertyName("posterPath")] public string? PosterPath { get; init; }
    [JsonPropertyName("backdropPath")] public string? BackdropPath { get; init; }
    [JsonPropertyName("overview")] public string? Overview { get; init; }
    [JsonPropertyName("rating")] public double? Rating { get; init; }
    [JsonPropertyName("jobName")] public string? JobName { get; init; }
    [JsonPropertyName("userName")] public string? UserName { get; init; }

    private static string? Cap(string? v, int max) =>
        string.IsNullOrWhiteSpace(v) ? null : v.Length <= max ? v : v[..max];

    public static ItemDto From(Suggestion s) => new()
    {
        Id = s.Id,
        TmdbId = s.TmdbId,
        MediaType = s.MediaType,
        Title = s.Title,
        Year = s.Year,
        Rationale = s.Rationale,
        PosterPath = Suggestion.NormalizePosterPath(s.PosterPath),
        BackdropPath = Suggestion.NormalizePosterPath(s.BackdropPath),
        Overview = Cap(s.Overview, 1500),
        Rating = s.Rating is >= 0 and <= 10 ? Math.Round(s.Rating.Value, 1) : null,
        JobName = Cap(s.JobName, 80),
        UserName = Cap(s.UserName, 80)
    };
}

public sealed class ItemsResponse
{
    [JsonPropertyName("items")] public IReadOnlyList<ItemDto> Items { get; init; } = Array.Empty<ItemDto>();

    /// <summary>Set when SuggestArr could not be asked (the row stays empty).</summary>
    [JsonPropertyName("error")] public string? Error { get; init; }

    /// <summary>Configured Seerr base URL for the popup's link, or null.</summary>
    [JsonPropertyName("seerrUrl")] public string? SeerrUrl { get; init; }
}

public sealed class DecideRequest
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("action")] public string? Action { get; init; }
}

public sealed class DecideResponse
{
    /// <summary>done, already_handled or error.</summary>
    [JsonPropertyName("status")] public string Status { get; init; } = "done";
    [JsonPropertyName("error")] public string? Error { get; init; }
}

public sealed class ConnectionTestResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; init; }
    [JsonPropertyName("isAdmin")] public bool IsAdmin { get; init; }
    [JsonPropertyName("hssRegistered")] public bool HssRegistered { get; init; }
    [JsonPropertyName("message")] public string Message { get; init; } = string.Empty;
}

[ApiController]
[Route("SuggestArrHome")]
[Produces(MediaTypeNames.Application.Json)]
public sealed class SuggestArrHomeController : ControllerBase
{
    private const string UserIdClaim = "Jellyfin-UserId";

    private readonly SuggestionService _suggestions;
    private readonly ISuggestArrClient _client;

    public SuggestArrHomeController(SuggestionService suggestions, ISuggestArrClient client)
    {
        _suggestions = suggestions;
        _client = client;
    }

    /// <summary>Generic error code for ordinary users: no detail about the admin key or the network.</summary>
    private static string? PublicError(SuggestArrFailure? failure) =>
        failure is null ? null : failure == SuggestArrFailure.RateLimited ? "RateLimited" : "Unavailable";

    /// <summary>The caller's own open suggestions. The user comes from the auth claims only.</summary>
    [HttpGet("Items")]
    [Authorize]
    public async Task<ActionResult<ItemsResponse>> GetItems(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst(UserIdClaim)?.Value, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (Plugin.Instance?.Configuration.Enabled == false)
        {
            return new ItemsResponse();
        }

        Response.Headers.CacheControl = "private, no-store";
        var result = await _suggestions.GetOpenForUserAsync(userId, ct).ConfigureAwait(false);
        return new ItemsResponse
        {
            Items = result.Items.Select(ItemDto.From).ToList(),
            Error = PublicError(result.Failure),
            SeerrUrl = Plugin.Instance?.Configuration.NormalizedSeerrUrl
        };
    }

    /// <summary>Approve or reject one of the caller's own suggestions.</summary>
    [HttpPost("Decide")]
    [Authorize]
    public async Task<ActionResult<DecideResponse>> Decide([FromBody] DecideRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst(UserIdClaim)?.Value, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (request is null || request.Id <= 0 || !SuggestionService.TryParseAction(request.Action, out var action))
        {
            return BadRequest(new DecideResponse { Status = "error", Error = "invalid_request" });
        }

        if (Plugin.Instance?.Configuration.Enabled == false)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new DecideResponse { Status = "error", Error = "disabled" });
        }

        var result = await _suggestions.DecideAsync(userId, request.Id, action, ct).ConfigureAwait(false);
        switch (result.Outcome)
        {
            case DecideOutcome.Done:
                return new DecideResponse { Status = "done" };
            case DecideOutcome.AlreadyHandled:
                return new DecideResponse { Status = "already_handled" };
            case DecideOutcome.NotFound:
                return NotFound(new DecideResponse { Status = "error", Error = "not_found" });
            default:
                return StatusCode(
                    result.Failure == SuggestArrFailure.RateLimited ? StatusCodes.Status429TooManyRequests : StatusCodes.Status502BadGateway,
                    new DecideResponse { Status = "error", Error = PublicError(result.Failure) });
        }
    }

    /// <summary>The browser script. Anonymous because a script tag sends no auth header; it contains no secrets.</summary>
    [HttpGet("client.js")]
    [AllowAnonymous]
    public IActionResult GetClientScript()
    {
        var stream = typeof(Plugin).Assembly.GetManifestResourceStream("Jellyfin.Plugin.SuggestArrHome.Web.client.js");
        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "public, max-age=3600";
        return File(stream, "application/javascript");
    }

    /// <summary>Admin only: checks URL and key (expects an admin user behind the key).</summary>
    [HttpGet("Test")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult<ConnectionTestResponse>> TestConnection(CancellationToken ct)
    {
        try
        {
            var me = await _client.GetMeAsync(ct).ConfigureAwait(false);
            var admin = string.Equals(me.Role, "admin", StringComparison.OrdinalIgnoreCase);
            return new ConnectionTestResponse
            {
                Ok = true,
                IsAdmin = admin,
                HssRegistered = HssRegistration.Registered,
                Message = admin
                    ? "Connected as a SuggestArr admin."
                    : "Connected, but the key does not belong to an admin user. Decisions will not work for all users."
            };
        }
        catch (SuggestArrException ex)
        {
            return new ConnectionTestResponse
            {
                Ok = false,
                HssRegistered = HssRegistration.Registered,
                Message = ex.Failure switch
                {
                    SuggestArrFailure.NotConfigured => "Enter the SuggestArr URL and API key and save first.",
                    SuggestArrFailure.Unauthorized => "SuggestArr rejected the API key.",
                    SuggestArrFailure.RateLimited => "SuggestArr rate limit reached, try again in a minute.",
                    SuggestArrFailure.Unreachable => "SuggestArr could not be reached. Check the URL and network.",
                    _ => "SuggestArr gave an unexpected answer."
                }
            };
        }
    }
}
