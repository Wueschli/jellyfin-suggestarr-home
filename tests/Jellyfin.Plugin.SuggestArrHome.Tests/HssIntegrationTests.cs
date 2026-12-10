using System.Text.Json;
using Jellyfin.Plugin.SuggestArrHome.Configuration;
using Jellyfin.Plugin.SuggestArrHome.Integration;
using Xunit;

namespace Jellyfin.Plugin.SuggestArrHome.Tests;

public class HssIntegrationTests
{
    [Fact]
    public void Payload_has_fields_HSS_expects()
    {
        var json = HssPayloadBuilder.Build("Title", "Asm, Version=1.0.0.0", "Ns.Handler");
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        Assert.Equal("SuggestArrHome", r.GetProperty("id").GetString());
        Assert.Equal("Title", r.GetProperty("displayText").GetString());
        Assert.Equal("Asm, Version=1.0.0.0", r.GetProperty("resultsAssembly").GetString());
        Assert.Equal("Ns.Handler", r.GetProperty("resultsClass").GetString());
        Assert.Equal("GetResults", r.GetProperty("resultsMethod").GetString());
    }

    [Fact]
    public void Payload_method_name_exists_on_handler()
    {
        Assert.NotNull(typeof(HssSectionHandler).GetMethod("GetResults", new[] { typeof(HssPayload) }));
    }

    [Fact]
    public void Handler_always_returns_empty_result()
    {
        var result = new HssSectionHandler().GetResults(new HssPayload { UserId = Guid.NewGuid() });
        Assert.Empty(result.Items);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-5, 20)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(500, 100)]
    public void MaxItems_is_clamped(int configured, int expected)
    {
        Assert.Equal(expected, new PluginConfiguration { MaxItems = configured }.EffectiveMaxItems);
    }
}
