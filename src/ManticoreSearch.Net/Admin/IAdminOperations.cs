using System.Text.Json;

namespace Manticore.Admin;

/// <summary>Administrative operations: all table maintenance plus server-level queries.</summary>
public interface IAdminOperations : ITablesOperations
{
    /// <summary>Creates a table with columns inferred from <typeparamref name="T"/>.</summary>
    Task CreateTableAsync<T>(string table, bool ifNotExists = true, CancellationToken ct = default);

    Task<JsonDocument> ShowTablesAsync(CancellationToken ct = default);
    Task<string> GetVersionAsync(CancellationToken ct = default);
}
