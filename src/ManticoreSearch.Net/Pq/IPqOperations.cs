using System.Text.Json;

namespace Manticore.Pq;

/// <summary>Percolate query table operations (mirrors PHP <c>Pq</c> facade).</summary>
public interface IPqOperations
{
    Task<JsonDocument> DocAsync(string table, object document, long id = 0, CancellationToken ct = default);
    Task<JsonDocument> SearchAsync(string table, object body, CancellationToken ct = default);
    Task<JsonDocument> DeleteByQueryAsync(string table, object body, CancellationToken ct = default);
}
