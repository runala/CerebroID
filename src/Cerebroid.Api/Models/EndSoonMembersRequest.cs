namespace Cerebroid.Api.Models;

public sealed class EndSoonMembersRequest
{
    public List<Guid> UserIds { get; set; } = [];
}
