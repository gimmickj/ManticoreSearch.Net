using System.Text.Json;
using Manticore.Models;
using Manticore.Search;

namespace Manticore;

/// <summary>Convenience facade binding document, search and admin operations to a single table name.</summary>
public interface IManticoreTable<T>
{
    string Name { get; }
    /// <summary>Replication cluster name attached to write operations, or <c>null</c> for local tables.</summary>
    string? Cluster { get; }
    Task CreateAsync(bool ifNotExists = true, CancellationToken ct = default);
    Task<JsonDocument> DescribeAsync(CancellationToken ct = default);
    Task<JsonDocument> StatusAsync(string? pattern = null, CancellationToken ct = default);
    Task<JsonDocument> SettingsAsync(CancellationToken ct = default);
    Task DropAsync(bool ifExists = true, CancellationToken ct = default);
    Task TruncateAsync(CancellationToken ct = default);
    Task OptimizeAsync(bool sync = false, CancellationToken ct = default);
    Task FlushRamChunkAsync(CancellationToken ct = default);
    Task FlushRtTableAsync(CancellationToken ct = default);
    Task AlterAddColumnAsync(string column, string type, string? options = null, CancellationToken ct = default);
    Task AlterDropColumnAsync(string column, CancellationToken ct = default);
    Task ImportAsync(string path, CancellationToken ct = default);

    Task<long> AddAsync(T document, long id = 0, CancellationToken ct = default);
    Task<long> AddRangeAsync(IEnumerable<T> documents, CancellationToken ct = default);
    Task<long> StreamBulkAsync(IAsyncEnumerable<T> documents, int batchSize = 100, CancellationToken ct = default);
    Task<long> ReplaceAsync(T document, long id = 0, CancellationToken ct = default);
    Task<long> ReplaceRangeAsync(IEnumerable<T> documents, CancellationToken ct = default);
    Task<bool> PartialReplaceAsync(long id, object fields, CancellationToken ct = default);
    Task<bool> UpdateAsync(long id, object fields, CancellationToken ct = default);
    Task<long> UpdateByQueryAsync(object query, object fields, CancellationToken ct = default);
    Task<bool> DeleteAsync(long id, CancellationToken ct = default);
    Task<long> DeleteByIdsAsync(IEnumerable<long> ids, CancellationToken ct = default);
    Task<long> DeleteByQueryAsync(object query, CancellationToken ct = default);
    Task<T?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<ManticoreResultSet<T>> GetByIdsAsync(IEnumerable<long> ids, CancellationToken ct = default);
    Task<ManticoreResultSet<T>> SearchAsync(string query,
        ManticoreSearchQuery? options = null, CancellationToken ct = default);
    Task<ManticoreResultSet<T>> SearchAsync(ManticoreSearchQuery options, CancellationToken ct = default);
    Task<ManticoreResultSet<T>> SearchAsync(string query,
        ManticoreSqlQuery sqlQuery, CancellationToken ct = default);
}
