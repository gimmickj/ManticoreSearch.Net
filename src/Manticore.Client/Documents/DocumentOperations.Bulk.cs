using System.Text;
using System.Text.Json;
using Manticore.Client;
using Manticore.Models;

namespace Manticore.Documents;

public sealed partial class DocumentOperations
{
    public Task<long> AddRangeAsync<T>(string table, IEnumerable<T> documents, CancellationToken ct = default)
        => StreamBulkAsync(table, ToAsyncEnumerable(documents, ct), ct: ct);

    public Task<long> StreamBulkAsync<T>(string table, IAsyncEnumerable<T> documents,
        int batchSize = 100, CancellationToken ct = default)
        => StreamBulkInternalAsync(table, documents, "insert", batchSize, ct);

    public Task<long> ReplaceRangeAsync<T>(string table, IEnumerable<T> documents, CancellationToken ct = default)
        => StreamBulkInternalAsync(table, ToAsyncEnumerable(documents, ct), "replace", 100, ct);

    private async Task<long> StreamBulkInternalAsync<T>(string table, IAsyncEnumerable<T> documents,
        string action, int batchSize, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        var sb = new StringBuilder();
        var buffered = 0;
        var total = 0L;

        await foreach (var document in documents.WithCancellation(ct))
        {
            var (id, fields) = DocumentMapping.ExtractDocument(document!);
            var payload = new Dictionary<string, object> { ["table"] = table, ["id"] = id, ["doc"] = fields };
            var line = JsonSerializer.Serialize(
                new Dictionary<string, object> { [action] = payload }, ManticoreClient.JsonOptions);
            sb.Append(line).Append('\n');
            buffered++;
            total++;

            if (buffered < batchSize) continue;
            await SendBatchAsync(sb.ToString(), ct);
            sb.Clear();
            buffered = 0;
        }

        if (buffered > 0)
            await SendBatchAsync(sb.ToString(), ct);

        return total;
    }

    private async Task SendBatchAsync(string ndjson, CancellationToken ct)
    {
        using var res = await Transport.SendAsync(HttpMethod.Post, "/bulk", ndjson,
            plainText: true, ct: ct, mediaType: "application/x-ndjson");
        var errors = res.RootElement.TryGetProperty("errors", out var e) && e.GetBoolean();
        if (errors)
            throw new ManticoreException($"Manticore /bulk reported errors: {res.RootElement}");
    }

    private static async IAsyncEnumerable<T> ToAsyncEnumerable<T>(IEnumerable<T> source,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var item in source)
        {
            ct.ThrowIfCancellationRequested();
            yield return item;
        }
        await Task.CompletedTask;
    }
}
