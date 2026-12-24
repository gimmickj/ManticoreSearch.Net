namespace Manticore;

/// <summary>Immutable configuration for connecting to the Manticore Search HTTP JSON endpoint (port 9308).</summary>
public sealed class ManticoreOptions
{
    /// <summary>HTTP JSON endpoint. Default <c>http://127.0.0.1:9308</c>.</summary>
    public string Url { get; init; } = "http://127.0.0.1:9308";

    /// <summary>Optional Bearer token, or <c>user:password</c> for HTTP Basic auth.</summary>
    public string? ApiKey { get; init; }

    /// <summary>Additional headers sent with every request.</summary>
    public IReadOnlyDictionary<string, string>? DefaultRequestHeaders { get; init; }

    /// <summary>Per-request timeout. Default 30 seconds.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Enable gzip/deflate response decompression. Default true.</summary>
    public bool UseCompression { get; init; } = true;

    public void Validate()
    {
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
            throw new ArgumentException($"Invalid Manticore endpoint '{Url}'.", nameof(Url));
        if (Timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(Timeout), "Timeout must be positive.");
    }
}
