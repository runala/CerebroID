namespace Cerebroid.Api.Data;

public sealed class ScheduledMembershipBatchMember
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public ScheduledMembershipBatch Batch { get; set; } = null!;
    public Guid UserId { get; set; }
    public string? UserDisplayName { get; set; }
    public string? UserPrincipalName { get; set; }
    public ScheduledMembershipStatus Status { get; set; }
    /// <summary>When set, overrides the batch end time for removing this member.</summary>
    public DateTimeOffset? EndsAt { get; set; }
    public DateTimeOffset? AddedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public string? LastError { get; set; }
}
