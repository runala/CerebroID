using System.Security.Cryptography;
using System.Text;
using Cerebroid.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Cerebroid.Api.Middleware;

public sealed class ApiKeyMiddleware(RequestDelegate next, IOptions<ApiKeyOptions> options)
{
    private readonly ApiKeyOptions _options = options.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsExempt(context.Request.Path))
        {
            await next(context);
            return;
        }

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new
            {
                title = "API key not configured",
                detail = "Set Auth:ApiKey in configuration before using this API."
            });
            return;
        }

        if (!TryGetProvidedKey(context, out var providedKey)
            || !KeysMatch(providedKey, _options.ApiKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new
            {
                title = "Unauthorized",
                detail = $"Provide a valid API key in the {_options.HeaderName} header."
            });
            return;
        }

        await next(context);
    }

    private static bool IsExempt(PathString path) =>
        path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);

    private bool TryGetProvidedKey(HttpContext context, out string providedKey)
    {
        providedKey = "";

        if (context.Request.Headers.TryGetValue(_options.HeaderName, out var headerValue)
            && !string.IsNullOrWhiteSpace(headerValue))
        {
            providedKey = headerValue.ToString();
            return true;
        }

        var authorization = context.Request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            providedKey = authorization["Bearer ".Length..].Trim();
            return !string.IsNullOrEmpty(providedKey);
        }

        return false;
    }

    private static bool KeysMatch(string provided, string expected)
    {
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);

        return providedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
