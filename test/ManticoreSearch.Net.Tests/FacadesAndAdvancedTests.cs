using System.Net;
using System.Text.Json;
using Manticore;
using Manticore.Models;
using Manticore.Search;
using Xunit;

namespace ManticoreSdk.Tests;

public sealed class FacadesAndAdvancedTests
{
    private static IManticoreClient Create(StubHttpHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9308") };
        return new ManticoreClient(http);
    }

    private static StubHttpHandler Ok(string json = "{}") =>
        new(_ => StubHttpHandler.Json(json));

    [Fact]
    public async Task DocumentExtras_CoverReplacePartialIdsAndUpdateByQuery()
    {
        var handler = Ok("{\"id\":7,\"result\":\"updated\",\"updated\":2,\"deleted\":3,\"hits\":{\"total\":{\"value\":2},\"hits\":[]}}");
        var client = Create(handler);

        await client.Documents.ReplaceAsync("docs", new Item(0, "replaced"), 7);
        await client.Documents.PartialReplaceAsync("docs", 7, new { title = "partial" });
        await client.Documents.UpdateByQueryAsync("docs", new { match_all = new { } }, new { title = "all" });
        await client.Documents.DeleteByIdsAsync("docs", [3, 1, 3]);
        await client.Documents.GetByIdsAsync<Item>("docs", [2, 1]);

        Assert.Equal("/replace", handler.Calls[0].Path);
        Assert.Contains("\"doc\":{\"title\":\"replaced\"}", handler.Calls[0].Body);

        Assert.Equal("/docs/_update/7", handler.Calls[1].Path);
        Assert.Equal("{\"doc\":{\"title\":\"partial\"}}", handler.Calls[1].Body);

        Assert.Equal("/update", handler.Calls[2].Path);
        Assert.Contains("\"query\":{\"match_all\":{}}", handler.Calls[2].Body);

        Assert.Equal("/delete", handler.Calls[3].Path);
        Assert.Contains("\"id\":[1,3]", handler.Calls[3].Body);
        Assert.Contains("\"limit\":2", handler.Calls[3].Body);

        Assert.Equal("/search", handler.Calls[4].Path);
        Assert.Contains("\"in\":{\"id\":[1,2]}", handler.Calls[4].Body);
    }

    [Fact]
    public async Task AdminMaintenance_EmitsExpectedSql()
    {
        var handler = Ok();
        var admin = Create(handler).Admin;

        await admin.StatusAsync("docs", "index%");
        await admin.SettingsAsync("docs");
        await admin.OptimizeAsync("docs", sync: true);
        await admin.FlushRamChunkAsync("docs");
        await admin.FlushRtTableAsync("docs");
        await admin.AlterAddColumnAsync("docs", "score", "float", "notnull");
        await admin.AlterDropColumnAsync("docs", "score");
        await admin.ImportAsync("docs", "/data/docs.tsv");

        Assert.Equal("SHOW TABLE `docs` STATUS LIKE 'index%'", handler.Calls[0].Body);
        Assert.Equal("SHOW TABLE `docs` SETTINGS", handler.Calls[1].Body);
        Assert.Equal("OPTIMIZE TABLE `docs` OPTION sync='1'", handler.Calls[2].Body);
        Assert.Equal("FLUSH RAMCHUNK `docs`", handler.Calls[3].Body);
        Assert.Equal("FLUSH TABLE `docs`", handler.Calls[4].Body);
        Assert.Equal("ALTER TABLE `docs` ADD COLUMN `score` float notnull", handler.Calls[5].Body);
        Assert.Equal("ALTER TABLE `docs` DROP COLUMN `score`", handler.Calls[6].Body);
        Assert.Equal("IMPORT TABLE `docs` FROM '/data/docs.tsv'", handler.Calls[7].Body);
        Assert.All(handler.Calls, c => Assert.Equal("/sql?mode=raw", c.Path));
    }

    [Fact]
    public async Task ManagementFacades_CoverNodesClusterPqUtility()
    {
        var handler = Ok();
        var client = Create(handler);

        await client.Nodes.StatusAsync("thread%");
        await client.Nodes.VariablesAsync(pattern: "max_%");
        await client.Cluster.CreateAsync("c1", path: "/var/lib/manticore");
        await client.Cluster.AddTableAsync("c1", "docs");
        await client.Pq.DocAsync("pq", new { query = new { match = new { title = "abc" } } }, 9);
        await client.Pq.SearchAsync("pq", new { query = new { match_all = new { } } });
        await client.Utility.SuggestAsync("docs", "manticor", new Dictionary<string, object> { ["limit"] = 5 });
        await client.Utility.ExplainQueryAsync("docs", "hello");
        await client.Utility.AutocompleteAsync(new { table = "docs", query = "hel" });

        Assert.Equal("SHOW STATUS LIKE 'thread%'", handler.Calls[0].Body);
        Assert.Equal("SHOW VARIABLES LIKE 'max_%'", handler.Calls[1].Body);
        Assert.Equal("CREATE CLUSTER `c1` '/var/lib/manticore' AS path", handler.Calls[2].Body);
        Assert.Equal("ALTER CLUSTER `c1` ADD `docs`", handler.Calls[3].Body);
        Assert.Equal("/pq/pq/doc/9", handler.Calls[4].Path);
        Assert.Equal("/pq/pq/search", handler.Calls[5].Path);
        Assert.Equal("CALL SUGGEST('manticor','docs',5 AS limit)", handler.Calls[6].Body);
        Assert.Equal("EXPLAIN QUERY `docs` 'hello'", handler.Calls[7].Body);
        Assert.Equal("/autocomplete", handler.Calls[8].Path);
    }

    private static async Task<JsonDocument> CompileBody(IManticoreClient client, StubHttpHandler handler,
        string? query, ManticoreSearchQuery? options = null)
    {
        using var response = await client.Search.SearchRawAsync("docs", query ?? "", options);
        return JsonDocument.Parse(handler.Calls[^1].Body!);
    }

    [Fact]
    public async Task ManticoreSearchQuery_AdvancedFeaturesCompile()
    {
        var handler = Ok();
        var client = Create(handler);

        using var advanced = await CompileBody(client, handler, "hello", new ManticoreSearchQuery
        {
            Knn =
            [
                new KnnQuery("embedding", new float[] { 0.1f, 0.2f }, 10),
                new KnnQuery("embedding2", "find docs", 5)
            ],
            Rrf = new RrfOptions(),
            Aggregations =
            {
                ["year"] = Agg.Terms("year", 10),
                ["avg_score"] = Agg.Metric("avg", "score")
            },
            ScriptFields = { ["double_year"] = new { script = new { inline = "year*2" } } },
            Join = [new JoinQuery("inner", "tags", "tag_id", "id")],
            Options = { ["max_matches"] = 1000 },
            Source = new[] { "title", "year" },
            TrackScores = true,
            StripBadUtf8 = true,
            Profile = true,
            MaxMatches = 500
        });
        var root = advanced.RootElement;

        Assert.Contains(root.GetProperty("query").GetProperty("bool").GetProperty("must").EnumerateArray(),
            e => e.TryGetProperty("query_string", out var q) && q.GetString() == "hello");
        Assert.Equal(2, root.GetProperty("knn").GetArrayLength());
        Assert.True(root.GetProperty("knn")[0].TryGetProperty("query_vector", out _));
        Assert.True(root.GetProperty("knn")[1].TryGetProperty("query", out _));
        Assert.Equal("rrf", root.GetProperty("options").GetProperty("fusion_method").GetString());
        Assert.Equal(1000, root.GetProperty("options").GetProperty("max_matches").GetInt32());
        Assert.True(root.TryGetProperty("aggs", out var aggs));
        Assert.Equal(10, aggs.GetProperty("year").GetProperty("terms").GetProperty("size").GetInt32());
        Assert.Equal("score", aggs.GetProperty("avg_score").GetProperty("avg").GetProperty("field").GetString());
        Assert.True(root.TryGetProperty("script_fields", out _));
        Assert.Equal("docs", root.GetProperty("join")[0].GetProperty("main_table").GetString());
        Assert.True(root.GetProperty("profile").GetBoolean());
        Assert.True(root.GetProperty("track_scores").GetBoolean());
        Assert.Equal(500, root.GetProperty("max_matches").GetInt32());
    }

    [Fact]
    public async Task ChatHybridAndPercolate_Compile()
    {
        var handler = Ok();
        var client = Create(handler);

        using var hybrid = await CompileBody(client, handler, null,
            new ManticoreSearchQuery { Hybrid = new HybridQuery("vector text", "embedding") });
        Assert.Equal("vector text", hybrid.RootElement.GetProperty("hybrid").GetProperty("query").GetString());

        using var chat = await CompileBody(client, handler, null,
            new ManticoreSearchQuery { Chat = new ChatQuery("summarize", "docs", "my-model") });
        Assert.False(chat.RootElement.TryGetProperty("table", out _));
        Assert.False(chat.RootElement.TryGetProperty("query", out _));
        Assert.Equal("my-model", chat.RootElement.GetProperty("chat").GetProperty("model_name").GetString());

        using var percolate = await CompileBody(client, handler, null,
            new ManticoreSearchQuery { RawQuery = new { percolate = new { document = new { title = "match me" } } } });
        Assert.True(percolate.RootElement.GetProperty("query").TryGetProperty("percolate", out _));
    }

    [Fact]
    public async Task InvalidCombinations_Throw()
    {
        var handler = Ok();
        var client = Create(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Search.SearchRawAsync("docs", "q",
            new ManticoreSearchQuery { Chat = new ChatQuery("hello", "docs", "model") }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Search.SearchRawAsync("docs", "",
            new ManticoreSearchQuery { Knn = [new KnnQuery("v", 1, 5), new KnnQuery("v", 2, 5)] }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Search.SearchRawAsync("docs", "",
            new ManticoreSearchQuery { Knn = [new KnnQuery("v", 1, 5)], Hybrid = new HybridQuery("text") }));
    }

    [Fact]
    public void ResultSet_ParsesKnnDist()
    {
        var json = "{\"took\":1,\"hits\":{\"total\":{\"value\":1},\"hits\":[{\"_id\":9,\"_score\":1.2,\"_knn_dist\":0.25,\"_source\":{\"id\":9,\"title\":\"ok\"}}]}}";
        using var doc = JsonDocument.Parse(json);
        var result = ManticoreResultSet<Item>.Parse(doc.RootElement);

        Assert.Equal(0.25, result.Hits[0].KnnDist);
        Assert.Equal("ok", result.Hits[0].Source.Title);
    }

    [Fact]
    public void ResultSet_ParsesProfileAndAggregations()
    {
        var json = """
            {
              "took": 1,
              "hits": {"total": {"value": 1}, "hits": [{"_id": 1, "_score": 1.0, "_source": {"id": 1, "title": "ok"}}]},
              "aggregations": {"by_color": {"buckets": [{"key": "Black", "doc_count": 1}]}},
              "profile": {"query": {"time": "0.001"}}
            }
            """;
        using var doc = JsonDocument.Parse(json);
        var result = ManticoreResultSet<Item>.Parse(doc.RootElement);

        Assert.Equal("Black", result.Aggregations.GetProperty("by_color").GetProperty("buckets")[0].GetProperty("key").GetString());
        Assert.Equal("0.001", result.Profile.GetProperty("query").GetProperty("time").GetString());
    }

    public sealed record Item(
        [property: System.Text.Json.Serialization.JsonPropertyName("id")] long Id,
        [property: System.Text.Json.Serialization.JsonPropertyName("title")] string Title);
}
