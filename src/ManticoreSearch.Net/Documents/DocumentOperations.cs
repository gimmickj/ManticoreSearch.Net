using System.Text.Json;
using Manticore.Models;

namespace Manticore.Documents;

/// <summary>Implementation of document CRUD operations (partial: base + bulk).</summary>
public sealed partial class DocumentOperations : IDocumentOperations
{
    internal IManticoreTransport Transport { get; }
    internal DocumentOperations(IManticoreTransport transport) => Transport = transport;

    public Task<long> AddAsync<T>(string table, T document, long id = 0, CancellationToken ct = default)
        => WriteAsync("/insert", table, document, id, ct);

    public Task<long> ReplaceAsync<T>(string table, T document, long id = 0, CancellationToken ct = default)
        => WriteAsync("/replace", table, document, id, ct);

    private async Task<long> WriteAsync<T>(string path, string table, T document, long id, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var (docId, fields) = DocumentMapping.ExtractDocument(document!);
        if (id == 0) id = docId;

        using var res = await Transport.SendAsync(HttpMethod.Post, path,
            new { table, id, doc = fields }, ct: ct);
        if (id == 0 && res.RootElement.TryGetProperty("id", out var idProp))
            id = idProp.GetInt64();
        return id;
    }

    public async Task<bool> PartialReplaceAsync(string table, long id, object fields, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var (_, doc) = DocumentMapping.ExtractDocument(fields!);
        using var res = await Transport.SendAsync(HttpMethod.Post,
            $"/{Uri.EscapeDataString(table)}/_update/{id}", new { doc }, ct: ct);
        return res.RootElement.ValueKind == JsonValueKind.Object;
    }

    public async Task<bool> UpdateAsync(string table, long id, object fields, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var (_, doc) = DocumentMapping.ExtractDocument(fields!);
        using var res = await Transport.SendAsync(HttpMethod.Post, "/update",
            new { table, id, doc }, ct: ct);
        return res.RootElement.TryGetProperty("result", out var r) && r.GetString() == "updated";
    }

    public async Task<long> UpdateByQueryAsync(string table, object query, object fields, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var (_, doc) = DocumentMapping.ExtractDocument(fields!);
        using var res = await Transport.SendAsync(HttpMethod.Post, "/update",
            new { table, query, doc }, ct: ct);
        return res.RootElement.TryGetProperty("updated", out var u) ? u.GetInt64() : 0;
    }

    public async Task<bool> DeleteAsync(string table, long id, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var res = await Transport.SendAsync(HttpMethod.Post, "/delete",
            new { table, id }, ct: ct);
        return res.RootElement.TryGetProperty("found", out var f) && f.GetBoolean();
    }

    public async Task<long> DeleteByIdsAsync(string table, IEnumerable<long> ids, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var list = (ids ?? throw new ArgumentNullException(nameof(ids))).Distinct().OrderBy(x => x).ToArray();
        if (list.Length == 0) return 0;
        using var res = await Transport.SendAsync(HttpMethod.Post, "/delete",
            new { table, limit = list.Length, id = list }, ct: ct);
        return res.RootElement.TryGetProperty("deleted", out var d) ? d.GetInt64() : 0;
    }

    public async Task<long> DeleteByQueryAsync(string table, object query, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var res = await Transport.SendAsync(HttpMethod.Post, "/delete",
            new { table, query }, ct: ct);
        return res.RootElement.TryGetProperty("deleted", out var d) ? d.GetInt64() : 0;
    }

    public async Task<T?> GetByIdAsync<T>(string table, long id, CancellationToken ct = default)
    {
        var result = await GetByIdsAsync<T>(table, [id], ct);
        return result.Hits.Count > 0 ? result.Hits[0].Source : default;
    }

    public async Task<ManticoreResultSet<T>> GetByIdsAsync<T>(string table, IEnumerable<long> ids, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var list = (ids ?? throw new ArgumentNullException(nameof(ids))).Distinct().OrderBy(x => x).ToArray();
        using var res = await Transport.SendAsync(HttpMethod.Post, "/search",
            new
            {
                table,
                limit = list.Length,
                query = new { @in = new Dictionary<string, object> { ["id"] = list } }
            }, ct: ct);
        return ManticoreResultSet<T>.Parse(res.RootElement, ManticoreClient.JsonOptions);
    }
}
