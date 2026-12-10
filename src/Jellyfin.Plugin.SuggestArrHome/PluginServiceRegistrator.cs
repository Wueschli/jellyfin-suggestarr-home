using Jellyfin.Plugin.SuggestArrHome.Integration;
using Jellyfin.Plugin.SuggestArrHome.Suggestions;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.SuggestArrHome;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddHttpClient(SuggestArrClient.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new System.Net.Http.SocketsHttpHandler { AllowAutoRedirect = false });
        serviceCollection.AddSingleton<ISettingsProvider, PluginSettingsProvider>();
        serviceCollection.AddSingleton(TimeProvider.System);
        serviceCollection.AddSingleton<ISuggestArrClient, SuggestArrClient>();
        serviceCollection.AddSingleton<SuggestionService>();
        serviceCollection.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, ScriptInjectionStartupFilter>();
        serviceCollection.AddHostedService<HssRegistration>();
    }
}
