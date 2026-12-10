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

public class DetailFieldTests
{
    [Fact]
    public void Parses_detail_fields()
    {
        const string json = """
        {"data":[{"id":1,"title":"T","overview":"O","rating":7.14,"backdrop_path":"/b.jpg","name":"Auto Recs","user_name":"anna"}]}
        """;
        var s = Assert.Single(SuggestionParser.Parse(json));
        Assert.Equal("O", s.Overview);
        Assert.Equal(7.14, s.Rating);
        Assert.Equal("/b.jpg", s.BackdropPath);
        Assert.Equal("Auto Recs", s.JobName);
        Assert.Equal("anna", s.UserName);
    }

    [Theory]
    [InlineData("""{"data":[{"id":1,"title":"T","rating":"6.5"}]}""", 6.5)]
    [InlineData("""{"data":[{"id":1,"title":"T","rating":"x"}]}""", null)]
    [InlineData("""{"data":[{"id":1,"title":"T","rating":null}]}""", null)]
    public void Rating_is_tolerant(string json, double? expected)
    {
        Assert.Equal(expected, Assert.Single(SuggestionParser.Parse(json)).Rating);
    }

    [Fact]
    public void ItemDto_sanitizes_detail_fields()
    {
        var s = new Suggestion(1, 5, "movie", "T", null, "2010-01-01", null, null)
        {
            Overview = new string('x', 5000),
            Rating = 11,
            BackdropPath = "https://evil.test/x.jpg",
            JobName = "  ",
            UserName = "anna"
        };
        var dto = Jellyfin.Plugin.SuggestArrHome.Api.ItemDto.From(s);
        Assert.Equal(1500, dto.Overview!.Length);
        Assert.Null(dto.Rating);
        Assert.Null(dto.BackdropPath);
        Assert.Null(dto.JobName);
        Assert.Equal("anna", dto.UserName);
        Assert.Equal(7.1, Jellyfin.Plugin.SuggestArrHome.Api.ItemDto.From(s with { Rating = 7.14 }).Rating);
    }

    [Theory]
    [InlineData("https://seerr.example.com/", "https://seerr.example.com")]
    [InlineData("http://seerr:5055", "http://seerr:5055")]
    [InlineData("https://seerr.example.com/sub/?q=1#x", "https://seerr.example.com/sub")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("https://user:pw@seerr.example.com", null)]
    [InlineData("seerr", null)]
    [InlineData("", null)]
    public void Seerr_url_normalization(string input, string? expected)
    {
        Assert.Equal(expected, new Jellyfin.Plugin.SuggestArrHome.Configuration.PluginConfiguration { SeerrUrl = input }.NormalizedSeerrUrl);
    }
}
