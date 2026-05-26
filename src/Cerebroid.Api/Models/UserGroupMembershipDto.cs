namespace Cerebroid.Api.Models;

public sealed record UserGroupMembershipDto(
    Guid GroupId,
    string? GroupDisplayName);
