namespace Cerebroid.Api.Models;

public sealed record GroupMemberDto(
    string Id,
    string? DisplayName,
    string? UserPrincipalName);
