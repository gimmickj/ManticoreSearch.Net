# ManticoreSearch.Net

[English](README.md) | [简体中文](README.zh-CN.md)

**一个精简、强类型的 [Manticore Search](https://manticoresearch.com/) .NET 客户端——不发明私有查询语法。**

[![NuGet](https://img.shields.io/nuget/vpre/ManticoreSearch.Net?style=flat-square&logo=nuget&color=004880)](https://www.nuget.org/packages/ManticoreSearch.Net)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512bd4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)

`ManticoreSearch.Net` 直接对接 Manticore 的 HTTP JSON 接口（`9308`）与原生 `/sql` 接口。它提供两条扁平、声明式的搜索入口，与 Manticore 自身 API 一对一对齐：字符串条件走官方 SQL，高级 JSON 能力走 `/search`。没有表达式树翻译、没有客户端过滤器解析器、没有隐藏的重试池。

---

## 目录

- [特性](#特性)
- [环境要求](#环境要求)
- [安装](#安装)
- [快速开始](#快速开始)
- [客户端配置](#客户端配置)
  - [纯客户端（无需 DI）](#纯客户端无需-di)
  - [可选依赖注入](#可选依赖注入)
  - [认证](#认证)
- [搜索](#搜索)
  - [SQL 风格搜索（字符串 Filter）](#sql-风格搜索字符串-filter)
  - [JSON 风格搜索（完整 /search 能力）](#json-风格搜索完整-search-能力)
  - [结果](#结果)
- [文档](#文档)
  - [复制集群](#复制集群)
  - [模型映射](#模型映射)
- [表与服务器管理](#表与服务器管理)
- [逃生舱与错误处理](#逃生舱与错误处理)
- [设计取舍](#设计取舍)
- [构建与测试](#构建与测试)
- [许可证](#许可证)

## 特性

| 领域 | 覆盖范围 |
|---|---|
| **搜索（SQL）** | `SearchAsync(query, ManticoreSqlQuery)` — 字符串 `Filter`、`Sort`、`Limit`、`Offset`、`Highlight`、`Select`、`MaxMatches`、`Extra`，编译为官方 Manticore SQL |
| **搜索（JSON）** | `SearchAsync(query, ManticoreSearchQuery)` 或 `SearchAsync(ManticoreSearchQuery)` — `query_string`、`RawQuery`、`sort`、`highlight`、`knn`、`rrf`、`hybrid`、`chat`、`join`、`aggs`、`script_fields`、`expressions`、`_source`、`profile` |
| **文档** | `Add`、`Replace`、`Update`、`PartialReplace`、`Delete`、`GetById`、`GetByIds`、`UpdateByQuery`、`DeleteByIds`、`DeleteByQuery`、`AddRange`、`ReplaceRange`、`StreamBulk`；写操作支持可选 `cluster`（复制集群） |
| **表** | `CreateTableAsync<T>`（按模型推断列）、`Describe`、`Status`、`Settings`、`AlterAddColumn`、`AlterDropColumn`、`Optimize`、`FlushRamChunk`、`FlushRtTable`、`Truncate`、`Import`、`Drop` |
| **服务器** | `Admin`、`Nodes`、`Cluster`、`Pq`、`Utility` 门面，对齐官方 PHP SDK |
| **传输** | HTTP/2、gzip/deflate 解压、`Retry-After`、结构化异常、识别「HTTP 200 但 body 带 `"error"`」 |
| **使用方式** | 直接 `new ManticoreClient(url)`，或可选的 `services.AddManticore(...)` |

## 环境要求

- .NET 10.0 / 11.0（`net10.0;net11.0`），启用可空引用类型
- Manticore Search 在 `9308` 端口开启 HTTP JSON 接口（已在 `32.1.3` 实测）
- 不依赖 MySQL 协议（`9306`）、`MySqlConnector` 或任何 ORM

## 安装

```bash
dotnet add package ManticoreSearch.Net --prerelease
```

或直接引用项目：

```bash
dotnet add reference path/to/src/ManticoreSearch.Net/ManticoreSearch.Net.csproj
```

包版本与元数据集中在 `Directory.Build.props`（当前为 `1.0.0-preview.1`），依赖包版本由 `Directory.Packages.props` 统一管理。

## 快速开始

先在本地启动 Manticore：

```bash
docker run --rm --name manticore -p 9306:9306 -p 9308:9308 manticoresearch/manticore:32.1.3
```

完整可运行程序（同样位于 `ManticoreSearch.Net.Sample`）：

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

// 1. 字符串条件走 Manticore 原生 SQL —— 客户端零解析
var sqlHits = await movies.SearchAsync("space team", new ManticoreSqlQuery
{
    Filter    = "_year >= 2000 AND rating >= 7.0",
    Sort      = "_year DESC",
    Limit     = 10,
    Highlight = true
});

// 2. 结构化 /search JSON，用于按字段高亮、KNN、聚合、Join 等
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

## 客户端配置

### 纯客户端（无需 DI）

```csharp
await using var client = new ManticoreClient("http://127.0.0.1:9308");

// 或使用配置对象：
await using var configured = new ManticoreClient(new ManticoreOptions
{
    Url                  = "http://127.0.0.1:9308",
    ApiKey               = "user:password",   // 含 ':' 时用 Basic 认证，否则用 Bearer
    Timeout              = TimeSpan.FromSeconds(30),
    UseCompression       = true,
    DefaultRequestHeaders = new Dictionary<string, string> { ["X-Tenant"] = "demo" }
});
```

`ManticoreOptions` 只有一个 `Url`（默认 `http://127.0.0.1:9308`），外加可选的 `ApiKey`、`Timeout`、`UseCompression`、`DefaultRequestHeaders`。没有节点数组，也没有故障转移池。

### 可选依赖注入

```csharp
services.AddManticore();                                    // 默认 http://127.0.0.1:9308
services.AddManticore(opt =>
{
    opt.Url = "http://127.0.0.1:9308";
    opt.ApiKey = "admin:LocalTest#2026";
}, http => http.Timeout = TimeSpan.FromSeconds(10));

// 之后注入 IManticoreClient（也可注入 ManticoreClient）
public sealed class SearchService(IManticoreClient client)
{
    public Task<ManticoreResultSet<Movie>> FindAsync(string text)
        => client.GetTable<Movie>("movies").SearchAsync(text, new ManticoreSqlQuery { Limit = 20 });
}
```

`AddManticore` 返回 `IHttpClientBuilder`，因此 `Microsoft.Extensions.Http.Resilience` 的重试/熔断策略可直接挂进 HTTP 管道（仅 DI 路径生效；`new ManticoreClient(url)` 自己创建 `HttpClient`）：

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

重试依据 HTTP 状态码（如 503/504）触发；HTTP 200 但 JSON body 含 `error` 的响应不会重试。如果直接使用 `IHttpClientFactory`，也可以把自建的 `HttpClient` 传给 `new ManticoreClient(httpClient, options)`。

### 认证

Manticore 的 HTTP API 默认不启用认证（`auth = 0`）。开启 `auth = 1` 后，把 `ManticoreOptions.ApiKey` 设为 `"user:password"`（HTTP Basic）或 `POST /token` 签发的 Bearer token。两个 Sample 都直接写死了本地已开启认证的实例（`http://127.0.0.1:9308`、`admin:LocalTest#2026`，需要建表/DDL 权限账号）；连自己的服务时改 `samples/ManticoreSearch.Net.Sample/Program.cs` 或 `samples/ManticoreSearch.Net.WebApi.Sample/Program.cs` 里的 `Url` 与 `ApiKey`：

```csharp
await using var client = new ManticoreClient(new ManticoreOptions
{
    Url    = "https://search.example.com:9443",
    ApiKey = "admin:strong-password" // 含 ":" 发 HTTP Basic，否则发 Bearer
});
```

## 搜索

`ISearchOperations` 与 `IManticoreTable<T>` 提供两个 `SearchAsync` 重载，均返回 `ManticoreResultSet<T>`。

### SQL 风格搜索（字符串 Filter）

想要 Meilisearch / Typesense 那种扁平参数和字符串条件时，用 `ManticoreSqlQuery`。查询词会（经过正确转义后）变成 `MATCH('...')`，`Filter` 则**原样透传**为 Manticore SQL，即官方文档里的语法。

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

生成的 SQL：

```sql
SELECT *, HIGHLIGHT() AS `_highlight` FROM `sdk_movies`
WHERE MATCH('space team') AND _year >= 2000 AND rating >= 7.0
ORDER BY _year DESC LIMIT 0,10
```

| 属性 | 含义 |
|---|---|
| `Filter` | 官方 SQL `WHERE` 片段（不含 `WHERE` 关键字），用 `AND` 与 `MATCH(...)` 连接 |
| `Select` | 投影子句，默认 `*` |
| `Sort` | `ORDER BY` 子句（不含关键字），例如 `"_year DESC"` |
| `Limit` / `Offset` | `LIMIT offset,limit` |
| `MaxMatches` | `OPTION max_matches = N` |
| `Highlight` | 添加 `HIGHLIGHT() AS _highlight`；该列会从 `_source` 移除，并暴露为 `hit.Highlight["_highlight"]` |
| `HighlightAlias` | 覆盖别名（默认 `ManticoreSqlQuery.DefaultHighlightAlias` = `"_highlight"`） |
| `Extra` | 原样追加的 SQL 后缀，例如 `"OPTION ranker = bm25"` |

> **注意：** `HIGHLIGHT()` 会把所有命中的 text 字段合并为一个字符串，并使用 Manticore 默认的 `<b>` 标签；它不是按字段区分的高亮字典。如需按字段高亮或自定义标签，请使用下面的 `ManticoreSearchQuery`。

### JSON 风格搜索（完整 /search 能力）

需要完整的 Manticore `/search` JSON API 时，用 `ManticoreSearchQuery`，请求体与服务端结构 1:1 对齐。想搜文本时把查询词作为第一个参数传入；当查询来自参数对象上的 `RawQuery`、`Hybrid`、`Chat`、`Knn` 或 `Query` 时，用单参数重载 `SearchAsync(ManticoreSearchQuery)`，不再需要传 `""` 占位。

```csharp
var result = await movies.SearchAsync("space team", new ManticoreSearchQuery
{
    Sort      = ["_year:desc"],
    Limit     = 10,
    Highlight = ["title"],
    HighlightSettings = new { pre_tags = "<em>", post_tags = "</em>" }
});

// 等价写法：查询词放在参数对象里
var same = await movies.SearchAsync(new ManticoreSearchQuery("space team")
{
    Sort  = ["_year:desc"],
    Limit = 10
});

// 用官方原始 JSON query 节点做条件过滤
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

`Sort` 接受 `"field"`、`"field:asc|desc"` 和 `"field:desc:mode"`（例如 `"_year:desc:id"`）。`HighlightSettings` 可将任意高亮选项（`pre_tags`、`post_tags` 等）合并进 `highlight` 对象。

高级能力由 `SearchParts` 中的辅助类型提供：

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

// Hybrid、Chat 及其他 JSON 节点（无需单独的查询词参数）
var hybrid = await movies.SearchAsync(new ManticoreSearchQuery
{
    Hybrid = new HybridQuery("vector text", "embedding")
});

var chat = await movies.SearchAsync(new ManticoreSearchQuery
{
    Chat = new ChatQuery("summarize", "docs", "my-model")
});
```

`QueryCompiler` 会校验 Manticore 的组合规则，对非法的请求体（例如多个 KNN 分支未开启 RRF、`Chat` 与 `Hybrid`/KNN/query 组合、`Hybrid` 与 KNN 组合）抛出 `InvalidOperationException`。`RawQuery` 覆盖 `Query`，并原样作为 `query` 节点透传。`SearchRawAsync` 返回 `/search` 的原始 `JsonDocument`。

### 结果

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

如果调用方手里已经有 JSON 响应，可直接调用公开的 `ManticoreResultSet<T>.Parse(JsonElement root)` 或 `Parse(JsonElement root, JsonSerializerOptions jsonOptions)`。

## 文档

```csharp
// 插入 / 替换；id = 0 时由 Manticore 分配 id（或从模型的 "id" 字段读取）
long id = await movies.AddAsync(new Movie(1, "Interstellar", 2014, 8.5));
await movies.ReplaceAsync(new Movie(1, "Interstellar", 2014, 8.6));

// 批量与流式 bulk
await movies.AddRangeAsync(movieList);
await movies.StreamBulkAsync(movieStream, batchSize: 100);

// 局部更新以及按查询更新 / 删除
await movies.UpdateAsync(1, new { rating = 9.0 });
await movies.PartialReplaceAsync(1, new { title = "Interstellar (2014)" });
long updated = await movies.UpdateByQueryAsync(
    new { range = new Dictionary<string, object> { ["_year"] = new { lt = 2000 } } },
    new { rating = 0 });
long deleted = await movies.DeleteByIdsAsync([1, 2]);

var one  = await movies.GetByIdAsync(1);
var many = await movies.GetByIdsAsync([1, 2]);
```

所有文档操作在 `client.Documents` 上同样可用，只需显式传入 `table` 参数。

### 复制集群

写入复制表时，Manticore 要求 JSON 请求体同时带 `cluster` 与 `table`。可在表门面上一次性绑定（与官方 PHP SDK 的 `$table->setCluster(...)` 一致）：

```csharp
var movies = client.GetTable<Movie>("sdk_movies", "testcluster");
await movies.AddAsync(new Movie(1, "Interstellar", 2014, 8.5)); // { "table": "sdk_movies", "cluster": "testcluster", ... }
await movies.UpdateAsync(1, new { rating = 9.0 });
await movies.DeleteAsync(1);
```

也可以在 `client.Documents` 上显式传 `cluster`；`AddRangeAsync`、`ReplaceRangeAsync` 和 `StreamBulkAsync` 会给每一行 NDJSON 都加上该字段。表门面上的 `AddRangeAsync` 同样可用于复制表：

```csharp
await client.Documents.AddAsync("sdk_movies", new Movie(1, "Interstellar", 2014, 8.5),
    cluster: "testcluster");
```

读操作（`SearchAsync`、`GetByIdAsync`、`GetByIdsAsync`）与 `client.Cluster.*` 不需要 `cluster`。与官方 PHP SDK 一致，有两个写操作刻意未支持复制表：`PartialReplaceAsync`（`/{table}/_update/{id}`）不提供 `cluster` 参数，请改用 `UpdateAsync`（修改全文 field 可用 `GetByIdAsync` + `ReplaceAsync`）；对带集群的表门面调用 `StreamBulkAsync` 会抛出 `NotSupportedException`（indexer-assisted bulk 限制），请改用 `AddRangeAsync`。Manticore 32 的 Buddy 插件实际接受路径前缀写法（`POST /{cluster}:{table}/_update/{id}`），但为与官方 PHP SDK 保持一致，本 SDK 未做封装；确有需要可用 `client.RawAsync` 直接调用。

SDK 只指向单个 `ManticoreOptions.Url`，不做节点池与故障转移：高可用需在 HTTP 端口前挂负载均衡或 VIP。开启认证时，所有节点必须使用字节级一致的 `auth.json`，否则某节点签发的 Bearer token 在其它节点会被拒绝。

### 模型映射

`CreateTableAsync<T>` 会推断出 `id bigint`，并为每个可读属性生成一列（除非标了 `[JsonIgnore]`）。列名解析顺序：`[ManticoreColumn(Name = "...")]` → `[JsonPropertyName("...")]` → camelCase。注意文档序列化只认 `[JsonPropertyName]` / camelCase，因此 `ManticoreColumn.Name` 应与 JSON 属性名保持一致，避免列不匹配。列类型解析：`[ManticoreColumn("...")]` 覆盖推断出的类型。

| CLR 类型 | 推断的列类型 |
|---|---|
| `string` | `text` |
| `bool` | `bool` |
| `float`、`double`、`decimal` | `float` |
| `DateTime`、`DateTimeOffset` | `timestamp` |
| 其他基元类型、枚举 | `integer` |
| 其余类型 | `json` |

```csharp
public sealed record Article(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("body_text")]
    [property: ManticoreColumn("string")] string Body);
```

## 表与服务器管理

`ITablesOperations`（`client.Tables`，同时也挂在 `client.Admin` 和 `IManticoreTable<T>` 上）：

`DescribeAsync`、`StatusAsync`、`SettingsAsync`、`AlterAddColumnAsync`、`AlterDropColumnAsync`、`OptimizeAsync`、`FlushRamChunkAsync`、`FlushRtTableAsync`、`TruncateAsync`、`ImportAsync`、`DropAsync`。

`IAdminOperations` 另外提供 `CreateTableAsync<T>`、`ShowTablesAsync` 和 `GetVersionAsync`。

服务器级门面对齐官方 PHP SDK：

- `client.Nodes` — `StatusAsync`、`TablesAsync`、`VariablesAsync`、`ThreadsAsync`、`PluginsAsync`、`AgentStatusAsync`、`DebugAsync`、`SetAsync`、`CreateFunctionAsync`、`CreatePluginAsync`、`ReloadTablesAsync`、`FlushLogsAsync` 等
- `client.Cluster` — `CreateAsync`、`DeleteAsync`、`JoinAsync`、`AddTableAsync`、`DropTableAsync`、`UpdateNodesAsync`、`SetGlobalAsync`
- `client.Pq` — `DocAsync`、`SearchAsync`、`DeleteByQueryAsync`
- `client.Utility` — `SuggestAsync`、`QSuggestAsync`、`KeywordsAsync`、`AutocompleteAsync`、`ExplainQueryAsync`、`TokenAsync`

返回 `JsonDocument` 的操作直接给出 Manticore 原始响应，不做有损包装。

## 逃生舱与错误处理

```csharp
// 通过 /sql?mode=raw 执行原始 SQL（columns/data/error/warning 格式）
using var rows = await client.SqlRawAsync("SELECT COUNT(*) AS n FROM sdk_movies");

// 门面未覆盖的任意 HTTP JSON 接口
using var custom = await client.RawAsync(HttpMethod.Post, "/autocomplete", new { table = "movies", query = "spa" });

// 健康检查（SELECT 1）
bool healthy = await client.HealthCheckAsync();
```

错误按 HTTP 状态码映射为 `ManticoreException`（命名空间 `Manticore.Client`）的子类；Manticore 返回「HTTP 200 但 payload 带 `"error"`」的情况也会被识别，并抛出 `ManticoreBadRequestException`。

| 异常 | 触发条件 |
|---|---|
| `ManticoreBadRequestException` | 400 / 422，或 200 响应体中的查询错误 |
| `ManticoreNotFoundException` | 404 |
| `ManticoreTimeoutException` | 408 / 504 |
| `ManticoreTooManyRequestsException` | 429（`RetryAfter` 从响应头读取） |
| `ManticoreServerException` | 5xx |
| `ManticoreException` | 其他 HTTP 失败 |

基异常暴露 `StatusCode`、`Error`（原始 JSON `error` 字段）、`RetryAfter` 和 `IsTransient`。异常消息原样来自 Manticore，SDK 不自行编造默认文案。

## 设计取舍

- **两条入口，两个官方端点。** 字符串条件从不在客户端解析：交给 `/sql`，由 Manticore 自己的 SQL 解析器处理；高级 JSON 能力走 `/search`，使用结构化参数或 `RawQuery`。
- **不做表达式树。** 刻意不提供 `Filter(x => x.Year >= 2000)`；映射到 Manticore 的 JSON 查询树只会增加复杂度，不会带来清晰度。
- **纯客户端优先，DI 可选。** `new ManticoreClient(url)` 不需要服务容器；`AddManticore` 只是便利层，而非必需。

## 构建与测试

```bash
dotnet build ManticoreSearch.Net.slnx
dotnet test ManticoreSearch.Net.slnx
dotnet run --project samples/ManticoreSearch.Net.Sample
dotnet run --project samples/ManticoreSearch.Net.WebApi.Sample
dotnet pack src/ManticoreSearch.Net/ManticoreSearch.Net.csproj -c Release
```

`dotnet pack` 会生成包含 `net10.0` 与 `net11.0` 程序集的 `ManticoreSearch.Net.1.0.0-preview.5.nupkg` 和 `.snupkg`。控制台 Sample 连接 `http://127.0.0.1:9308`，创建并删除临时表 `sdk_movies`，并演示两条搜索入口。

`samples/ManticoreSearch.Net.WebApi.Sample` 是最小 ASP.NET Core Web API，使用 `AddManticore` 并注入 `IManticoreClient`。启动时幂等初始化 `webapi_movies` 表，提供 `GET /health`、`GET /movies/{id}`、`GET /search?q=&limit=&year=`、`POST /movies`、`PATCH /movies/{id}` 与 `DELETE /movies/{id}`。`dotnet run` 默认监听 `http://127.0.0.1:5188`；同目录的 `ManticoreSearch.Net.WebApi.Sample.http` 已备好所有端点的可直接发送请求（Visual Studio / VS Code REST Client / JetBrains HTTP Client）。

## 许可证

MIT — 见 [LICENSE](LICENSE)。
