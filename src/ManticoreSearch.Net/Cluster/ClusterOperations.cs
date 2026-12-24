using Manticore.Sql;

namespace Manticore.Cluster;

public sealed class ClusterOperations : IClusterOperations
{
    internal IManticoreTransport Transport { get; }
    internal ClusterOperations(IManticoreTransport transport) => Transport = transport;

    private async Task ExecAsync(string sql, CancellationToken ct)
    {
        using var _ = await Transport.SendAsync(HttpMethod.Post, "/sql?mode=raw", sql,
            plainText: true, ct: ct);
    }

    public Task CreateAsync(string cluster, string? path = null, string? nodes = null, CancellationToken ct = default)
        => ExecAsync($"CREATE CLUSTER {SqlIdentifier.Escape(cluster)}{ClusterOptions(path, nodes)}", ct);

    public Task DeleteAsync(string cluster, CancellationToken ct = default)
        => ExecAsync($"DELETE CLUSTER {SqlIdentifier.Escape(cluster)}", ct);

    public Task JoinAsync(string cluster, string? node = null, string? path = null,
        string? nodes = null, CancellationToken ct = default)
    {
        var target = node is not null
            ? $" AT {SqlLiteral.Format(node)}"
            : ClusterOptions(path, nodes);
        return ExecAsync($"JOIN CLUSTER {SqlIdentifier.Escape(cluster)}{target}", ct);
    }

    public Task AddTableAsync(string cluster, string table, CancellationToken ct = default)
        => ExecAsync($"ALTER CLUSTER {SqlIdentifier.Escape(cluster)} ADD {SqlIdentifier.Escape(table)}", ct);

    public Task DropTableAsync(string cluster, string table, CancellationToken ct = default)
        => ExecAsync($"ALTER CLUSTER {SqlIdentifier.Escape(cluster)} DROP {SqlIdentifier.Escape(table)}", ct);

    public Task UpdateNodesAsync(string cluster, CancellationToken ct = default)
        => ExecAsync($"ALTER CLUSTER {SqlIdentifier.Escape(cluster)} UPDATE nodes", ct);

    public Task SetGlobalAsync(string cluster, string variable, object value, CancellationToken ct = default)
    {
        return ExecAsync($"SET CLUSTER {SqlIdentifier.Escape(cluster)} GLOBAL {SqlLiteral.Format(variable)}={SqlLiteral.Format(value)}", ct);
    }

    private static string ClusterOptions(string? path, string? nodes)
    {
        var parts = new List<string>();
        if (path is not null) parts.Add($"{SqlLiteral.Format(path)} AS path");
        if (nodes is not null) parts.Add($"{SqlLiteral.Format(nodes)} AS nodes");
        return parts.Count == 0 ? "" : " " + string.Join(", ", parts);
    }
}
