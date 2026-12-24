using System.Text.Json;
using System.Text.Json.Serialization;
using Manticore;
using Manticore.Models;
using Manticore.Search;
using Xunit;

namespace ManticoreSdk.Tests;

public sealed class ManticoreSearchQueryTests
{
    private const string HitsJson =
        "{\"took\":1,\"hits\":{\"total\":{\"value\":1},\"hits\":[{\"_id\":1,\"_score\":1," +
        "\"_source\":{\"id\":1,\"title\":\"space team\",\"_year\":2014,\"rating\":8.5}}]}}";

    private static (IManticoreClient Client, StubHttpHandler Handler) Create(string json = "{}")
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(json));
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9308") };
        return (new ManticoreClient(http), handler);
    }

    private static JsonDocument Compile(string? query, ManticoreSearchQuery? options)
    {
        var (client, handler) = Create();
        using var doc = client.Search.SearchRawAsync("docs", query ?? "", options).GetAwaiter().GetResult();
        return JsonDocument.Parse(handler.Calls[^1].Body!);
    }

    [Fact]
    public void FlatSearch_CompilesQuerySortHighlight()
    {
        using var doc = Compile("space team", new ManticoreSearchQuery
        {
            Sort = ["_year:desc"],
            Limit = 10,
            Highlight = ["title"]
        });
        var root = doc.RootElement;

        Assert.Contains(root.GetProperty("query").GetProperty("bool").GetProperty("must").EnumerateArray(),
            e => e.TryGetProperty("query_string", out var q) && q.GetString() == "space team");
        Assert.Equal("desc", root.GetProperty("sort")[0].GetProperty("_year").GetString());
        Assert.Equal(10, root.GetProperty("limit").GetInt32());
        Assert.True(root.GetProperty("highlight").GetProperty("fields").TryGetProperty("title", out _));
    }

    [Fact]
    public void FlatSearch_RawQueryIsPassedThroughVerbatim()
    {
        var raw = new { @bool = new { must = new object[] {
            new { query_string = "space team" },
            new { range = new Dictionary<string, object> { ["_year"] = new { gte = 2000 } } }
        } } };
        using var doc = Compile("ignored", new ManticoreSearchQuery { RawQuery = raw });
        var root = doc.RootElement;

        Assert.Equal(2, root.GetProperty("query").GetProperty("bool").GetProperty("must").GetArrayLength());
        Assert.Equal(2000, root.GetProperty("query").GetProperty("bool").GetProperty("must")[1]
            .GetProperty("range").GetProperty("_year").GetProperty("gte").GetInt32());
    }

    [Fact]
    public void FlatSearch_SortModeCompiles()
    {
        using var doc = Compile("", new ManticoreSearchQuery { Sort = ["_year:desc:id"] });
        Assert.Equal("desc", doc.RootElement.GetProperty("sort")[0].GetProperty("_year").GetProperty("order").GetString());
        Assert.Equal("id", doc.RootElement.GetProperty("sort")[0].GetProperty("_year").GetProperty("mode").GetString());
    }

    [Fact]
    public async Task SqlQuery_BuildsNativeSqlAndParsesHits()
    {
        var (client, handler) = Create(HitsJson);
        var result = await client.Search.SearchAsync<Item>("docs", "space team", new ManticoreSqlQuery
        {
            Filter = "_year >= 2000 AND rating >= 7.0",
            Sort   = "_year DESC",
            Limit  = 10
        });

        Assert.Equal("/sql", handler.Calls[^1].Path);
        Assert.Equal("text/plain", handler.Calls[^1].MediaType);
        Assert.Equal("SELECT * FROM `docs` WHERE MATCH('space team') AND _year >= 2000 AND rating >= 7.0 ORDER BY _year DESC LIMIT 0,10",
            handler.Calls[^1].Body);
        Assert.Equal(1, result.Total);
        Assert.Equal("space team", result.Hits[0].Source.Title);
    }

    [Fact]
    public async Task SqlQuery_TableFacadeAndExtraOptions()
    {
        var (client, handler) = Create(HitsJson);
        await client.GetTable<Item>("docs").SearchAsync("", new ManticoreSqlQuery
        {
            Filter     = "rating > 7.0",
            Select     = "id, title",
            Offset     = 5,
            Limit      = 10,
            MaxMatches = 500,
            Extra      = "OPTION ranker = bm25"
        });

        Assert.Equal("/sql", handler.Calls[^1].Path);
        Assert.Equal("SELECT id, title FROM `docs` WHERE rating > 7.0 LIMIT 5,10 OPTION max_matches = 500 OPTION ranker = bm25",
            handler.Calls[^1].Body);
    }

    [Fact]
    public async Task SqlQuery_HighlightColumnMovedToHitHighlight()
    {
        const string highlighted =
            "{\"took\":1,\"hits\":{\"total\":1,\"hits\":[{\"_id\":1,\"_score\":2704," +
            "\"_source\":{\"id\":1,\"title\":\"space team\",\"_highlight\":\"space <b>team</b>\"}}]}}";
        var (client, handler) = Create(highlighted);
        var result = await client.Search.SearchAsync<Item>("docs", "team", new ManticoreSqlQuery
        {
            Highlight = true
        });

        Assert.Equal("SELECT *, HIGHLIGHT() AS `_highlight` FROM `docs` WHERE MATCH('team')",
            handler.Calls[^1].Body);
        Assert.Equal("space team", result.Hits[0].Source.Title);
        Assert.Equal("space <b>team</b>",
            result.Hits[0].Highlight![ManticoreSqlQuery.DefaultHighlightAlias][0]);
    }

    [Fact]
    public async Task SqlQuery_EscapesQueryStringInMatch()
    {
        var (client, handler) = Create(HitsJson);
        await client.Search.SearchAsync<Item>("docs", "it's \\me", new ManticoreSqlQuery());

        Assert.Equal("SELECT * FROM `docs` WHERE MATCH('it\\'s \\\\me')", handler.Calls[^1].Body);
    }

    [Fact]
    public async Task QueryOnlyOverload_UsesQueryFromOptions()
    {
        var (client, handler) = Create();
        using var doc = await client.Search.SearchRawAsync("docs", new ManticoreSearchQuery("space team")
        {
            Limit = 5
        });
        var root = JsonDocument.Parse(handler.Calls[^1].Body!).RootElement;

        Assert.Contains(root.GetProperty("query").GetProperty("bool").GetProperty("must").EnumerateArray(),
            e => e.TryGetProperty("query_string", out var q) && q.GetString() == "space team");
        Assert.Equal(5, root.GetProperty("limit").GetInt32());
    }

    [Fact]
    public async Task QueryOnlyOverload_CompilesHybridAndChatViaTableFacade()
    {
        var (client, handler) = Create(HitsJson);
        var table = client.GetTable<Item>("docs");

        var hybrid = await table.SearchAsync(new ManticoreSearchQuery
        {
            Hybrid = new HybridQuery("vector text", "embedding")
        });
        using var hybridBody = JsonDocument.Parse(handler.Calls[^1].Body!);
        Assert.Equal("/search", handler.Calls[^1].Path);
        Assert.Equal("vector text", hybridBody.RootElement.GetProperty("hybrid").GetProperty("query").GetString());
        Assert.Equal(1, hybrid.Total);

        await table.SearchAsync(new ManticoreSearchQuery
        {
            Chat = new ChatQuery("summarize", "docs", "my-model")
        });
        using var chatBody = JsonDocument.Parse(handler.Calls[^1].Body!);
        Assert.False(chatBody.RootElement.TryGetProperty("table", out _));
        Assert.False(chatBody.RootElement.TryGetProperty("query", out _));
        Assert.Equal("my-model", chatBody.RootElement.GetProperty("chat").GetProperty("model_name").GetString());
    }

    public sealed record Item(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("title")] string Title);
}
