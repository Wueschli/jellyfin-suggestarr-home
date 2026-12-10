using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;

namespace Jellyfin.Plugin.SuggestArrHome.Integration;

/// <summary>
/// Results handler called by Home Screen Sections. It always returns an empty result:
/// the cards are drawn by our own client.js, because HSS renders plugin sections with the
/// library card builder. HSS creates a new instance per call, so keep this stateless.
/// </summary>
public class HssSectionHandler
{
    public QueryResult<BaseItemDto> GetResults(HssPayload payload)
    {
        return new QueryResult<BaseItemDto>(Array.Empty<BaseItemDto>());
    }
}
