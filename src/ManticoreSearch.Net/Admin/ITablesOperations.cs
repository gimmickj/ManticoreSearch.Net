using System.Text.Json;

namespace Manticore.Admin;

/// <summary>Table-level schema and maintenance operations (mirrors PHP <c>Tables</c> facade).</summary>
public interface ITablesOperations
{
    Task<JsonDocument> DescribeAsync(string table, CancellationToken ct = default);
    Task DropAsync(string table, bool ifExists = true, CancellationToken ct = default);
    Task TruncateAsync(string table, CancellationToken ct = default);
    Task<JsonDocument> StatusAsync(string table, string? pattern = null, CancellationToken ct = default);
    Task<JsonDocument> SettingsAsync(string table, CancellationToken ct = default);
    Task OptimizeAsync(string table, bool sync = false, CancellationToken ct = default);
    Task FlushRamChunkAsync(string table, CancellationToken ct = default);
    Task FlushRtTableAsync(string table, CancellationToken ct = default);
    Task AlterAddColumnAsync(string table, string column, string type, string? options = null, CancellationToken ct = default);
    Task AlterDropColumnAsync(string table, string column, CancellationToken ct = default);
    Task ImportAsync(string table, string path, CancellationToken ct = default);
}
