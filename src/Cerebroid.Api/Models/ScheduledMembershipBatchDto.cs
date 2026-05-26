using Cerebroid.Api.Data;

namespace Cerebroid.Api.Models;

public sealed record ScheduledMembershipBatchSummaryDto(
    Guid Id,
    Guid GroupId,
    Guid? SourceGroupId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ScheduledMembershipStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int TotalMembers,
    int PendingCount,
    int ActiveCount,
    int CompletedCount,
    int CancelledCount,
    int FailedCount,
    string? LastError);

public sealed record ScheduledMembershipBatchDetailDto(
    Guid Id,
    Guid GroupId,
    Guid? SourceGroupId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ScheduledMembershipStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? LastError,
    IReadOnlyList<ScheduledMembershipBatchMemberDto> Members);
