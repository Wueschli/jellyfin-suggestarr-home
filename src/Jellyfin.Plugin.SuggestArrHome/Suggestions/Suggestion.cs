using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.SuggestArrHome.Suggestions;

/// <summary>One SuggestArr suggestion, reduced to the fields this plugin uses.</summary>
public sealed record Suggestion(
    int Id,
    int? TmdbId,
    string MediaType,
    string Title,
    string? PosterPath,
    string? ReleaseDate,
    string? Rationale,
    string? MediaUserId)
{
    public string? Overview { get; init; }

    public double? Rating { get; init; }

    public string? BackdropPath { get; init; }

    /// <summary>Name of the SuggestArr job that produced the suggestion.</summary>
    public string? JobName { get; init; }

    public string? UserName { get; init; }

    private static readonly Regex TmdbPath = new(@"^/[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsTmdbPath(string? path) => path is not null && path.Length <= 100 && TmdbPath.IsMatch(path);

    /// <summary>
    /// Returns a bare TMDb poster path ("/abc.jpg"). Accepts a bare path or a full image.tmdb.org URL
    /// (some data may hold either) and returns null for anything else.
    /// </summary>
    public static string? NormalizePosterPath(string? value)
    {
        if (IsTmdbPath(value))
        {
            return value;
        }

        if (value is not null
            && Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Equals("image.tmdb.org", StringComparison.OrdinalIgnoreCase)
            && uri.Segments.Length > 0)
        {
            var last = "/" + uri.Segments[^1];
            return IsTmdbPath(last) ? last : null;
        }

        return null;
    }

    /// <summary>The release year, or null when the date does not start with four digits.</summary>
    public int? Year =>
        ReleaseDate is { Length: >= 4 } d && int.TryParse(d.AsSpan(0, 4), out var y) ? y : null;
}
