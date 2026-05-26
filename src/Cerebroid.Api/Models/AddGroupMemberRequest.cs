namespace Cerebroid.Api.Models;

public sealed class AddGroupMemberRequest
{
    public string? UserId { get; set; }
    public string? UserPrincipalName { get; set; }
}
