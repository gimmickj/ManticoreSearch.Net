using System.Text.Json;
using Manticore.Sql;

namespace Manticore.Utility;

public sealed class UtilityOperations : IUtilityOperations
{
    internal IManticoreTransport Transport { get; }
    internal UtilityOperations(IManticoreTransport transport) => Transport = transport;

    public Task<JsonDocument> SuggestAsync(string table, string query,
        IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default)
        => CallAsync("CALL SUGGEST", table, query, options, ct);

    public Task<JsonDocument> QSuggestAsync(string table, string query,
        IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default)
        => CallAsync("CALL QSUGGEST", table, query, options, ct);

    public Task<JsonDocument> KeywordsAsync(string table, string query,
        IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default)
        => CallAsync("CALL KEYWORDS", table, query, options, ct);

    private Task<JsonDocument> CallAsync(string proc, string table, string query,
        IReadOnlyDictionary<string, object>? options, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var binds = new List<string> { SqlLiteral.Format(query), SqlLiteral.Format(table) };
        if (options is not null)
            foreach (var (name, value) in options)
                binds.Add($"{SqlLiteral.Format(value)} AS {name}");
        return Transport.SendAsync(HttpMethod.Post, "/sql?mode=raw",
            $"{proc}({string.Join(",", binds)})", plainText: true, ct: ct);
    }

    public Task<JsonDocument> AutocompleteAsync(object body, CancellationToken ct = default)
        => Transport.SendAsync(HttpMethod.Post, "/autocomplete", body, ct: ct);

    public Task<JsonDocument> ExplainQueryAsync(string table, string query, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return Transport.SendAsync(HttpMethod.Post, "/sql?mode=raw",
            $"EXPLAIN QUERY {SqlIdentifier.Escape(table)} {SqlLiteral.Format(query)}",
            plainText: true, ct: ct);
    }

    public Task<JsonDocument> TokenAsync(object body, CancellationToken ct = default)
        => Transport.SendAsync(HttpMethod.Post, "/token", body, ct: ct);
}
