using Manticore.Models;

namespace Manticore.Documents;

/// <summary>
/// Document CRUD, replace and bulk feed operations over the Manticore HTTP JSON API.
/// Pass <c>cluster</c> on write methods when the table belongs to a replication cluster.
/// </summary>
public interface IDocumentOperations
{
    Task<long> AddAsync<T>(string table, T document, long id = 0,
        string? cluster = null, CancellationToken ct = default);

    Task<long> AddRangeAsync<T>(string table, IEnumerable<T> documents,
        string? cluster = null, CancellationToken ct = default);

    /// <summary>Streams documents to <c>/bulk</c> in bounded batches.</summary>
    Task<long> StreamBulkAsync<T>(string table, IAsyncEnumerable<T> documents,
        int batchSize = 100, string? cluster = null, CancellationToken ct = default);

    Task<long> ReplaceAsync<T>(string table, T document, long id = 0,
        string? cluster = null, CancellationToken ct = default);

    Task<long> ReplaceRangeAsync<T>(string table, IEnumerable<T> documents,
        string? cluster = null, CancellationToken ct = default);

    /// <summary>
    /// Partial replace via <c>/{table}/_update/{id}</c>. This endpoint does not accept a
    /// <c>cluster</c> field and cannot be used with replicated tables.
    /// </summary>
    Task<bool> PartialReplaceAsync(string table, long id, object fields, CancellationToken ct = default);

    Task<bool> UpdateAsync(string table, long id, object fields,
        string? cluster = null, CancellationToken ct = default);

    /// <summary>Update documents matching <paramref name="query"/>; returns the number updated.</summary>
    Task<long> UpdateByQueryAsync(string table, object query, object fields,
        string? cluster = null, CancellationToken ct = default);

    Task<bool> DeleteAsync(string table, long id, string? cluster = null, CancellationToken ct = default);

    Task<long> DeleteByIdsAsync(string table, IEnumerable<long> ids,
        string? cluster = null, CancellationToken ct = default);

    Task<long> DeleteByQueryAsync(string table, object query,
        string? cluster = null, CancellationToken ct = default);

    Task<T?> GetByIdAsync<T>(string table, long id, CancellationToken ct = default);

    Task<ManticoreResultSet<T>> GetByIdsAsync<T>(string table, IEnumerable<long> ids, CancellationToken ct = default);
}
