using System.Text.Json;

namespace Manticore.Pq;

public sealed class PqOperations : IPqOperations
{
    internal IManticoreTransport Transport { get; }
    internal PqOperations(IManticoreTransport transport) => Transport = transport;

    public Task<JsonDocument> DocAsync(string table, object document, long id = 0, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var suffix = id == 0 ? "" : $"/{id}";
        return Transport.SendAsync(HttpMethod.Post,
            $"/pq/{Uri.EscapeDataString(table)}/doc{suffix}", document, ct: ct);
    }

    public Task<JsonDocument> SearchAsync(string table, object body, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return Transport.SendAsync(HttpMethod.Post,
            $"/pq/{Uri.EscapeDataString(table)}/search", body, ct: ct);
    }

    public Task<JsonDocument> DeleteByQueryAsync(string table, object body, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return Transport.SendAsync(HttpMethod.Post,
            $"/pq/{Uri.EscapeDataString(table)}/_delete_by_query", body, ct: ct);
    }
}
