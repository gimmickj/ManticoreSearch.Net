using System.Text.Json;
using System.Text.Json.Serialization;
using Manticore;
using Manticore.Search;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddManticore(new ManticoreOptions
{
    Url = "http://127.0.0.1:9308",
    ApiKey = "admin:LocalTest#2026"
});

var app = builder.Build();

const string Table = "webapi_movies";
Movie[] seed =
[
    new Movie(1, "Interstellar space team", 2014, 8.5),
    new Movie(2, "Inception", 2010, 8.8),
    new Movie(3, "Alien", 1979, 8.4),
    new Movie(4, "Star Trek: Nemesis", 2002, 6.4)
];

// Idempotent bootstrap: CREATE TABLE IF NOT EXISTS + replace seed rows.
await using (var scope = app.Services.CreateAsyncScope())
{
    var table = scope.ServiceProvider.GetRequiredService<IManticoreClient>().GetTable<Movie>(Table);
    await table.CreateAsync();
    await table.ReplaceRangeAsync(seed);
}

app.MapGet("/health", async (IManticoreClient client) =>
    Results.Ok(new { ok = await client.HealthCheckAsync() }));

app.MapGet("/movies/{id:long}", async (IManticoreClient client, long id) =>
{
    var movie = await client.Documents.GetByIdAsync<Movie>(Table, id);
    // Manticore returns the document id in hit.Id, not in _source.
    return movie is null ? Results.NotFound() : Results.Ok(movie with { Id = id });
});

app.MapGet("/search", async (IManticoreClient client, string? q, int limit = 10, int? year = null) =>
{
    var result = await client.GetTable<Movie>(Table).SearchAsync(q ?? "", new ManticoreSqlQuery
    {
        Filter = year is null ? null : $"_year >= {year.Value}",
        Sort = "_year DESC",
        Limit = Math.Clamp(limit, 1, 100),
        Highlight = true
    });
    return Results.Ok(new
    {
        result.Total,
        result.Took,
        Hits = result.Hits.Select(h => new { h.Id, h.Score, Source = h.Source with { Id = h.Id }, h.Highlight })
    });
});

app.MapPost("/movies", async (IManticoreClient client, CreateMovieRequest request) =>
{
    var id = await client.Documents.AddAsync(Table,
        new Movie(0, request.Title, request.Year, request.Rating));
    return Results.Created($"/movies/{id}", new Movie(id, request.Title, request.Year, request.Rating));
});

app.MapPatch("/movies/{id:long}", async (IManticoreClient client, long id, JsonElement patch) =>
{
    var updated = await client.Documents.UpdateAsync(Table, id, patch);
    return updated ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/movies/{id:long}", async (IManticoreClient client, long id) =>
{
    var deleted = await client.Documents.DeleteAsync(Table, id);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.Run();

sealed record CreateMovieRequest(
    string Title,
    [property: JsonPropertyName("_year")] int Year,
    double Rating);
