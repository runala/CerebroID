using Cerebroid.Api.Data;

namespace Cerebroid.Api.Models;

public sealed record ScheduledMembershipBatchMemberDto(
    Guid Id,
    Guid UserId,
    string? UserDisplayName,
    string? UserPrincipalName,
    ScheduledMembershipStatus Status,
    DateTimeOffset? EndsAt,
    DateTimeOffset? AddedAt,
    DateTimeOffset? RemovedAt,
    string? LastError);
