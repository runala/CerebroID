using System.Text.Json.Serialization;

namespace Cerebroid.Api.Models;

public sealed class ScheduleGroupMemberRequest
{
    public Guid GroupId { get; set; }

    public string? UserId { get; set; }
    public string? UserPrincipalName { get; set; }

    /// <summary>UTC time when the user should be added to the group.</summary>
    public DateTimeOffset StartsAt { get; set; }

    /// <summary>UTC time when the user should be removed. Use this or <see cref="DurationMinutes"/> / <see cref="Duration"/>, not both.</summary>
    [JsonPropertyName("endAt")]
    public DateTimeOffset? EndAt { get; set; }

    /// <summary>Same as <see cref="EndAt"/> (alternate JSON name).</summary>
    [JsonPropertyName("endsAt")]
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>Membership length in minutes from <see cref="StartsAt"/>. Use this or <see cref="EndAt"/>, not both.</summary>
    public int? DurationMinutes { get; set; }

    /// <summary>Same as <see cref="DurationMinutes"/> (alternate JSON name).</summary>
    [JsonPropertyName("duration")]
    public int? Duration { get; set; }
}
