using Manticore;
using Manticore.Search;

// Local demo defaults; override with MANTICORE_URL / MANTICORE_API_KEY when needed.
// "user:password" sends HTTP Basic; any other value sends Authorization: Bearer <token>.
var url = Environment.GetEnvironmentVariable("MANTICORE_URL") ?? "http://127.0.0.1:9308";
var apiKey = Environment.GetEnvironmentVariable("MANTICORE_API_KEY") ?? "admin:LocalTest#2026";

await using var client = new ManticoreClient(new ManticoreOptions
{
    Url    = url,
    ApiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey
});


Console.WriteLine($"Health => {await client.HealthCheckAsync()} / Version => {await client.Admin.GetVersionAsync()}");

var movies = client.GetTable<Movie>("sdk_movies");

await movies.DropAsync();

await movies.CreateAsync();

await movies.AddRangeAsync([
    new Movie(1, "Interstellar space team", 2014, 8.5),
    new Movie(2, "Inception", 2010, 8.8),
    new Movie(3, "Alien", 1979, 8.4),
    new Movie(4, "Star Trek: Nemesis", 2002, 6.4)
]);
await movies.AddAsync(new Movie(5, "Gravity", 2013, 7.7));

// Meilisearch / Typesense style — string Filter via official Manticore SQL (no SDK-private DSL).
var sqlResult = await movies.SearchAsync("space team", new ManticoreSqlQuery
{
    Filter    = "_year >= 2000 AND rating >= 7.0",
    Sort      = "_year DESC",
    Limit     = 10,
    Highlight = true
});

Console.WriteLine($"SQL search => Total={sqlResult.Total} Took={sqlResult.Took}ms");
foreach (var hit in sqlResult.Hits)
    Console.WriteLine($"  #{hit.Id} score={hit.Score} {hit.Source.Title} ({hit.Source.Year}) hl={string.Join("|", hit.Highlight?[ManticoreSqlQuery.DefaultHighlightAlias] ?? [])}");

// Structured /search — query text + flat parameter object (highlight / knn / aggs / ...).
var result = await movies.SearchAsync("space team", new ManticoreSearchQuery
{
    Sort      = ["_year:desc"],
    Limit     = 10,
    Highlight = ["title"]
});

Console.WriteLine($"JSON search => Total={result.Total} Took={result.Took}ms");

foreach (var hit in result.Hits)
    Console.WriteLine($"  #{hit.Id} score={hit.Score} {hit.Source.Title} ({hit.Source.Year}) hl={string.Join("|", hit.Highlight?["title"] ?? [])}");

var byId = await client.Documents.GetByIdAsync<Movie>("sdk_movies", 2);

Console.WriteLine($"GetById(2) => {byId?.Title}");

await movies.UpdateAsync(2, new { _year = 2011 });

Console.WriteLine($"After update => {(await movies.GetByIdAsync(2))?.Year}");

using (var sql = await client.SqlRawAsync("SELECT COUNT(*) AS n FROM sdk_movies"))
    Console.WriteLine($"SQL COUNT => {sql.RootElement}");

using (var schema = await client.Admin.DescribeAsync("sdk_movies"))
    Console.WriteLine($"Describe => {schema.RootElement[0].GetProperty("data").GetArrayLength()} columns");

await movies.DeleteAsync(5);

Console.WriteLine($"After delete => {(await movies.GetByIdAsync(5))?.Title ?? "(gone)"}");

await movies.DropAsync();

Console.WriteLine("DONE");
