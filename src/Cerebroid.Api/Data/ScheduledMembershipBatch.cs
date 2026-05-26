namespace Cerebroid.Api.Data;

public sealed class ScheduledMembershipBatch
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    /// <summary>Optional: group members were picked from (UI metadata only).</summary>
    public Guid? SourceGroupId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public ScheduledMembershipStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? LastError { get; set; }

    public List<ScheduledMembershipBatchMember> Members { get; set; } = [];
}
