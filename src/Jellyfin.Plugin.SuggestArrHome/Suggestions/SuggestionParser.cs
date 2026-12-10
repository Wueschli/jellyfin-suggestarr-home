using System.Text.Json;

namespace Jellyfin.Plugin.SuggestArrHome.Suggestions;

public static class SuggestionParser
{
    /// <summary>
    /// Parses the body of GET /api/v1/suggestions. Rows without an integer id or a title are skipped.
    /// Unknown fields are ignored and optional ones (rationale, poster) may be missing.
    /// </summary>
    public static IReadOnlyList<Suggestion> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var result = new List<Suggestion>();
        if (doc.RootElement.ValueKind != JsonValueKind.Object
            || !doc.RootElement.TryGetProperty("data", out var data)
            || data.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var row in data.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var id = GetInt(row, "id");
            var title = GetString(row, "title");
            if (id is null || string.IsNullOrWhiteSpace(title))
            {
                continue;
            }

            result.Add(new Suggestion(
                id.Value,
                GetInt(row, "tmdb_id"),
                GetString(row, "media_type") ?? "movie",
                title,
                GetString(row, "poster_path"),
                GetString(row, "release_date"),
                GetString(row, "rationale") is { } r && !string.IsNullOrWhiteSpace(r) ? r : null,
                GetString(row, "media_user_id"))
            {
                Overview = GetString(row, "overview"),
                Rating = GetDouble(row, "rating"),
                BackdropPath = GetString(row, "backdrop_path"),
                JobName = GetString(row, "name"),
                UserName = GetString(row, "user_name")
            });
        }

        return result;
    }

    private static string? GetString(JsonElement row, string name) =>
        row.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? GetDouble(JsonElement row, string name)
    {
        if (!row.TryGetProperty(name, out var v))
        {
            return null;
        }

        return v.ValueKind switch
        {
            JsonValueKind.Number when v.TryGetDouble(out var d) && double.IsFinite(d) => d,
            JsonValueKind.String when double.TryParse(v.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) => d,
            _ => null
        };
    }

    private static int? GetInt(JsonElement row, string name)
    {
        if (!row.TryGetProperty(name, out var v))
        {
            return null;
        }

        return v.ValueKind switch
        {
            JsonValueKind.Number when v.TryGetInt32(out var n) => n,
            JsonValueKind.String when int.TryParse(v.GetString(), out var n) => n,
            _ => null
        };
    }
}
