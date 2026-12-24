using System.Text.Json;
using Manticore.Admin;
using Manticore.Cluster;
using Manticore.Documents;
using Manticore.Nodes;
using Manticore.Pq;
using Manticore.Search;
using Manticore.Utility;

namespace Manticore;

/// <summary>
/// Main client interface. Composes the operation facades, with <see cref="GetTable{T}"/>
/// as a convenience wrapper for single-table usage.
/// </summary>
public interface IManticoreClient : IAsyncDisposable
{
    IDocumentOperations Documents { get; }
    ISearchOperations Search { get; }
    ITablesOperations Tables { get; }
    IAdminOperations Admin { get; }
    INodesOperations Nodes { get; }
    IClusterOperations Cluster { get; }
    IPqOperations Pq { get; }
    IUtilityOperations Utility { get; }

    /// <summary>Convenience facade binding all operations to one table name.</summary>
    /// <param name="name">Table name.</param>
    /// <param name="cluster">Optional replication cluster name for write operations.</param>
    IManticoreTable<T> GetTable<T>(string name, string? cluster = null);

    /// <summary>Execute raw SQL through <c>/sql?mode=raw</c>.</summary>
    Task<JsonDocument> SqlRawAsync(string sql, CancellationToken ct = default);

    /// <summary>Escaping hatch for HTTP JSON endpoints not covered by the facades.</summary>
    Task<JsonDocument> RawAsync(HttpMethod method, string path, object? body = null,
        bool plainText = false, string? mediaType = null, CancellationToken ct = default);

    /// <summary>Returns true when the endpoint responds to <c>SELECT 1</c>.</summary>
    Task<bool> HealthCheckAsync(CancellationToken ct = default);
}
