using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Manticore.Admin;
using Manticore.Client;
using Manticore.Cluster;
using Manticore.Documents;
using Manticore.Nodes;
using Manticore.Pq;
using Manticore.Search;
using Manticore.Utility;

namespace Manticore;

/// <summary>Default <see cref="IManticoreClient"/> implementation, composed of operation facades.</summary>
public sealed partial class ManticoreClient : IManticoreClient, IManticoreTransport
{
    /// <summary>Shared JSON options for client requests and result parsing.</summary>
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly HttpClient? _ownedHttp;
    private readonly SocketsHttpHandler? _ownedHandler;
    private bool _disposed;

    public IDocumentOperations Documents { get; }
    public ISearchOperations Search { get; }
    public ITablesOperations Tables { get; }
    public IAdminOperations Admin { get; }
    public INodesOperations Nodes { get; }
    public IClusterOperations Cluster { get; }
    public IPqOperations Pq { get; }
    public IUtilityOperations Utility { get; }

    /// <summary>Self-contained client targeting <paramref name="url"/> (no DI required).</summary>
    public ManticoreClient(string url) : this(new ManticoreOptions { Url = url }) { }

    /// <summary>Self-contained client that creates and owns its own <see cref="HttpClient"/>.</summary>
    public ManticoreClient(ManticoreOptions? options = null)
        : this(CreateOwnedHttpClient(options ?? new ManticoreOptions(), out var ownedHttp, out var ownedHandler),
            options ?? new ManticoreOptions(), ownsHttpClient: true, ownedHttp, ownedHandler) { }

    /// <summary>Client over a caller-supplied <see cref="HttpClient"/> (typically from <c>IHttpClientFactory</c>).</summary>
    public ManticoreClient(HttpClient http, ManticoreOptions? options = null)
        : this(http, options ?? new ManticoreOptions(), ownsHttpClient: false, null, null) { }

    private ManticoreClient(HttpClient http, ManticoreOptions options, bool ownsHttpClient,
        HttpClient? ownedHttp, SocketsHttpHandler? ownedHandler, bool preconfigured = false)
    {
        options.Validate();
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _ownedHttp = ownedHttp;
        _ownedHandler = ownedHandler;
        if (!preconfigured) ConfigureHttpClient(_http, options);

        Documents = new DocumentOperations(this);
        Search = new SearchOperations(this);
        var admin = new AdminOperations(this);
        Admin = admin;
        Tables = admin;
        Nodes = new NodesOperations(this);
        Cluster = new ClusterOperations(this);
        Pq = new PqOperations(this);
        Utility = new UtilityOperations(this);
    }

    /// <summary>Used by DI where <see cref="HttpClient"/> is already configured by the factory.</summary>
    internal ManticoreClient(HttpClient http, ManticoreOptions options, bool preconfigured)
        : this(http, options, ownsHttpClient: false, null, null, preconfigured) { }

    public IManticoreTable<T> GetTable<T>(string name, string? cluster = null)
        => new ManticoreTable<T>(this, name, cluster);

    public Task<JsonDocument> SqlRawAsync(string sql, CancellationToken ct = default)
        => SendAsync(HttpMethod.Post, "/sql?mode=raw", sql, plainText: true, ct: ct);

    public Task<JsonDocument> RawAsync(HttpMethod method, string path, object? body = null,
        bool plainText = false, string? mediaType = null, CancellationToken ct = default)
        => SendAsync(method, path, body, plainText, ct, mediaType);

    public async Task<bool> HealthCheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var doc = await SqlRawAsync("SELECT 1", ct);
            return true;
        }
        catch (ManticoreException)
        {
            return false;
        }
    }

    internal static void ConfigureHttpClient(HttpClient http, ManticoreOptions options)
    {
        http.BaseAddress = new Uri(options.Url);
        http.Timeout = options.Timeout;
        http.DefaultRequestVersion = HttpVersion.Version20;
        http.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
        http.DefaultRequestHeaders.Accept.Clear();
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (!string.IsNullOrEmpty(options.ApiKey))
        {
            var basic = options.ApiKey.Contains(':');
            var value = basic
                ? Convert.ToBase64String(Encoding.UTF8.GetBytes(options.ApiKey))
                : options.ApiKey;
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(basic ? "Basic" : "Bearer", value);
        }

        if (options.DefaultRequestHeaders is not null)
            foreach (var (key, value) in options.DefaultRequestHeaders)
                http.DefaultRequestHeaders.TryAddWithoutValidation(key, value);
    }

    private static HttpClient CreateOwnedHttpClient(ManticoreOptions options,
        out HttpClient ownedHttp, out SocketsHttpHandler ownedHandler)
    {
        ownedHandler = new SocketsHttpHandler
        {
            AutomaticDecompression = options.UseCompression
                ? DecompressionMethods.GZip | DecompressionMethods.Deflate
                : DecompressionMethods.None,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10)
        };
        ownedHttp = new HttpClient(ownedHandler, disposeHandler: true);
        return ownedHttp;
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed) return ValueTask.CompletedTask;
        _disposed = true;
        _ownedHttp?.Dispose();
        _ownedHandler?.Dispose();
        return ValueTask.CompletedTask;
    }
}
