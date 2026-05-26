namespace Cerebroid.Api.Models;

/// <summary>
/// A user who receives the User app role via membership in an allowed group,
/// not via a direct app role assignment on the enterprise application.
/// </summary>
public sealed record EligibleUserDto(
    Guid UserId,
    string? DisplayName,
    string? UserPrincipalName,
    IReadOnlyList<UserGroupMembershipDto> Groups);
