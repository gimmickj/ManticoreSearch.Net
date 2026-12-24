using System.Text.Json;
using Manticore.Sql;

namespace Manticore.Nodes;

public sealed class NodesOperations : INodesOperations
{
    internal IManticoreTransport Transport { get; }
    internal NodesOperations(IManticoreTransport transport) => Transport = transport;

    private Task<JsonDocument> SqlAsync(string sql, CancellationToken ct)
        => Transport.SendAsync(HttpMethod.Post, "/sql?mode=raw", sql, plainText: true, ct: ct);

    private async Task ExecAsync(string sql, CancellationToken ct)
    {
        using var _ = await SqlAsync(sql, ct);
    }

    public Task<JsonDocument> StatusAsync(string? pattern = null, CancellationToken ct = default)
        => SqlAsync("SHOW STATUS" + Like(pattern), ct);

    public Task<JsonDocument> TablesAsync(string? pattern = null, CancellationToken ct = default)
        => SqlAsync("SHOW TABLES" + Like(pattern), ct);

    public Task<JsonDocument> VariablesAsync(string? type = null, string? pattern = null,
        string? whereVariableName = null, CancellationToken ct = default)
    {
        var suffix = whereVariableName is not null
            ? $" WHERE variable_name={SqlLiteral.Format(whereVariableName)}"
            : Like(pattern);
        var sql = (type is null ? "SHOW VARIABLES" : $"SHOW {type} VARIABLES") + suffix;
        return SqlAsync(sql, ct);
    }

    public Task<JsonDocument> ThreadsAsync(IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default)
    {
        var extra = options is null ? "" : " " + string.Join(" ", options.Select(kv => $"{kv.Key}={SqlLiteral.Format(kv.Value)}"));
        return SqlAsync("SHOW THREADS" + extra, ct);
    }

    public Task<JsonDocument> PluginsAsync(CancellationToken ct = default)
        => SqlAsync("SHOW PLUGINS", ct);

    public Task<JsonDocument> AgentStatusAsync(string? agent = null, string? pattern = null, CancellationToken ct = default)
    {
        var target = agent is null ? "" : " " + SqlLiteral.Format(agent);
        return SqlAsync($"SHOW AGENT{target} STATUS" + Like(pattern), ct);
    }

    public Task<JsonDocument> DebugAsync(string subcommand, CancellationToken ct = default)
        => SqlAsync($"DEBUG {subcommand}", ct);

    public Task<JsonDocument> SetAsync(string name, object value, string? type = null, CancellationToken ct = default)
    {
        var prefix = type is null ? "" : type + " ";
        return SqlAsync($"SET {prefix}{name}={SqlLiteral.Format(value)}", ct);
    }

    public Task CreateFunctionAsync(string name, string returnsType, string library, CancellationToken ct = default)
        => ExecAsync($"CREATE FUNCTION {name} RETURNS {returnsType.ToUpperInvariant()} SONAME {SqlLiteral.Format(library)}", ct);

    public Task DropFunctionAsync(string name, CancellationToken ct = default)
        => ExecAsync($"DROP FUNCTION {name}", ct);

    public Task CreatePluginAsync(string name, string type, string library, CancellationToken ct = default)
        => ExecAsync($"CREATE PLUGIN {name} TYPE {type.ToUpperInvariant()} SONAME {SqlLiteral.Format(library)}", ct);

    public Task DropPluginAsync(string name, string type, CancellationToken ct = default)
        => ExecAsync($"DROP PLUGIN {name} TYPE {type}", ct);

    public Task ReloadPluginsAsync(string? library = null, CancellationToken ct = default)
        => ExecAsync("RELOAD PLUGINS" + (library is null ? "" : $" FROM SONAME {SqlLiteral.Format(library)}"), ct);

    public Task ReloadTablesAsync(CancellationToken ct = default) => ExecAsync("RELOAD TABLES", ct);
    public Task FlushLogsAsync(CancellationToken ct = default) => ExecAsync("FLUSH LOGS", ct);
    public Task FlushAttributesAsync(CancellationToken ct = default) => ExecAsync("FLUSH ATTRIBUTES", ct);
    public Task FlushHostnamesAsync(CancellationToken ct = default) => ExecAsync("FLUSH HOSTNAMES", ct);

    private static string Like(string? pattern)
        => pattern is null ? "" : $" LIKE {SqlLiteral.Format(pattern)}";
}
