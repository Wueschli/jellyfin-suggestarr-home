using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.SuggestArrHome.Integration;

public static class HtmlInjector
{
    /// <summary>Unique marker; also the dedupe key so the tag is never inserted twice.</summary>
    public const string Marker = "SuggestArrHome/client.js";

    /// <summary>
    /// Inserts our script tag before the last closing body tag. Returns the input unchanged when the
    /// marker is already present or there is no closing body tag. Other plugins' tags are never touched.
    /// </summary>
    public static string Inject(string html, string version)
    {
        if (html.Contains(Marker, StringComparison.Ordinal))
        {
            return html;
        }

        var idx = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return html;
        }

        var tag = $"<script defer src=\"../{Marker}?v={Uri.EscapeDataString(version)}\"></script>";
        return html.Insert(idx, tag);
    }

    /// <summary>True for the web client's entry page requests (GET only; path without base URL).</summary>
    public static bool IsIndex(string method, string? path)
    {
        if (!HttpMethods.IsGet(method) || path is null)
        {
            return false;
        }

        return path.Equals("/web", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/web/", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/web/index.html", StringComparison.OrdinalIgnoreCase);
    }
}
