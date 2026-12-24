using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Manticore;

public static class ManticoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ManticoreClient"/> and <see cref="IManticoreClient"/> via
    /// <c>IHttpClientFactory</c>. Defaults to <c>http://127.0.0.1:9308</c> when
    /// <paramref name="configure"/> is omitted; returns the <see cref="IHttpClientBuilder"/>
    /// so handlers such as resilience pipelines can be chained.
    /// </summary>
    public static IHttpClientBuilder AddManticore(
        this IServiceCollection services,
        Action<ManticoreOptions>? configure = null,
        Action<HttpClient>? configureHttpClient = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new ManticoreOptions();
        configure?.Invoke(options);
        options.Validate();

        services.AddSingleton(options);
        var builder = services.AddHttpClient("ManticoreSearch.Net")
            .ConfigureHttpClient(http =>
            {
                ManticoreClient.ConfigureHttpClient(http, options);
                configureHttpClient?.Invoke(http);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = options.UseCompression
                    ? DecompressionMethods.GZip | DecompressionMethods.Deflate
                    : DecompressionMethods.None,
                UseCookies = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10)
            })
            .AddTypedClient<ManticoreClient>((http, _) => new ManticoreClient(http, options, preconfigured: true));

        services.AddTransient<IManticoreClient>(sp => sp.GetRequiredService<ManticoreClient>());
        return builder;
    }
}
