namespace Cerebroid.Api.Models;

public sealed record AllowedGroupDto(
    Guid GroupId,
    string? DisplayName,
    Guid? AppRoleId);
