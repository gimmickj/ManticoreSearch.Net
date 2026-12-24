using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Manticore;
using Manticore.Client;
using Manticore.Models;
using Manticore.Search;
using Xunit;

namespace ManticoreSdk.Tests;

public sealed class ClientTests
{
    private static IManticoreClient Create(StubHttpHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9308") };
        return new ManticoreClient(http);
    }

    [Fact]
    public async Task CreateTable_InfersColumnsAndAttributes()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{}"));
        var client = Create(handler);

        await client.Admin.CreateTableAsync<Doc>("docs");

        var call = Assert.Single(handler.Calls);
        Assert.Equal("/sql?mode=raw", call.Path);
        Assert.Equal("text/plain", call.MediaType);
        Assert.Contains("CREATE TABLE IF NOT EXISTS `docs` (id bigint", call.Body);
        Assert.Contains("`title` text", call.Body);
        Assert.Contains("`year` integer", call.Body);
        Assert.Contains("`score` float", call.Body);
        Assert.Contains("`tags` json", call.Body);
        Assert.DoesNotContain("`ignored`", call.Body);
    }

    [Fact]
    public async Task Add_WrapsFieldsInDocAndReadsId()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{\"id\":42,\"result\":\"created\"}"));
        var client = Create(handler);

        var id = await client.Documents.AddAsync("docs", new Doc(0, "Hello", 2026, 9.1, ["a"]));

        Assert.Equal(42, id);
        var call = Assert.Single(handler.Calls);
        Assert.Equal("/insert", call.Path);
        using var body = JsonDocument.Parse(call.Body!);
        Assert.Equal("docs", body.RootElement.GetProperty("table").GetString());
        Assert.Equal("Hello", body.RootElement.GetProperty("doc").GetProperty("title").GetString());
        Assert.False(body.RootElement.GetProperty("doc").TryGetProperty("id", out _));
    }

    [Fact]
    public async Task StreamBulk_FlushesBatchesAsNdjson()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{\"errors\":false}"));
        var client = Create(handler);

        async IAsyncEnumerable<Doc> Source()
        {
            for (var i = 1; i <= 5; i++)
                yield return new Doc(i, $"title{i}", 2000 + i, 8.0, []);
            await Task.CompletedTask;
        }

        var count = await client.Documents.StreamBulkAsync("docs", Source(), batchSize: 2);

        Assert.Equal(5, count);
        Assert.Equal(3, handler.Calls.Count);
        Assert.All(handler.Calls, c =>
        {
            Assert.Equal("/bulk", c.Path);
            Assert.Equal("application/x-ndjson", c.MediaType);
        });
        Assert.Equal(2, handler.Calls[0].Body!.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Single(handler.Calls[2].Body!.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task FlatSearch_CompilesQuerySortHighlightAndExtra()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{}"));
        var client = Create(handler);

        using var response = await client.Search.SearchRawAsync("docs", "hello", new ManticoreSearchQuery
        {
            Sort = ["year:desc"],
            Limit = 10,
            Highlight = ["title"],
            Extra = { ["knn"] = new Dictionary<string, object> { ["field"] = "embedding" } }
        });

        var call = Assert.Single(handler.Calls);
        Assert.Equal("/search", call.Path);
        using var json = JsonDocument.Parse(call.Body!);
        Assert.Equal("docs", json.RootElement.GetProperty("table").GetString());
        var query = json.RootElement.GetProperty("query").GetProperty("bool");
        Assert.Contains(query.GetProperty("must").EnumerateArray(), e =>
            e.TryGetProperty("query_string", out var s) && s.GetString() == "hello");
        Assert.Equal("desc", json.RootElement.GetProperty("sort")[0].GetProperty("year").GetString());
        Assert.Equal(10, json.RootElement.GetProperty("limit").GetInt32());
        Assert.True(json.RootElement.GetProperty("highlight").GetProperty("fields").TryGetProperty("title", out _));
        Assert.True(json.RootElement.TryGetProperty("knn", out _));
    }

    [Fact]
    public async Task Http200WithError_ThrowsBadRequest()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{\"error\":\"unknown column\"}"));
        var client = Create(handler);

        var ex = await Assert.ThrowsAsync<ManticoreBadRequestException>(
            () => client.SqlRawAsync("SELECT bad"));
        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Contains("unknown column", ex.Message);
        Assert.NotNull(ex.Error);
        Assert.Equal("unknown column", ex.Error!.Value.GetString());
    }

    [Fact]
    public async Task StatusCodes_MapToSpecificExceptions()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{\"error\":\"missing\"}", HttpStatusCode.NotFound));
        var client = Create(handler);

        await Assert.ThrowsAsync<ManticoreNotFoundException>(() => client.SqlRawAsync("SELECT 1"));
        Assert.IsType<ManticoreTooManyRequestsException>(
            ManticoreException.FromStatusCode(HttpStatusCode.TooManyRequests, "slow down"));
        Assert.IsType<ManticoreServerException>(
            ManticoreException.FromStatusCode(HttpStatusCode.InternalServerError, "boom"));
        Assert.IsType<ManticoreTimeoutException>(
            ManticoreException.FromStatusCode(HttpStatusCode.GatewayTimeout, "timeout"));
    }

    [Fact]
    public void ExceptionFactory_CarriesStructuredErrorRetryAfterAndTransientFlag()
    {
        var missing = ManticoreException.FromStatusCode(HttpStatusCode.NotFound, "missing");
        Assert.Equal("missing", missing.Message);
        Assert.False(missing.IsTransient);

        using var doc = JsonDocument.Parse("{\"error\":{\"reason\":\"slow down\",\"code\":429}}");
        var retryAfter = TimeSpan.FromSeconds(3);
        var throttled = Assert.IsType<ManticoreTooManyRequestsException>(
            ManticoreException.FromStatusCode(HttpStatusCode.TooManyRequests, "",
                retryAfter: retryAfter, error: doc.RootElement.GetProperty("error")));

        Assert.Equal(retryAfter, throttled.RetryAfter);
        Assert.True(throttled.IsTransient);
        Assert.NotNull(throttled.Error);
        Assert.Equal("slow down", throttled.Error!.Value.GetProperty("reason").GetString());
        Assert.True(ManticoreException.FromStatusCode(HttpStatusCode.ServiceUnavailable, "busy").IsTransient);
        Assert.False(ManticoreException.FromStatusCode(HttpStatusCode.BadRequest, "bad").IsTransient);
    }

    [Fact]
    public async Task Transient503_ThrowsOnceWithoutRetry()
    {
        var attempts = 0;
        var handler = new StubHttpHandler(_ =>
        {
            attempts++;
            return StubHttpHandler.Json("{\"error\":\"busy\"}", HttpStatusCode.ServiceUnavailable);
        });
        var client = Create(handler);

        await Assert.ThrowsAsync<ManticoreServerException>(
            () => client.Search.SearchAsync<Doc>("docs", ""));
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task GetVersion_HandlesArrayAndObjectRoots()
    {
        var array = Create(new StubHttpHandler(_ => StubHttpHandler.Json(
            "[{\"data\":[{\"version\":\"32.1.3\"}]}]")));
        var obj = Create(new StubHttpHandler(_ => StubHttpHandler.Json(
            "{\"data\":[{\"version\":\"32.1.3\"}]}")));
        var func = Create(new StubHttpHandler(_ => StubHttpHandler.Json(
            "[{\"data\":[{\"version()\":\"32.1.3\"}]}]")));

        Assert.Equal("32.1.3", await array.Admin.GetVersionAsync());
        Assert.Equal("32.1.3", await obj.Admin.GetVersionAsync());
        Assert.Equal("32.1.3", await func.Admin.GetVersionAsync());
    }

    [Fact]
    public async Task HealthCheck_ReflectsEndpointAvailability()
    {
        var ok = Create(new StubHttpHandler(_ => StubHttpHandler.Json("{}")));
        var down = Create(new StubHttpHandler(_ => StubHttpHandler.Json("{\"error\":\"down\"}", HttpStatusCode.ServiceUnavailable)));

        Assert.True(await ok.HealthCheckAsync());
        Assert.False(await down.HealthCheckAsync());
    }

    public sealed record Doc(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("year")] int Year,
        [property: JsonPropertyName("score"), ManticoreColumn("float")] double Score,
        [property: JsonPropertyName("tags")] string[] Tags,
        [property: JsonIgnore] string? Ignored = null);
}
