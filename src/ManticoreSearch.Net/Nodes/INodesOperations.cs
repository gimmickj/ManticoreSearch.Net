using System.Text.Json;

namespace Manticore.Nodes;

/// <summary>Node-level status, variables, plugins, functions and maintenance (mirrors PHP <c>Nodes</c>).</summary>
public interface INodesOperations
{
    Task<JsonDocument> StatusAsync(string? pattern = null, CancellationToken ct = default);
    Task<JsonDocument> TablesAsync(string? pattern = null, CancellationToken ct = default);
    Task<JsonDocument> VariablesAsync(string? type = null, string? pattern = null,
        string? whereVariableName = null, CancellationToken ct = default);
    Task<JsonDocument> ThreadsAsync(IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default);
    Task<JsonDocument> PluginsAsync(CancellationToken ct = default);
    Task<JsonDocument> AgentStatusAsync(string? agent = null, string? pattern = null, CancellationToken ct = default);
    Task<JsonDocument> DebugAsync(string subcommand, CancellationToken ct = default);
    Task<JsonDocument> SetAsync(string name, object value, string? type = null, CancellationToken ct = default);
    Task CreateFunctionAsync(string name, string returnsType, string library, CancellationToken ct = default);
    Task DropFunctionAsync(string name, CancellationToken ct = default);
    Task CreatePluginAsync(string name, string type, string library, CancellationToken ct = default);
    Task DropPluginAsync(string name, string type, CancellationToken ct = default);
    Task ReloadPluginsAsync(string? library = null, CancellationToken ct = default);
    Task ReloadTablesAsync(CancellationToken ct = default);
    Task FlushLogsAsync(CancellationToken ct = default);
    Task FlushAttributesAsync(CancellationToken ct = default);
    Task FlushHostnamesAsync(CancellationToken ct = default);
}
