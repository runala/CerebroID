using System.Text.Json.Serialization;

namespace Cerebroid.Api.Models;

public sealed class ScheduleBulkGroupMembersRequest
{
    public Guid GroupId { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    [JsonPropertyName("endAt")]
    public DateTimeOffset? EndAt { get; set; }

    [JsonPropertyName("endsAt")]
    public DateTimeOffset? EndsAt { get; set; }

    public int? DurationMinutes { get; set; }

    [JsonPropertyName("duration")]
    public int? Duration { get; set; }

    public List<Guid> UserIds { get; set; } = [];

    /// <summary>Optional metadata: group members were selected from.</summary>
    public Guid? SourceGroupId { get; set; }
}
