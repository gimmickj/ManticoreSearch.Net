using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Manticore;
using Xunit;

namespace ManticoreSdk.Tests;

public sealed class ServiceCollectionTests
{
    [Fact]
    public async Task AddManticore_ResolvesInterfaceAndConcreteClient()
    {
        var stub = new StubHttpHandler(_ => StubHttpHandler.Json("""{"columns":[],"data":[],"total":1}"""));
        var services = new ServiceCollection();
        services.AddManticore(opt => opt.Url = "http://127.0.0.1:9308")
            .ConfigurePrimaryHttpMessageHandler(() => stub);

        await using var provider = services.BuildServiceProvider();
        var fromInterface = provider.GetRequiredService<IManticoreClient>();
        var fromConcrete = provider.GetRequiredService<ManticoreClient>();
        Assert.IsType<ManticoreClient>(fromInterface);
        Assert.NotSame(fromInterface, fromConcrete);

        using var doc = await fromInterface.SqlRawAsync("SELECT 1");
        Assert.Equal(1, doc.RootElement.GetProperty("total").GetInt32());
        Assert.Single(stub.Calls);
    }

    [Fact]
    public async Task AddManticore_HttpClientBuilder_SupportsAdditionalHandlers()
    {
        var stub = new StubHttpHandler(_ => StubHttpHandler.Json("""{"columns":[],"data":[],"total":1}"""));
        var delegateCalls = 0;
        var services = new ServiceCollection();
        services.AddManticore(opt => opt.Url = "http://127.0.0.1:9308")
            .ConfigurePrimaryHttpMessageHandler(() => stub)
            .AddHttpMessageHandler(() => new CountingHandler(() => Interlocked.Increment(ref delegateCalls)));

        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IManticoreClient>();
        using var doc = await client.SqlRawAsync("SELECT 1");

        Assert.Equal(1, doc.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, delegateCalls);
        Assert.Single(stub.Calls);
    }

    [Fact]
    public async Task AddManticore_ActionDelegate_ConfiguresOptionsAndHttpClient()
    {
        var stub = new StubHttpHandler(_ => StubHttpHandler.Json("""{"columns":[],"data":[],"total":1}"""));
        HttpClient? configuredHttp = null;
        var services = new ServiceCollection();
        services.AddManticore(opt =>
        {
            opt.Url = "http://127.0.0.1:9308";
            opt.ApiKey = "admin:secret";
            opt.Timeout = TimeSpan.FromSeconds(12);
        }, http => configuredHttp = http)
            .ConfigurePrimaryHttpMessageHandler(() => stub);

        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IManticoreClient>();
        var options = provider.GetRequiredService<ManticoreOptions>();
        Assert.Equal("http://127.0.0.1:9308", options.Url);
        Assert.Equal("admin:secret", options.ApiKey);
        Assert.Equal(TimeSpan.FromSeconds(12), configuredHttp!.Timeout);
        Assert.Equal("Basic", configuredHttp.DefaultRequestHeaders.Authorization!.Scheme);

        using var doc = await client.SqlRawAsync("SELECT 1");
        Assert.Equal(1, doc.RootElement.GetProperty("total").GetInt32());
        Assert.Single(stub.Calls);
    }

    [Fact]
    public void AddManticore_WithoutConfigure_UsesDefaultEndpoint()
    {
        var services = new ServiceCollection();
        services.AddManticore();

        using var provider = services.BuildServiceProvider();
        Assert.Equal("http://127.0.0.1:9308", provider.GetRequiredService<ManticoreOptions>().Url);
    }

    [Fact]
    public void AddManticore_ActionDelegate_ValidatesOptions()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentException>(() => services.AddManticore(opt => opt.Url = "not-a-url"));
    }

    private sealed class CountingHandler(Action onSend) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            onSend();
            return base.SendAsync(request, ct);
        }
    }
}
