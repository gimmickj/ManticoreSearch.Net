# Manticore.Client

[English](README.md) | **简体中文**

**一个精简、强类型的 Manticore Search .NET 客户端——不发明私有查询语法。**

完整英文文档请见 [README.md](README.md)。

## 简介

`Manticore.Client` 直接对接 Manticore 的 HTTP JSON 接口（`9308`）与原生 `/sql` 接口，提供两条声明式搜索入口，与官方文档一对一对齐：

- **SQL 风格**：字符串 `Filter` / `Sort` 原样交给 Manticore 服务端解析，不带客户端 DSL 解析器
- **JSON 风格**：结构化 `/search`，支持高亮、Knn、Hybrid、Rrf、Aggs、Join 等全部高级能力

不做表达式树翻译、不做多节点池与重试、不强制依赖注入、不拆分独立的 Models 程序集。

## 要求

- .NET 10.0 / 11.0（`net10.0;net11.0`）
- Manticore Search 开启 9308 HTTP 接口（已在 `32.1.3` 实测）
- 不依赖 9306 MySQL 协议，也不需要 `MySqlConnector` 或 ORM

## 安装

```bash
dotnet add package Manticore.Client --prerelease
```

或本地引用项目：

```bash
dotnet add reference path/to/src/Manticore.Client/Manticore.Client.csproj
```

## 快速上手

先启动 Manticore：

```bash
docker run --rm --name manticore -p 9306:9306 -p 9308:9308 manticoresearch/manticore:32.1.3
```

然后直接 new 客户端使用（无需 DI）：

```csharp
using System.Text.Json.Serialization;
using Manticore;
using Manticore.Search;

await using var client = new ManticoreClient("http://127.0.0.1:9308");

var movies = client.GetTable<Movie>("sdk_movies");
await movies.DropAsync();
await movies.CreateAsync();
await movies.AddRangeAsync([
    new Movie(1, "Interstellar space team", 2014, 8.5),
    new Movie(2, "Inception", 2010, 8.8),
    new Movie(3, "Alien", 1979, 8.4)
]);

// 入口一：SQL 风格（Filter / Sort 是官方 SQL 片段，服务端解析）
var sqlResult = await movies.SearchAsync("space team", new ManticoreSqlQuery
{
    Filter    = "_year >= 2000 AND rating >= 7.0",
    Sort      = "_year DESC",
    Limit     = 10,
    Highlight = true
});

// 入口二：JSON 风格（/search 的结构化参数，支持按字段高亮）
var result = await movies.SearchAsync("space team", new ManticoreSearchQuery
{
    Sort      = ["_year:desc"],
    Limit     = 10,
    Highlight = ["title"]
});

foreach (var hit in result.Hits)
    Console.WriteLine($"{hit.Id} {hit.Source.Title} ({hit.Source.Year})");

await movies.DropAsync();

public sealed record Movie(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("_year")] int Year,
    [property: JsonPropertyName("rating")] double Rating);
```

两条入口都返回 `ManticoreResultSet<T>`；高级检索能力（Knn / Hybrid / Rrf / Aggs / Join / `RawQuery`）走 `ManticoreSearchQuery`。

如需可选依赖注入：

```csharp
services.AddManticore("http://127.0.0.1:9308");
```

## 目录结构

```text
src/
  Manticore.Client/          # 类库（net10.0;net11.0，NuGet 包）
  Manticore.Client.Sample/   # 可直接运行的示例
test/
  Manticore.Client.Tests/    # 单元测试
Directory.Build.props        # 公共版本与打包元数据
Directory.Packages.props     # 中央包版本管理
```

## 构建与测试

```bash
dotnet build Manticore.Client.slnx
dotnet test Manticore.Client.slnx
dotnet run --project src/Manticore.Client.Sample
dotnet pack src/Manticore.Client/Manticore.Client.csproj -c Release
```

打包会同时生成包含 `net10.0` 与 `net11.0` 程序集的 `.nupkg` 和 `.snupkg`；当前版本定义在 `Directory.Build.props` 中，为 `1.0.0-preview.1`。

## 更多

- [完整英文文档（API 清单、特性表、设计取舍）](README.md)
- [MIT License](LICENSE)
