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
    private static readonly Regex TmdbPath = new(@"^/[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsTmdbPath(string? path) => path is not null && path.Length <= 100 && TmdbPath.IsMatch(path);

    /// <summary>The release year, or null when the date does not start with four digits.</summary>
    public int? Year =>
        ReleaseDate is { Length: >= 4 } d && int.TryParse(d.AsSpan(0, 4), out var y) ? y : null;
}
