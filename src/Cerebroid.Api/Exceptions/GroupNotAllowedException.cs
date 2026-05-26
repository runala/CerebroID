namespace Cerebroid.Api.Exceptions;

public sealed class GroupNotAllowedException(Guid groupId)
    : Exception($"Group '{groupId}' is not in the allowed set (no app role assignment on this application).")
{
    public Guid GroupId { get; } = groupId;
}
