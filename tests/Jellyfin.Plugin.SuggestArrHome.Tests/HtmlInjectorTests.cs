using Jellyfin.Plugin.SuggestArrHome.Integration;
using Xunit;

namespace Jellyfin.Plugin.SuggestArrHome.Tests;

public class HtmlInjectorTests
{
    [Fact]
    public void Inserts_once_before_last_body_close()
    {
        var html = "<html><body><div>x</div><script src=\"../RecoPlus/client.js?v=1\"></script></body></html>";
        var once = HtmlInjector.Inject(html, "0.1.0.0");
        Assert.Contains("<script defer src=\"../SuggestArrHome/client.js?v=0.1.0.0\"></script></body>", once);
        Assert.Contains("RecoPlus/client.js?v=1", once);
        Assert.Equal(once, HtmlInjector.Inject(once, "0.1.0.0"));
    }

    [Fact]
    public void Uses_last_body_close_and_ignores_case()
    {
        var once = HtmlInjector.Inject("<BODY>a</BODY>b</Body>", "1");
        Assert.EndsWith("</script></Body>", once);
    }

    [Fact]
    public void Leaves_pages_without_body_alone()
    {
        Assert.Equal("{\"a\":1}", HtmlInjector.Inject("{\"a\":1}", "1"));
    }

    [Theory]
    [InlineData("GET", "/web", true)]
    [InlineData("GET", "/web/", true)]
    [InlineData("GET", "/web/index.html", true)]
    [InlineData("GET", "/WEB/Index.html", true)]
    [InlineData("POST", "/web/index.html", false)]
    [InlineData("GET", "/jf/web/", true)]
    [InlineData("GET", "/jf/web/index.html", true)]
    [InlineData("GET", "/web/main.js", false)]
    [InlineData("GET", "/Items", false)]
    [InlineData("GET", null, false)]
    public void Only_index_requests_match(string method, string? path, bool expected)
    {
        Assert.Equal(expected, HtmlInjector.IsIndex(method, path));
    }
}
