using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Manticore;

public static class ManticoreServiceCollectionExtensions
{
    /// <summary>Defaults to <c>http://127.0.0.1:9308</c>.</summary>
    public static IHttpClientBuilder AddManticore(this IServiceCollection services)
        => services.AddManticore(new ManticoreOptions());

    public static IHttpClientBuilder AddManticore(this IServiceCollection services, string url)
        => services.AddManticore(new ManticoreOptions { Url = url });

    public static IHttpClientBuilder AddManticore(this IServiceCollection services,
        ManticoreOptions options, Action<HttpClient>? configureHttpClient = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        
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
