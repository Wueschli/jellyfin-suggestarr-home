using Jellyfin.Plugin.SuggestArrHome.Suggestions;
using Xunit;

namespace Jellyfin.Plugin.SuggestArrHome.Tests;

public class SuggestionParserTests
{
    [Fact]
    public void Maps_all_fields()
    {
        const string json = """
        {"data":[{"id":7,"tmdb_id":603,"media_type":"movie","status":"awaiting_approval","title":"The Matrix",
          "poster_path":"/abc.jpg","release_date":"1999-03-30","rationale":"You liked sci-fi",
          "media_user_id":"0a1b2c3d4e5f60718293a4b5c6d7e8f9","user_name":"x","extra":{"a":1}}],
         "meta":{"page":1,"per_page":25,"total":1,"pages":1}}
        """;
        var s = Assert.Single(SuggestionParser.Parse(json));
        Assert.Equal(7, s.Id);
        Assert.Equal(603, s.TmdbId);
        Assert.Equal("movie", s.MediaType);
        Assert.Equal("The Matrix", s.Title);
        Assert.Equal("/abc.jpg", s.PosterPath);
        Assert.Equal(1999, s.Year);
        Assert.Equal("You liked sci-fi", s.Rationale);
        Assert.Equal("0a1b2c3d4e5f60718293a4b5c6d7e8f9", s.MediaUserId);
    }

    [Fact]
    public void Optional_fields_may_be_missing_or_null()
    {
        var s = Assert.Single(SuggestionParser.Parse("""{"data":[{"id":1,"title":"T","rationale":null,"poster_path":null}]}"""));
        Assert.Null(s.Rationale);
        Assert.Null(s.PosterPath);
        Assert.Null(s.MediaUserId);
        Assert.Null(s.Year);
        Assert.Equal("movie", s.MediaType);
    }

    [Fact]
    public void Blank_rationale_becomes_null()
    {
        var s = Assert.Single(SuggestionParser.Parse("""{"data":[{"id":1,"title":"T","rationale":"  "}]}"""));
        Assert.Null(s.Rationale);
    }

    [Theory]
    [InlineData("""{"data":[{"title":"no id"}]}""")]
    [InlineData("""{"data":[{"id":"abc","title":"bad id"}]}""")]
    [InlineData("""{"data":[{"id":1}]}""")]
    [InlineData("""{"data":[42,null,"x"]}""")]
    [InlineData("""{"data":{}}""")]
    [InlineData("""[]""")]
    public void Malformed_rows_are_skipped(string json)
    {
        Assert.Empty(SuggestionParser.Parse(json));
    }

    [Theory]
    [InlineData("0A1B2C3D4E5F60718293A4B5C6D7E8F9", "0a1b2c3d4e5f60718293a4b5c6d7e8f9")]
    [InlineData("0a1b2c3d-4e5f-6071-8293-a4b5c6d7e8f9", "0a1b2c3d4e5f60718293a4b5c6d7e8f9")]
    [InlineData("nonsense", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("00000000000000000000000000000000", null)]
    public void UserIds_normalize(string? input, string? expected)
    {
        Assert.Equal(expected, UserIds.Normalize(input));
    }

    [Theory]
    [InlineData("/abc.jpg", true)]
    [InlineData("/a-b_c.png", true)]
    [InlineData("https://evil.example/x.jpg", false)]
    [InlineData("/../x.jpg", false)]
    [InlineData("/a/b.jpg", false)]
    [InlineData("/..", false)]
    [InlineData("abc.jpg", false)]
    [InlineData(null, false)]
    public void Poster_path_validation(string? path, bool valid)
    {
        Assert.Equal(valid, Suggestion.IsTmdbPath(path));
    }

    [Theory]
    [InlineData("/abc.jpg", "/abc.jpg")]
    [InlineData("https://image.tmdb.org/t/p/w500/abc.jpg", "/abc.jpg")]
    [InlineData("https://image.tmdb.org/t/p/original/a-b_c.png", "/a-b_c.png")]
    [InlineData("http://image.tmdb.org/t/p/w500/abc.jpg", null)]
    [InlineData("https://evil.example/t/p/w500/abc.jpg", null)]
    [InlineData("https://image.tmdb.org/t/p/w500/", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Poster_path_normalization(string? input, string? expected)
    {
        Assert.Equal(expected, Suggestion.NormalizePosterPath(input));
    }
}
