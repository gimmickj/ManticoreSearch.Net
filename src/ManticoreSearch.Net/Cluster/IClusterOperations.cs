namespace Manticore.Cluster;

/// <summary>Replication cluster management (mirrors PHP <c>Cluster</c> facade).</summary>
public interface IClusterOperations
{
    Task CreateAsync(string cluster, string? path = null, string? nodes = null, CancellationToken ct = default);
    Task DeleteAsync(string cluster, CancellationToken ct = default);
    Task JoinAsync(string cluster, string? node = null, string? path = null,
        string? nodes = null, CancellationToken ct = default);
    Task AddTableAsync(string cluster, string table, CancellationToken ct = default);
    Task DropTableAsync(string cluster, string table, CancellationToken ct = default);
    Task UpdateNodesAsync(string cluster, CancellationToken ct = default);
    Task SetGlobalAsync(string cluster, string variable, object value, CancellationToken ct = default);
}
