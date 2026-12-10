using Jellyfin.Plugin.SuggestArrHome.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.SuggestArrHome;

/// <summary>Shows each user's own open SuggestArr suggestions on the Jellyfin home screen.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "SuggestArr Home";

    public override Guid Id => Guid.Parse("5d0e9a3c-6b1f-4c52-9e0a-3f7b8c2d1a64");

    public override string Description =>
        "Shows each user's own open SuggestArr suggestions on the home screen (unofficial, not affiliated with the SuggestArr project).";

    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = $"{GetType().Namespace}.Configuration.configPage.html"
        };
    }
}
