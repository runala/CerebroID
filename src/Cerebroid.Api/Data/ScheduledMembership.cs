namespace Cerebroid.Api.Data;

public sealed class ScheduledMembership
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
    public string? UserDisplayName { get; set; }
    public string? UserPrincipalName { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public ScheduledMembershipStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AddedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public string? LastError { get; set; }
}
