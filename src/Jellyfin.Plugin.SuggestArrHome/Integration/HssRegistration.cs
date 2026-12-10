using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SuggestArrHome.Integration;

/// <summary>Builds the section payload for Home Screen Sections.</summary>
public static class HssPayloadBuilder
{
    public const string SectionId = "SuggestArrHome";

    public static string Build(string displayText, string resultsAssembly, string resultsClass)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["id"] = SectionId,
            ["displayText"] = displayText,
            ["limit"] = 1,
            ["additionalData"] = string.Empty,
            ["resultsAssembly"] = resultsAssembly,
            ["resultsClass"] = resultsClass,
            ["resultsMethod"] = nameof(HssSectionHandler.GetResults)
        });
    }
}

/// <summary>
/// Registers our section with Home Screen Sections. HSS keeps registrations in memory only, so this
/// runs at every start and retries until HSS has loaded. Everything is by reflection: no compile-time
/// dependency on HSS or its Newtonsoft.Json.
/// </summary>
public sealed class HssRegistration : BackgroundService
{
    private const string HssAssemblyName = "Jellyfin.Plugin.HomeScreenSections";
    private const string InterfaceType = "Jellyfin.Plugin.HomeScreenSections.PluginInterface";

    private static volatile bool _registered;

    private readonly ILogger<HssRegistration> _logger;

    /// <summary>True once the section was handed to Home Screen Sections in this process.</summary>
    public static bool Registered => _registered;

    public HssRegistration(ILogger<HssRegistration> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(5);
        var warned = false;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (TryRegister())
                {
                    _logger.LogInformation("Registered section {Id} with Home Screen Sections", HssPayloadBuilder.SectionId);
                    return;
                }

                if (!warned)
                {
                    _logger.LogInformation("Home Screen Sections not ready yet; will keep retrying");
                    warned = true;
                }

                await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 60));
            }
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }

    internal bool TryRegister()
    {
        try
        {
            var hss = AssemblyLoadContext.All
                .SelectMany(c => c.Assemblies)
                .FirstOrDefault(a => a.GetName().Name == HssAssemblyName);
            var method = hss?.GetType(InterfaceType)?.GetMethod("RegisterSection", BindingFlags.Public | BindingFlags.Static);
            var jobject = method?.GetParameters().FirstOrDefault()?.ParameterType;
            var parse = jobject?.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, new[] { typeof(string) });
            if (method is null || parse is null)
            {
                return false;
            }

            var handler = typeof(HssSectionHandler);
            var title = Plugin.Instance?.Configuration.SectionTitle ?? "Suggested for you";
            var json = HssPayloadBuilder.Build(title, handler.Assembly.FullName!, handler.FullName!);
            method.Invoke(null, new[] { parse.Invoke(null, new object[] { json }) });
            _registered = true;
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not register with Home Screen Sections yet");
            return false;
        }
    }
}
