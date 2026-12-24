using System.Net;
using System.Text.Json;

namespace Manticore.Client;

/// <summary>Base exception for all Manticore client failures.</summary>
public class ManticoreException : Exception
{
    public ManticoreException(string message, HttpStatusCode? statusCode = null, Exception? inner = null)
        : this(message, statusCode, inner, error: null, retryAfter: null)
    {
    }

    protected ManticoreException(string message, HttpStatusCode? statusCode, Exception? inner,
        JsonElement? error, TimeSpan? retryAfter)
        : base(message, inner)
    {
        StatusCode = statusCode;
        Error = error;
        RetryAfter = retryAfter;
    }

    /// <summary>HTTP status code associated with the failure, when the failure came from an HTTP response.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>The structured <c>error</c> field returned by Manticore, when the response body was JSON.</summary>
    public JsonElement? Error { get; }

    /// <summary>Server-suggested backoff from the <c>Retry-After</c> header, normally only present for HTTP 429.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Whether the failure is temporary and the same request may succeed after backoff.</summary>
    public bool IsTransient =>
        StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests ||
        StatusCode is { } code && (int)code >= 500;

    /// <summary>Creates the most specific exception subtype for an HTTP status code.</summary>
    public static ManticoreException FromStatusCode(HttpStatusCode statusCode, string message,
        Exception? inner = null, TimeSpan? retryAfter = null, JsonElement? error = null)
        => statusCode switch
        {
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity =>
                new ManticoreBadRequestException(message, statusCode, inner, error),
            HttpStatusCode.NotFound => new ManticoreNotFoundException(message, inner, error),
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout =>
                new ManticoreTimeoutException(message, statusCode, inner, error),
            HttpStatusCode.TooManyRequests =>
                new ManticoreTooManyRequestsException(message, retryAfter, inner, error),
            _ when (int)statusCode >= 500 => new ManticoreServerException(message, statusCode, inner, error),
            _ => new ManticoreException(message, statusCode, inner, error, retryAfter)
        };
}

/// <summary>The request was malformed or contained invalid fields.</summary>
public sealed class ManticoreBadRequestException(string message, HttpStatusCode statusCode,
    Exception? inner = null, JsonElement? error = null)
    : ManticoreException(message, statusCode, inner, error, retryAfter: null);

/// <summary>The requested table, document, or other resource does not exist.</summary>
public sealed class ManticoreNotFoundException(string message, Exception? inner = null, JsonElement? error = null)
    : ManticoreException(message, HttpStatusCode.NotFound, inner, error, retryAfter: null);

/// <summary>Manticore or an intermediary timed out while processing the request.</summary>
public sealed class ManticoreTimeoutException(string message, HttpStatusCode statusCode,
    Exception? inner = null, JsonElement? error = null)
    : ManticoreException(message, statusCode, inner, error, retryAfter: null);

/// <summary>Manticore is throttling requests; inspect <see cref="ManticoreException.RetryAfter"/> before retrying.</summary>
public sealed class ManticoreTooManyRequestsException(string message, TimeSpan? retryAfter = null,
    Exception? inner = null, JsonElement? error = null)
    : ManticoreException(message, HttpStatusCode.TooManyRequests, inner, error, retryAfter);

/// <summary>Manticore returned an HTTP 5xx server error.</summary>
public sealed class ManticoreServerException(string message, HttpStatusCode statusCode,
    Exception? inner = null, JsonElement? error = null)
    : ManticoreException(message, statusCode, inner, error, retryAfter: null);
