using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Manticore.Client;
using Manticore.Models;

namespace Manticore;

public sealed partial class ManticoreClient
{
    public async Task<JsonDocument> SendAsync(HttpMethod method, string path, object? body = null,
        bool plainText = false, CancellationToken ct = default, string? mediaType = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = plainText
                ? new StringContent((string)body, Encoding.UTF8, mediaType ?? "text/plain")
                : JsonContent.Create(body, options: JsonOptions);

        using var response = await _http.SendAsync(request,
            HttpCompletionOption.ResponseHeadersRead, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        var status = response.StatusCode;
        var retryAfter = ParseRetryAfter(response.Headers.RetryAfter);

        if ((int)status is not (>= 200 and < 300))
        {
            var (httpMessage, httpPayload) = ExtractError(text);
            var detail = httpMessage ?? (string.IsNullOrWhiteSpace(text) ? $"HTTP {(int)status} {status}" : text);
            throw ManticoreException.FromStatusCode(status, detail,
                retryAfter: retryAfter, error: httpPayload);
        }

        // Manticore often reports query errors as HTTP 200 with an "error" field.
        var (error, payload) = ExtractError(text);
        if (!string.IsNullOrEmpty(error))
            throw ManticoreException.FromStatusCode(HttpStatusCode.BadRequest, error, error: payload);

        return JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
    }

    private static TimeSpan? ParseRetryAfter(System.Net.Http.Headers.RetryConditionHeaderValue? header)
    {
        if (header is null) return null;
        if (header.Delta is { } delta) return delta;
        if (header.Date is { } date)
        {
            var diff = date - DateTimeOffset.UtcNow;
            return diff > TimeSpan.Zero ? diff : TimeSpan.Zero;
        }
        return null;
    }

    private static (string? Message, JsonElement? Payload) ExtractError(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (null, null);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("error", out var err))
                return (null, null);

            var payload = err.Clone();
            if (err.ValueKind == JsonValueKind.String)
            {
                var message = err.GetString();
                return (message is { Length: > 0 } ? message : null, payload);
            }

            if (err.ValueKind == JsonValueKind.Object &&
                err.TryGetProperty("reason", out var reason))
                return (reason.GetString(), payload);

            return (null, payload);
        }
        catch (JsonException)
        {
            return (null, null); // Non-JSON error bodies are carried by Message as raw text.
        }
    }
}
