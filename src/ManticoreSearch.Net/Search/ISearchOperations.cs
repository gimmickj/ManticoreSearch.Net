using System.Text.Json;
using Manticore.Models;

namespace Manticore.Search;

/// <summary>Full-text, vector, hybrid and filtered search over the Manticore JSON / SQL APIs.</summary>
public interface ISearchOperations
{
    /// <summary>Flat <c>/search</c> query: query text + a single declarative parameter object.</summary>
    Task<ManticoreResultSet<T>> SearchAsync<T>(string table, string query,
        ManticoreSearchQuery? options = null, CancellationToken ct = default);

    /// <summary>Returns the raw JSON response from <c>/search</c>.</summary>
    Task<JsonDocument> SearchRawAsync(string table, string query,
        ManticoreSearchQuery? options = null, CancellationToken ct = default);

    /// <summary>
    /// Flat <c>/sql</c> query: <paramref name="query"/> is wrapped in <c>MATCH('...')</c> and
    /// <see cref="ManticoreSqlQuery.Filter"/> is passed verbatim as official Manticore SQL.
    /// </summary>
    Task<ManticoreResultSet<T>> SearchAsync<T>(string table, string query,
        ManticoreSqlQuery sqlQuery, CancellationToken ct = default);
}
