using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.SuggestArrHome.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    public const int DefaultMaxItems = 20;
    public const int MaxItemsLimit = 100;

    public bool Enabled { get; set; } = true;

    /// <summary>Base URL of SuggestArr as reachable from the Jellyfin server.</summary>
    public string SuggestArrUrl { get; set; } = "http://suggestarr:5000";

    /// <summary>API key of a SuggestArr admin user. Never sent to the browser by this plugin.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Optional Seerr base URL; adds an "Open in Seerr" link to the detail popup.</summary>
    public string SeerrUrl { get; set; } = string.Empty;

    /// <summary>SeerrUrl when it is an absolute http(s) URL, without trailing slash; otherwise null.</summary>
    public string? NormalizedSeerrUrl =>
        Uri.TryCreate(SeerrUrl?.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) && string.IsNullOrEmpty(u.UserInfo)
            ? u.GetLeftPart(UriPartial.Path).TrimEnd('/')
            : null;

    public string SectionTitle { get; set; } = "Suggested for you";

    public int MaxItems { get; set; } = DefaultMaxItems;

    /// <summary>MaxItems clamped to 1..100 (SuggestArr's per_page limit).</summary>
    public int EffectiveMaxItems => Math.Clamp(MaxItems <= 0 ? DefaultMaxItems : MaxItems, 1, MaxItemsLimit);
}
