using System.Net;
using System.Text;

namespace ManticoreSdk.Tests;

internal sealed record HttpCall(string Method, string Path, string? Body, string? MediaType);

internal sealed class StubHttpHandler(Func<HttpCall, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpCall> Calls { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        var call = new HttpCall(request.Method.Method, request.RequestUri!.PathAndQuery,
            body, request.Content?.Headers.ContentType?.MediaType);
        Calls.Add(call);
        return respond(call);
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
