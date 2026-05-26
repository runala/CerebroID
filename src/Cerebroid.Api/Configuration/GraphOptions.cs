namespace Cerebroid.Api.Configuration;

public sealed class GraphOptions
{
    public const string SectionName = "Graph";

    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    /// <summary>How long to cache the allowed-groups allowlist from Graph.</summary>
    public int AllowedGroupsCacheMinutes { get; set; } = 5;

    /// <summary>
    /// App role <c>value</c> or <c>displayName</c> for end users (e.g. <c>user</c> or <c>User</c>).
    /// Only users who receive this role through allowed group membership are listed.
    /// </summary>
    public string UserAppRoleValue { get; set; } = "user";
}
