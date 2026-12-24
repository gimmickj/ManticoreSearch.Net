# ManticoreSearch.Net

[English](README.md) | [简体中文](README.zh-CN.md)

**A minimal, strongly-typed .NET client for [Manticore Search](https://manticoresearch.com/) — with no private query DSL.**

[![NuGet](https://img.shields.io/nuget/vpre/ManticoreSearch.Net?style=flat-square&logo=nuget&color=004880)](https://www.nuget.org/packages/ManticoreSearch.Net)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512bd4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)

`ManticoreSearch.Net` talks to Manticore's HTTP JSON endpoint (`9308`) and native `/sql` endpoint. It gives you two flat, declarative search entries that map 1:1 to Manticore's own APIs: string conditions go to official SQL, advanced JSON features go to `/search`. No expression-tree translation, no client-side filter parser, no hidden retry pool.

---

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [Installation](#installation)
- [Quick Start](#quick-start)
- [Client Setup](#client-setup)
  - [Pure client (no DI required)](#pure-client-no-di-required)
  - [Optional dependency injection](#optional-dependency-injection)
  - [Authentication](#authentication)
- [Search](#search)
  - [SQL-style search (string Filter)](#sql-style-search-string-filter)
  - [JSON-style search (full /search features)](#json-style-search-full-search-features)
  - [Results](#results)
- [Documents](#documents)
  - [Replication cluster](#replication-cluster)
  - [Model mapping](#model-mapping)
- [Tables & Server Administration](#tables--server-administration)
- [Escape Hatches & Error Handling](#escape-hatches--error-handling)
- [Design Decisions](#design-decisions)
- [Build & Test](#build--test)
- [License](#license)

## Features

| Area | What is covered |
|---|---|
| **Search (SQL)** | `SearchAsync(query, ManticoreSqlQuery)` — string `Filter`, `Sort`, `Limit`, `Offset`, `Highlight`, `Select`, `MaxMatches`, `Extra`, compiled to official Manticore SQL |
| **Search (JSON)** | `SearchAsync(query, ManticoreSearchQuery)` or `SearchAsync(ManticoreSearchQuery)` — `query_string`, `RawQuery`, `sort`, `highlight`, `knn`, `rrf`, `hybrid`, `chat`, `join`, `aggs`, `script_fields`, `expressions`, `_source`, `profile` |
| **Documents** | `Add`, `Replace`, `Update`, `PartialReplace`, `Delete`, `GetById`, `GetByIds`, `UpdateByQuery`, `DeleteByIds`, `DeleteByQuery`, `AddRange`, `ReplaceRange`, `StreamBulk`; optional `cluster` on writes for replicated tables |
| **Tables** | `CreateTableAsync<T>` with model-inferred columns, `Describe`, `Status`, `Settings`, `AlterAddColumn`, `AlterDropColumn`, `Optimize`, `FlushRamChunk`, `FlushRtTable`, `Truncate`, `Import`, `Drop` |
| **Server** | `Admin`, `Nodes`, `Cluster`, `Pq`, `Utility` facades mirroring the official PHP SDK |
| **Transport** | HTTP/2, gzip/deflate decompression, `Retry-After`, structured exceptions, HTTP 200 with `"error"` detection |
| **Usage** | Self-contained `new ManticoreClient(url)` or optional `services.AddManticore(...)` |

## Requirements

- .NET 10.0 / 11.0 (`net10.0;net11.0`), nullable reference types enabled
- Manticore Search with the HTTP JSON interface enabled on port `9308` (verified against `32.1.3`)
- No dependency on the MySQL protocol (`9306`), `MySqlConnector`, or any ORM

## Installation

```bash
dotnet add package ManticoreSearch.Net --prerelease
```

Or reference the project directly:

```bash
dotnet add reference path/to/src/ManticoreSearch.Net/ManticoreSearch.Net.csproj
```

Package version and metadata are centralized in `Directory.Build.props` (currently `1.0.0-preview.1`), and package versions are managed centrally in `Directory.Packages.props`.

## Quick Start

Start a Manticore instance locally:

```bash
docker run --rm --name manticore -p 9306:9306 -p 9308:9308 manticoresearch/manticore:32.1.3
```

Full working program (also available in `ManticoreSearch.Net.Sample`):

```csharp
using System.Text.Json.Serialization;
using Manticore;
using Manticore.Models;
using Manticore.Search;

await using var client = new ManticoreClient("http://127.0.0.1:9308");
var movies = client.GetTable<Movie>("sdk_movies");

await movies.DropAsync();
await movies.CreateAsync();
await movies.AddRangeAsync([
    new Movie(1, "Interstellar space team", 2014, 8.5),
    new Movie(2, "Inception", 2010, 8.8),
    new Movie(3, "Alien", 1979, 8.4),
    new Movie(4, "Star Trek: Nemesis", 2002, 6.4)
]);

// 1. String conditions via Manticore's native SQL — zero client-side parsing.
var sqlHits = await movies.SearchAsync("space team", new ManticoreSqlQuery
{
    Filter    = "_year >= 2000 AND rating >= 7.0",
    Sort      = "_year DESC",
    Limit     = 10,
    Highlight = true
});

// 2. Structured /search JSON for highlight fields, KNN, aggregations, joins, etc.
var jsonHits = await movies.SearchAsync("space team", new ManticoreSearchQuery
{
    Sort      = ["_year:desc"],
    Limit     = 10,
    Highlight = ["title"]
});

foreach (var hit in jsonHits.Hits)
    Console.WriteLine($"{hit.Id} {hit.Source.Title}: {string.Join("|", hit.Highlight?["title"] ?? [])}");

await movies.DropAsync();

public sealed record Movie(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("_year")] int Year,
    [property: JsonPropertyName("rating")] double Rating);
```

## Client Setup

### Pure client (no DI required)

```csharp
await using var client = new ManticoreClient("http://127.0.0.1:9308");

// Or with options:
await using var configured = new ManticoreClient(new ManticoreOptions
{
    Url                  = "http://127.0.0.1:9308",
    ApiKey               = "user:password",   // Basic auth when ':' is present, otherwise Bearer
    Timeout              = TimeSpan.FromSeconds(30),
    UseCompression       = true,
    DefaultRequestHeaders = new Dictionary<string, string> { ["X-Tenant"] = "demo" }
});
```

`ManticoreOptions` has a single `Url` (default `http://127.0.0.1:9308`), plus optional `ApiKey`, `Timeout`, `UseCompression`, and `DefaultRequestHeaders`. There is no node array and no failover pool.

### Optional dependency injection

```csharp
services.AddManticore();                                    // defaults to http://127.0.0.1:9308
services.AddManticore(opt =>
{
    opt.Url = "http://127.0.0.1:9308";
    opt.ApiKey = "admin:LocalTest#2026";
}, http => http.Timeout = TimeSpan.FromSeconds(10));

// Later: inject IManticoreClient (or ManticoreClient)
public sealed class SearchService(IManticoreClient client)
{
    public Task<ManticoreResultSet<Movie>> FindAsync(string text)
        => client.GetTable<Movie>("movies").SearchAsync(text, new ManticoreSqlQuery { Limit = 20 });
}
```

`AddManticore` returns an `IHttpClientBuilder`, so resilience strategies from `Microsoft.Extensions.Http.Resilience` plug directly into the HTTP pipeline (DI path only; `new ManticoreClient(url)` creates its own `HttpClient`):

```csharp
using Microsoft.Extensions.Http.Resilience;
using Polly;

services.AddManticore(opt => opt.Url = "http://127.0.0.1:9308")
    .AddResilienceHandler("manticore", pipeline => pipeline.AddRetry(new HttpRetryStrategyOptions
    {
        MaxRetryAttempts = 3,
        Delay = TimeSpan.FromMilliseconds(200)
    }));
```

Retries are driven by HTTP status codes (e.g. 503/504); an HTTP 200 response whose JSON body contains an `error` is not retried. You may also pass your own `HttpClient` to `new ManticoreClient(httpClient, options)` when using `IHttpClientFactory` directly.

### Authentication

Manticore's HTTP API has no authentication by default (`auth = 0`). With `auth = 1`, set `ManticoreOptions.ApiKey` to `"user:password"` (HTTP Basic) or a Bearer token from `POST /token`. The samples hard-code the local authenticated instance (`http://127.0.0.1:9308`, `admin:LocalTest#2026`, an account with table/DDL permissions); edit `Url` and `ApiKey` in `samples/ManticoreSearch.Net.Sample/Program.cs` or `samples/ManticoreSearch.Net.WebApi.Sample/Program.cs` for your own server:

```csharp
await using var client = new ManticoreClient(new ManticoreOptions
{
    Url    = "https://search.example.com:9443",
    ApiKey = "admin:strong-password" // "user:password" sends HTTP Basic; anything else sends Bearer
});
```

## Search

`ISearchOperations` and `IManticoreTable<T>` expose two `SearchAsync` overloads. Both return `ManticoreResultSet<T>`.

### SQL-style search (string Filter)

Use `ManticoreSqlQuery` when you want Meilisearch / Typesense-like flat parameters and string conditions. The query text becomes `MATCH('...')` (properly escaped) and `Filter` is **passed verbatim** as Manticore SQL — the exact syntax documented by Manticore.

```csharp
var result = await movies.SearchAsync("space team", new ManticoreSqlQuery
{
    Filter    = "_year >= 2000 AND rating >= 7.0",
    Sort      = "_year DESC",
    Limit     = 10,
    Highlight = true
});

string? highlighted = result.Hits[0].Highlight?[ManticoreSqlQuery.DefaultHighlightAlias]?[0];
```

Generated SQL:

```sql
SELECT *, HIGHLIGHT() AS `_highlight` FROM `sdk_movies`
WHERE MATCH('space team') AND _year >= 2000 AND rating >= 7.0
ORDER BY _year DESC LIMIT 0,10
```

| Property | Meaning |
|---|---|
| `Filter` | Official SQL `WHERE` fragment without the `WHERE` keyword; combined with `MATCH(...)` using `AND` |
| `Select` | Projection clause, defaults to `*` |
| `Sort` | `ORDER BY` clause without the keyword, e.g. `"_year DESC"` |
| `Limit` / `Offset` | `LIMIT offset,limit` |
| `MaxMatches` | `OPTION max_matches = N` |
| `Highlight` | Adds `HIGHLIGHT() AS _highlight`; the column is stripped from `_source` and exposed as `hit.Highlight["_highlight"]` |
| `HighlightAlias` | Override the alias (default `ManticoreSqlQuery.DefaultHighlightAlias` = `"_highlight"`) |
| `Extra` | Verbatim SQL suffix, e.g. `"OPTION ranker = bm25"` |

> **Note:** `HIGHLIGHT()` returns one merged string for all matched text fields and uses Manticore's default `<b>` tags; it is not a per-field highlight dictionary. For per-field highlighting or custom tags, use `ManticoreSearchQuery` below.

### JSON-style search (full /search features)

Use `ManticoreSearchQuery` for the complete Manticore `/search` JSON API. The body mirrors the server schema 1:1. Pass the text as the first argument when you want a `query_string` search; use the single-parameter `SearchAsync(ManticoreSearchQuery)` overload when the query comes from `RawQuery`, `Hybrid`, `Chat`, `Knn` or `Query` on the options object (no empty `""` placeholder needed).

```csharp
var result = await movies.SearchAsync("space team", new ManticoreSearchQuery
{
    Sort      = ["_year:desc"],
    Limit     = 10,
    Highlight = ["title"],
    HighlightSettings = new { pre_tags = "<em>", post_tags = "</em>" }
});

// Equivalent: query text inside the options object
var same = await movies.SearchAsync(new ManticoreSearchQuery("space team")
{
    Sort  = ["_year:desc"],
    Limit = 10
});

// Filtered query with raw official JSON query node
var filtered = await movies.SearchAsync(new ManticoreSearchQuery
{
    RawQuery = new { @bool = new { must = new object[] {
        new { query_string = "space team" },
        new { range = new Dictionary<string, object> { ["_year"] = new { gte = 2000 } } }
    } } },
    Sort  = ["_year:desc"],
    Limit = 10
});
```

`Sort` accepts `"field"`, `"field:asc|desc"`, and `"field:desc:mode"` (e.g. `"_year:desc:id"`). `HighlightSettings` merges arbitrary highlight options (`pre_tags`, `post_tags`, etc.) into the `highlight` object.

Advanced features are exposed via `SearchParts` helpers:

```csharp
var vector = await movies.SearchAsync("find similar", new ManticoreSearchQuery
{
    Knn =
    [
        new KnnQuery("embedding", new float[] { 0.1f, 0.2f }, 10),
        new KnnQuery("embedding2", "query text", 5)
    ],
    Rrf = new RrfOptions(),
    Aggregations =
    {
        ["by_year"]   = Agg.Terms("_year", 10),
        ["avg_score"] = Agg.Metric("avg", "rating")
    },
    ScriptFields = { ["double_year"] = new { script = new { inline = "_year*2" } } },
    Join = [new JoinQuery("inner", "tags", "tag_id", "id")],
    Source = new[] { "title", "_year" },
    Options = { ["max_matches"] = 1000 },
    Profile = true
});

// Hybrid, chat and other JSON nodes (no separate query argument)
var hybrid = await movies.SearchAsync(new ManticoreSearchQuery
{
    Hybrid = new HybridQuery("vector text", "embedding")
});

var chat = await movies.SearchAsync(new ManticoreSearchQuery
{
    Chat = new ChatQuery("summarize", "docs", "my-model")
});
```

`QueryCompiler` enforces Manticore's combination rules and throws `InvalidOperationException` for impossible bodies (e.g. multiple KNN branches without RRF, `Chat` combined with `Hybrid`/KNN/query, `Hybrid` combined with KNN). `RawQuery` overrides `Query` and is passed through verbatim as the `query` node. `SearchRawAsync` returns the raw `JsonDocument` from `/search`.

### Results

```csharp
public sealed class ManticoreResultSet<T>
{
    long Total; string TotalRelation; long Took; bool TimedOut;
    IReadOnlyList<ManticoreHit<T>> Hits;
    JsonElement Facets; JsonElement Aggregations; JsonElement Profile;
}

public sealed record ManticoreHit<T>(
    long Id, double Score, T Source,
    Dictionary<string, List<string>>? Highlight = null,
    double? KnnDist = null);
```

`ManticoreResultSet<T>.Parse(JsonElement root)` and `Parse(JsonElement root, JsonSerializerOptions jsonOptions)` are public for callers who already hold a JSON response.

## Documents

```csharp
// Insert / replace; id = 0 lets Manticore assign an id (or reads it from the model's "id" field)
long id = await movies.AddAsync(new Movie(1, "Interstellar", 2014, 8.5));
await movies.ReplaceAsync(new Movie(1, "Interstellar", 2014, 8.6));

// Batch and streaming bulk
await movies.AddRangeAsync(movieList);
await movies.StreamBulkAsync(movieStream, batchSize: 100);

// Partial update and query-driven update / delete
await movies.UpdateAsync(1, new { rating = 9.0 });
await movies.PartialReplaceAsync(1, new { title = "Interstellar (2014)" });
long updated = await movies.UpdateByQueryAsync(
    new { range = new Dictionary<string, object> { ["_year"] = new { lt = 2000 } } },
    new { rating = 0 });
long deleted = await movies.DeleteByIdsAsync([1, 2]);

var one  = await movies.GetByIdAsync(1);
var many = await movies.GetByIdsAsync([1, 2]);
```

All document operations are also available on `client.Documents` with an explicit `table` argument.

### Replication cluster

For replicated tables, Manticore requires a `cluster` field alongside `table` in JSON write bodies. Bind it once on the table facade (matching the official PHP SDK's `$table->setCluster(...)`):

```csharp
var movies = client.GetTable<Movie>("sdk_movies", "testcluster");
await movies.AddAsync(new Movie(1, "Interstellar", 2014, 8.5)); // { "table": "sdk_movies", "cluster": "testcluster", ... }
await movies.UpdateAsync(1, new { rating = 9.0 });
await movies.DeleteAsync(1);
```

Or pass `cluster` explicitly on `client.Documents` — `AddRangeAsync`, `ReplaceRangeAsync` and `StreamBulkAsync` add it to every NDJSON line. `AddRangeAsync` on the table facade also works with clustered tables:

```csharp
await client.Documents.AddAsync("sdk_movies", new Movie(1, "Interstellar", 2014, 8.5),
    cluster: "testcluster");
```

Reads (`SearchAsync`, `GetByIdAsync`, `GetByIdsAsync`) and `client.Cluster.*` do not need `cluster`. Two write operations intentionally match the official PHP SDK and do not support replicated tables: `PartialReplaceAsync` (`/{table}/_update/{id}`) has no `cluster` parameter — use `UpdateAsync` (or `GetByIdAsync` + `ReplaceAsync` when changing a full-text field); `StreamBulkAsync` on a clustered table throws `NotSupportedException` (indexer-assisted bulk restriction) — use `AddRangeAsync`. Manticore 32's Buddy plugin does accept a cluster prefix on that path (`POST /{cluster}:{table}/_update/{id}`), but this SDK deliberately does not wrap it to stay consistent with the PHP SDK; use `client.RawAsync` directly if you need it.

The SDK targets a single `ManticoreOptions.Url` with no node pool or failover: put a load balancer or VIP in front of the HTTP port for high availability. With authentication enabled, all nodes must share a byte-identical `auth.json` so Bearer tokens issued on one node are accepted by the others.

### Model mapping

`CreateTableAsync<T>` infers `id bigint` plus one column per readable property (unless `[JsonIgnore]`). Column name resolution order: `[ManticoreColumn(Name = "...")]` → `[JsonPropertyName("...")]` → camelCase. Note that document serialization only sees `[JsonPropertyName]` / camelCase, so keep `ManticoreColumn.Name` identical to the JSON property name to avoid column mismatches. Type resolution: `[ManticoreColumn("...")]` overrides the inferred column type.

| CLR type | Inferred column type |
|---|---|
| `string` | `text` |
| `bool` | `bool` |
| `float`, `double`, `decimal` | `float` |
| `DateTime`, `DateTimeOffset` | `timestamp` |
| Other primitives, enums | `integer` |
| Everything else | `json` |

```csharp
public sealed record Article(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("body_text")]
    [property: ManticoreColumn("string")] string Body);
```

## Tables & Server Administration

`ITablesOperations` (`client.Tables`, also on `client.Admin` and `IManticoreTable<T>`):

`DescribeAsync`, `StatusAsync`, `SettingsAsync`, `AlterAddColumnAsync`, `AlterDropColumnAsync`, `OptimizeAsync`, `FlushRamChunkAsync`, `FlushRtTableAsync`, `TruncateAsync`, `ImportAsync`, `DropAsync`.

`IAdminOperations` adds `CreateTableAsync<T>`, `ShowTablesAsync`, and `GetVersionAsync`.

Server-level facades mirror the official PHP SDK:

- `client.Nodes` — `StatusAsync`, `TablesAsync`, `VariablesAsync`, `ThreadsAsync`, `PluginsAsync`, `AgentStatusAsync`, `DebugAsync`, `SetAsync`, `CreateFunctionAsync`, `CreatePluginAsync`, `ReloadTablesAsync`, `FlushLogsAsync`, ...
- `client.Cluster` — `CreateAsync`, `DeleteAsync`, `JoinAsync`, `AddTableAsync`, `DropTableAsync`, `UpdateNodesAsync`, `SetGlobalAsync`
- `client.Pq` — `DocAsync`, `SearchAsync`, `DeleteByQueryAsync`
- `client.Utility` — `SuggestAsync`, `QSuggestAsync`, `KeywordsAsync`, `AutocompleteAsync`, `ExplainQueryAsync`, `TokenAsync`

Operations returning `JsonDocument` give you the raw Manticore response without a lossy wrapper.

## Escape Hatches & Error Handling

```csharp
// Raw SQL via /sql?mode=raw (columns/data/error/warning format)
using var rows = await client.SqlRawAsync("SELECT COUNT(*) AS n FROM sdk_movies");

// Any HTTP JSON endpoint not covered by a facade
using var custom = await client.RawAsync(HttpMethod.Post, "/autocomplete", new { table = "movies", query = "spa" });

// Health check (SELECT 1)
bool healthy = await client.HealthCheckAsync();
```

Errors are mapped to `ManticoreException` (namespace `Manticore.Client`) subclasses by HTTP status code; Manticore's habit of returning HTTP 200 with an `"error"` field is also detected and thrown as `ManticoreBadRequestException`.

| Exception | Condition |
|---|---|
| `ManticoreBadRequestException` | 400 / 422 or query error in a 200 payload |
| `ManticoreNotFoundException` | 404 |
| `ManticoreTimeoutException` | 408 / 504 |
| `ManticoreTooManyRequestsException` | 429 (`RetryAfter` populated from header) |
| `ManticoreServerException` | 5xx |
| `ManticoreException` | Any other HTTP failure |

The base exception exposes `StatusCode`, `Error` (the raw JSON `error` field), `RetryAfter`, and `IsTransient`. Messages come verbatim from Manticore — the SDK does not invent default wording.

## Design Decisions

- **Two APIs, two official endpoints.** String conditions are never parsed on the client: they go to `/sql` where Manticore's own SQL parser handles them. Advanced JSON capabilities go to `/search` with structured parameters or `RawQuery`.
- **No expression trees.** `Filter(x => x.Year >= 2000)` is deliberately absent; the mapping to Manticore's JSON query tree adds complexity without clarity.
- **Pure client first, DI optional.** `new ManticoreClient(url)` needs no service container; `AddManticore` is a convenience layer, not a requirement.

## Build & Test

```bash
dotnet build ManticoreSearch.Net.slnx
dotnet test ManticoreSearch.Net.slnx
dotnet run --project samples/ManticoreSearch.Net.Sample
dotnet run --project samples/ManticoreSearch.Net.WebApi.Sample
dotnet pack src/ManticoreSearch.Net/ManticoreSearch.Net.csproj -c Release
```

`dotnet pack` produces `ManticoreSearch.Net.1.0.0-preview.5.nupkg` and `.snupkg` containing both `net10.0` and `net11.0` assemblies. The console sample connects to `http://127.0.0.1:9308`, creates and drops a temporary `sdk_movies` table, and exercises both search entries.

`samples/ManticoreSearch.Net.WebApi.Sample` is a minimal ASP.NET Core Web API using `AddManticore` + injected `IManticoreClient`. It bootstraps `webapi_movies` idempotently and exposes `GET /health`, `GET /movies/{id}`, `GET /search?q=&limit=&year=`, `POST /movies`, `PATCH /movies/{id}`, and `DELETE /movies/{id}`. `dotnet run` listens on `http://127.0.0.1:5188`; `ManticoreSearch.Net.WebApi.Sample.http` in the same folder has ready-to-send requests for every endpoint (Visual Studio / VS Code REST Client / JetBrains HTTP Client).

## License

MIT — see [LICENSE](LICENSE).
