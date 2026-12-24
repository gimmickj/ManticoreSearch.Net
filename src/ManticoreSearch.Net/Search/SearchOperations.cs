using System.Text;
using System.Text.Json;
using Manticore.Models;
using Manticore.Sql;

namespace Manticore.Search;

public sealed class SearchOperations : ISearchOperations
{
    internal IManticoreTransport Transport { get; }
    internal SearchOperations(IManticoreTransport transport) => Transport = transport;

    public async Task<ManticoreResultSet<T>> SearchAsync<T>(string table, string? query,
        ManticoreSearchQuery? options = null, CancellationToken ct = default)
    {
        using var doc = await SearchRawAsync(table, query, options, ct);
        return ManticoreResultSet<T>.Parse(doc.RootElement, ManticoreClient.JsonOptions);
    }

    public Task<ManticoreResultSet<T>> SearchAsync<T>(string table, ManticoreSearchQuery options,
        CancellationToken ct = default)
        => SearchAsync<T>(table, null, options, ct);

    public Task<JsonDocument> SearchRawAsync(string table, string? query,
        ManticoreSearchQuery? options = null, CancellationToken ct = default)
        => Transport.SendAsync(HttpMethod.Post, "/search",
            QueryCompiler.BuildBody(table, query, options), ct: ct);

    public Task<JsonDocument> SearchRawAsync(string table, ManticoreSearchQuery options,
        CancellationToken ct = default)
        => SearchRawAsync(table, null, options, ct);

    public async Task<ManticoreResultSet<T>> SearchAsync<T>(string table, string query,
        ManticoreSqlQuery sqlQuery, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sqlQuery);
        using var doc = await Transport.SendAsync(HttpMethod.Post, "/sql",
            BuildSql(table, query, sqlQuery), plainText: true, ct: ct);
        return ManticoreResultSet<T>.Parse(doc.RootElement, ManticoreClient.JsonOptions,
            sqlQuery.Highlight ? sqlQuery.HighlightAlias : null);
    }

    private static string BuildSql(string table, string query, ManticoreSqlQuery opts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var sb = new StringBuilder("SELECT ").Append(opts.Select);
        if (opts.Highlight)
            sb.Append(", HIGHLIGHT() AS ").Append(SqlIdentifier.Escape(opts.HighlightAlias));
        sb.Append(" FROM ").Append(SqlIdentifier.Escape(table));

        var conditions = new List<string>();
        if (!string.IsNullOrWhiteSpace(query))
            conditions.Add($"MATCH({SqlLiteral.Format(query)})");
        if (!string.IsNullOrWhiteSpace(opts.Filter))
            conditions.Add(opts.Filter);
        if (conditions.Count > 0)
            sb.Append(" WHERE ").Append(string.Join(" AND ", conditions));

        if (!string.IsNullOrWhiteSpace(opts.Sort)) sb.Append(" ORDER BY ").Append(opts.Sort);
        if (opts.Limit.HasValue || opts.Offset.HasValue)
            sb.Append(" LIMIT ").Append(opts.Offset ?? 0).Append(',').Append(opts.Limit ?? 1_000_000);
        if (opts.MaxMatches.HasValue) sb.Append(" OPTION max_matches = ").Append(opts.MaxMatches.Value);
        if (!string.IsNullOrWhiteSpace(opts.Extra)) sb.Append(' ').Append(opts.Extra);
        return sb.ToString();
    }
}
