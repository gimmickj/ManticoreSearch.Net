using System.Text.Json;
using System.Text.Json.Serialization;
using Manticore;
using Xunit;

namespace ManticoreSdk.Tests;

public sealed class ClusterTests
{
    private const string OkJson =
        "{\"id\":1,\"result\":\"created\",\"updated\":1,\"deleted\":1,\"found\":true," +
        "\"hits\":{\"total\":{\"value\":0},\"hits\":[]}}";

    private static IManticoreClient Create(StubHttpHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9308") };
        return new ManticoreClient(http);
    }

    private static StubHttpHandler Ok() => new(_ => StubHttpHandler.Json(OkJson));

    private static async IAsyncEnumerable<Item> Stream()
    {
        yield return new Item(9, "streamed");
        await Task.CompletedTask;
    }

    [Fact]
    public async Task DocumentWrites_IncludeClusterWhenProvided()
    {
        var handler = Ok();
        var docs = Create(handler).Documents;
        var query = new { match_all = new { } };
        var fields = new { title = "x" };

        await docs.AddAsync("docs", new Item(1, "a"), cluster: "testcluster");
        await docs.ReplaceAsync("docs", new Item(1, "a"), cluster: "testcluster");
        await docs.AddRangeAsync("docs", [new Item(2, "b")], cluster: "testcluster");
        await docs.ReplaceRangeAsync("docs", [new Item(3, "c")], cluster: "testcluster");
        await docs.StreamBulkAsync("docs", Stream(), cluster: "testcluster");
        await docs.UpdateAsync("docs", 1, fields, cluster: "testcluster");
        await docs.UpdateByQueryAsync("docs", query, fields, cluster: "testcluster");
        await docs.DeleteAsync("docs", 1, cluster: "testcluster");
        await docs.DeleteByIdsAsync("docs", [1, 2], cluster: "testcluster");
        await docs.DeleteByQueryAsync("docs", query, cluster: "testcluster");

        Assert.Equal(10, handler.Calls.Count);
        foreach (var call in handler.Calls)
        {
            var lines = call.Path == "/bulk"
                ? call.Body!.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                : [call.Body!];
            foreach (var line in lines)
            {
                using var json = JsonDocument.Parse(line);
                var payload = call.Path == "/bulk"
                    ? json.RootElement.EnumerateObject().First().Value
                    : json.RootElement;
                Assert.Equal("docs", payload.GetProperty("table").GetString());
                Assert.Equal("testcluster", payload.GetProperty("cluster").GetString());
            }
        }
    }

    [Fact]
    public async Task DocumentWrites_AndReads_OmitClusterForLocalTables()
    {
        var handler = Ok();
        var docs = Create(handler).Documents;

        await docs.AddAsync("docs", new Item(1, "a"));
        await docs.AddRangeAsync("docs", [new Item(2, "b")]);
        await docs.DeleteAsync("docs", 1);
        await docs.GetByIdAsync<Item>("docs", 1);
        await docs.PartialReplaceAsync("docs", 1, new { title = "x" });

        foreach (var call in handler.Calls)
        {
            var lines = call.Path == "/bulk"
                ? call.Body!.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                : [call.Body!];
            foreach (var line in lines)
            {
                using var json = JsonDocument.Parse(line);
                var payload = call.Path == "/bulk"
                    ? json.RootElement.EnumerateObject().First().Value
                    : json.RootElement;
                Assert.False(payload.TryGetProperty("cluster", out _));
            }
        }
    }

    [Fact]
    public async Task TableFacade_PropagatesClusterToWritesOnly()
    {
        var handler = Ok();
        var table = Create(handler).GetTable<Item>("docs", "testcluster");
        Assert.Equal("testcluster", table.Cluster);

        await table.AddAsync(new Item(1, "a"));
        await table.AddRangeAsync([new Item(2, "b")]);
        await table.UpdateAsync(1, new { title = "x" });
        await table.DeleteAsync(1);
        await table.PartialReplaceAsync(1, new { title = "x" });
        await table.GetByIdAsync(1);
        await table.SearchAsync("hello");

        await Assert.ThrowsAsync<NotSupportedException>(() => table.StreamBulkAsync(Stream()));

        Assert.Equal("/insert", handler.Calls[0].Path);
        Assert.Equal("/bulk", handler.Calls[1].Path);
        Assert.Equal("/update", handler.Calls[2].Path);
        Assert.Equal("/delete", handler.Calls[3].Path);
        foreach (var i in new[] { 0, 2, 3 })
        {
            using var json = JsonDocument.Parse(handler.Calls[i].Body!);
            Assert.Equal("testcluster", json.RootElement.GetProperty("cluster").GetString());
        }
        using (var bulk = JsonDocument.Parse(handler.Calls[1].Body!.Trim()))
        {
            var payload = bulk.RootElement.EnumerateObject().First().Value;
            Assert.Equal("testcluster", payload.GetProperty("cluster").GetString());
        }

        Assert.Equal("/docs/_update/1", handler.Calls[4].Path);
        Assert.Equal("{\"doc\":{\"title\":\"x\"}}", handler.Calls[4].Body);

        foreach (var i in new[] { 4, 5, 6 })
        {
            using var json = JsonDocument.Parse(handler.Calls[i].Body!);
            Assert.False(json.RootElement.TryGetProperty("cluster", out _));
        }
    }

    [Fact]
    public async Task TableFacade_StreamBulk_WorksWithoutCluster()
    {
        var handler = Ok();
        var table = Create(handler).GetTable<Item>("docs");

        Assert.Equal(1, await table.StreamBulkAsync(Stream()));
        var call = Assert.Single(handler.Calls);
        Assert.Equal("/bulk", call.Path);
        using var json = JsonDocument.Parse(call.Body!.Trim());
        var payload = json.RootElement.EnumerateObject().First().Value;
        Assert.False(payload.TryGetProperty("cluster", out _));
    }

    [Fact]
    public void GetTable_WithoutCluster_LeavesClusterNull()
    {
        var table = Create(Ok()).GetTable<Item>("docs");
        Assert.Equal("docs", table.Name);
        Assert.Null(table.Cluster);
    }

    public sealed record Item(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("title")] string Title);
}
