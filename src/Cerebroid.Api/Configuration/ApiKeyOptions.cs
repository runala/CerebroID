namespace Cerebroid.Api.Configuration;

public sealed class ApiKeyOptions
{
    public const string SectionName = "Auth";

    /// <summary>Shared secret clients must send. Required for all routes except /health when set.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Request header name (default X-Api-Key).</summary>
    public string HeaderName { get; set; } = "X-Api-Key";
}
