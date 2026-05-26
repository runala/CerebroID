using Cerebroid.Api.Models;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Models.ODataErrors;

namespace Cerebroid.Api.Services;

public sealed class GroupMembershipService
{
    private readonly GraphServiceClient _graph;
    private readonly AllowedGroupsService _allowedGroups;
    private readonly ILogger<GroupMembershipService> _logger;

    public GroupMembershipService(
        GraphServiceClient graph,
        AllowedGroupsService allowedGroups,
        ILogger<GroupMembershipService> logger)
    {
        _graph = graph;
        _allowedGroups = allowedGroups;
        _logger = logger;
    }

    public async Task<IReadOnlyList<GroupMemberDto>> ListMembersAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        await _allowedGroups.EnsureAllowedAsync(groupId, cancellationToken);

        var members = new List<GroupMemberDto>();
        var page = await _graph.Groups[groupId.ToString()]
            .Members
            .GetAsync(config =>
            {
                config.QueryParameters.Select = ["id", "displayName", "userPrincipalName"];
            }, cancellationToken);

        while (page?.Value is not null)
        {
            foreach (var member in page.Value.OfType<User>())
            {
                if (member.Id is null)
                    continue;

                members.Add(new GroupMemberDto(
                    member.Id,
                    member.DisplayName,
                    member.UserPrincipalName));
            }

            if (string.IsNullOrEmpty(page.OdataNextLink))
                break;

            page = await _graph.Groups[groupId.ToString()]
                .Members
                .WithUrl(page.OdataNextLink)
                .GetAsync(cancellationToken: cancellationToken);
        }

        return members;
    }

    public async Task AddMemberAsync(
        Guid groupId,
        AddGroupMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = await ResolveUserIdAsync(request, cancellationToken);
        await AddMemberByIdAsync(groupId, userId, cancellationToken);
    }

    public async Task<string> ResolveUserIdAsync(
        AddGroupMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(request.UserId))
            return request.UserId.Trim();

        if (string.IsNullOrWhiteSpace(request.UserPrincipalName))
            throw new ArgumentException("Either userId or userPrincipalName must be provided.");

        try
        {
            var user = await _graph.Users[request.UserPrincipalName.Trim()]
                .GetAsync(config => config.QueryParameters.Select = ["id", "displayName", "userPrincipalName"], cancellationToken);

            if (user?.Id is null)
                throw new InvalidOperationException($"User '{request.UserPrincipalName}' was not found.");

            return user.Id;
        }
        catch (ODataError ex) when (ex.ResponseStatusCode == 404)
        {
            throw new InvalidOperationException($"User '{request.UserPrincipalName}' was not found.", ex);
        }
    }

    public async Task AddMemberByIdAsync(
        Guid groupId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        await _allowedGroups.EnsureAllowedAsync(groupId, cancellationToken);
        var reference = new ReferenceCreate
        {
            OdataId = $"https://graph.microsoft.com/v1.0/directoryObjects/{userId}"
        };

        try
        {
            await _graph.Groups[groupId.ToString()]
                .Members
                .Ref
                .PostAsync(reference, cancellationToken: cancellationToken);

            _logger.LogInformation("Added user {UserId} to group {GroupId}", userId, groupId);
        }
        catch (ODataError ex)
        {
            throw MapODataError(ex);
        }
    }

    public async Task RemoveMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await _allowedGroups.EnsureAllowedAsync(groupId, cancellationToken);

        try
        {
            await _graph.Groups[groupId.ToString()]
                .Members[userId.ToString()]
                .Ref
                .DeleteAsync(cancellationToken: cancellationToken);

            _logger.LogInformation("Removed user {UserId} from group {GroupId}", userId, groupId);
        }
        catch (ODataError ex)
        {
            throw MapODataError(ex);
        }
    }

    private static Exception MapODataError(ODataError ex)
    {
        var code = ex.Error?.Code ?? "GraphError";
        var message = ex.Error?.Message ?? ex.Message;
        return new InvalidOperationException($"{code}: {message}", ex);
    }
}
