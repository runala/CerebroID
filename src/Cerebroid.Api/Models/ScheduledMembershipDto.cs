using Cerebroid.Api.Data;

namespace Cerebroid.Api.Models;

public sealed record ScheduledMembershipDto(
    Guid Id,
    Guid GroupId,
    Guid UserId,
    string? UserDisplayName,
    string? UserPrincipalName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ScheduledMembershipStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AddedAt,
    DateTimeOffset? RemovedAt,
    string? LastError);
