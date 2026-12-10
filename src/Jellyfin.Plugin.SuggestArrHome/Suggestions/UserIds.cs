namespace Jellyfin.Plugin.SuggestArrHome.Suggestions;

public static class UserIds
{
    /// <summary>Canonical form: 32 lowercase hex characters without dashes. Null when not a GUID.</summary>
    public static string? Normalize(string? value)
    {
        return Guid.TryParse(value, out var g) && g != Guid.Empty ? g.ToString("N") : null;
    }

    public static string Normalize(Guid value) => value.ToString("N");
}
