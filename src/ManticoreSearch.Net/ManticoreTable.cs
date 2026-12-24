using System.Text.Json;
using Manticore.Models;
using Manticore.Search;

namespace Manticore;

/// <summary>Thin wrapper delegating to the client's Documents / Search / Admin facades.</summary>
public sealed class ManticoreTable<T>(IManticoreClient client, string name, string? cluster = null) : IManticoreTable<T>
{
    public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));
    public string? Cluster { get; } = string.IsNullOrWhiteSpace(cluster) ? null : cluster;

    public Task CreateAsync(bool ifNotExists = true, CancellationToken ct = default)
        => client.Admin.CreateTableAsync<T>(Name, ifNotExists, ct);

    public Task<JsonDocument> DescribeAsync(CancellationToken ct = default)
        => client.Admin.DescribeAsync(Name, ct);

    public Task<JsonDocument> StatusAsync(string? pattern = null, CancellationToken ct = default)
        => client.Admin.StatusAsync(Name, pattern, ct);

    public Task<JsonDocument> SettingsAsync(CancellationToken ct = default)
        => client.Admin.SettingsAsync(Name, ct);

    public Task DropAsync(bool ifExists = true, CancellationToken ct = default)
        => client.Admin.DropAsync(Name, ifExists, ct);

    public Task TruncateAsync(CancellationToken ct = default)
        => client.Admin.TruncateAsync(Name, ct);

    public Task OptimizeAsync(bool sync = false, CancellationToken ct = default)
        => client.Admin.OptimizeAsync(Name, sync, ct);

    public Task FlushRamChunkAsync(CancellationToken ct = default)
        => client.Admin.FlushRamChunkAsync(Name, ct);

    public Task FlushRtTableAsync(CancellationToken ct = default)
        => client.Admin.FlushRtTableAsync(Name, ct);

    public Task AlterAddColumnAsync(string column, string type, string? options = null, CancellationToken ct = default)
        => client.Admin.AlterAddColumnAsync(Name, column, type, options, ct);

    public Task AlterDropColumnAsync(string column, CancellationToken ct = default)
        => client.Admin.AlterDropColumnAsync(Name, column, ct);

    public Task ImportAsync(string path, CancellationToken ct = default)
        => client.Admin.ImportAsync(Name, path, ct);

    public Task<long> AddAsync(T document, long id = 0, CancellationToken ct = default)
        => client.Documents.AddAsync(Name, document, id, Cluster, ct);

    public Task<long> AddRangeAsync(IEnumerable<T> documents, CancellationToken ct = default)
        => client.Documents.AddRangeAsync(Name, documents, Cluster, ct);

    /// <summary>Streaming bulk is not supported on replicated tables (indexer-assisted bulk restriction).</summary>
    public Task<long> StreamBulkAsync(IAsyncEnumerable<T> documents, int batchSize = 100, CancellationToken ct = default)
        => Cluster is null
            ? client.Documents.StreamBulkAsync(Name, documents, batchSize, null, ct)
            : throw new NotSupportedException("StreamBulkAsync does not support clustered/replicated tables");

    public Task<long> ReplaceAsync(T document, long id = 0, CancellationToken ct = default)
        => client.Documents.ReplaceAsync(Name, document, id, Cluster, ct);

    public Task<long> ReplaceRangeAsync(IEnumerable<T> documents, CancellationToken ct = default)
        => client.Documents.ReplaceRangeAsync(Name, documents, Cluster, ct);

    public Task<bool> PartialReplaceAsync(long id, object fields, CancellationToken ct = default)
        => client.Documents.PartialReplaceAsync(Name, id, fields, ct);

    public Task<bool> UpdateAsync(long id, object fields, CancellationToken ct = default)
        => client.Documents.UpdateAsync(Name, id, fields, Cluster, ct);

    public Task<long> UpdateByQueryAsync(object query, object fields, CancellationToken ct = default)
        => client.Documents.UpdateByQueryAsync(Name, query, fields, Cluster, ct);

    public Task<bool> DeleteAsync(long id, CancellationToken ct = default)
        => client.Documents.DeleteAsync(Name, id, Cluster, ct);

    public Task<long> DeleteByIdsAsync(IEnumerable<long> ids, CancellationToken ct = default)
        => client.Documents.DeleteByIdsAsync(Name, ids, Cluster, ct);

    public Task<long> DeleteByQueryAsync(object query, CancellationToken ct = default)
        => client.Documents.DeleteByQueryAsync(Name, query, Cluster, ct);

    public Task<T?> GetByIdAsync(long id, CancellationToken ct = default)
        => client.Documents.GetByIdAsync<T>(Name, id, ct);

    public Task<ManticoreResultSet<T>> GetByIdsAsync(IEnumerable<long> ids, CancellationToken ct = default)
        => client.Documents.GetByIdsAsync<T>(Name, ids, ct);

    public Task<ManticoreResultSet<T>> SearchAsync(string query,
        ManticoreSearchQuery? options = null, CancellationToken ct = default)
        => client.Search.SearchAsync<T>(Name, query, options, ct);

    public Task<ManticoreResultSet<T>> SearchAsync(ManticoreSearchQuery options, CancellationToken ct = default)
        => client.Search.SearchAsync<T>(Name, options, ct);

    public Task<ManticoreResultSet<T>> SearchAsync(string query,
        ManticoreSqlQuery sqlQuery, CancellationToken ct = default)
        => client.Search.SearchAsync<T>(Name, query, sqlQuery, ct);
}
