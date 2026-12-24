using System.Text.Json;

namespace Manticore;

/// <summary>Internal transport contract shared by the operation facades.</summary>
internal interface IManticoreTransport
{
    Task<JsonDocument> SendAsync(HttpMethod method, string path, object? body = null,
        bool plainText = false, CancellationToken ct = default, string? mediaType = null);
}
