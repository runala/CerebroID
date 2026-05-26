using Cerebroid.Api.Configuration;
using Cerebroid.Api.Models;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;

namespace Cerebroid.Api.Services;

public sealed class EligibleUsersService
{
    private readonly GraphServiceClient _graph;
    private readonly GraphOptions _options;
    private readonly AllowedGroupsService _allowedGroups;
    private readonly ILogger<EligibleUsersService> _logger;

    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private IReadOnlyList<EligibleUserDto>? _cachedUsers;
    private Dictionary<Guid, EligibleUserDto>? _cachedByUserId;
    private DateTimeOffset _cacheExpires = DateTimeOffset.MinValue;

    public EligibleUsersService(
        GraphServiceClient graph,
        IOptions<GraphOptions> options,
        AllowedGroupsService allowedGroups,
        ILogger<EligibleUsersService> logger)
    {
        _graph = graph;
        _options = options.Value;
        _allowedGroups = allowedGroups;
        _logger = logger;
    }

    public void InvalidateCache()
    {
        _cachedUsers = null;
        _cachedByUserId = null;
        _cacheExpires = DateTimeOffset.MinValue;
    }

    public async Task<IReadOnlyList<EligibleUserDto>> ListEligibleUsersAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureCacheAsync(cancellationToken);
        return _cachedUsers!;
    }

    public async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        await EnsureCacheAsync(cancellationToken);
        return _cachedUsers!.Count;
    }

    public async Task<EligibleUserDto?> GetEligibleUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await EnsureCacheAsync(cancellationToken);
        return _cachedByUserId!.GetValueOrDefault(userId);
    }

    public async Task<IReadOnlyList<EligibleUserDto>> SearchAsync(
        string query,
        int limit = 15,
        CancellationToken cancellationToken = default)
    {
        var q = query.Trim();
        if (q.Length < 2)
            return [];

        if (limit is < 1 or > 50)
            limit = 15;

        await EnsureCacheAsync(cancellationToken);

        return _cachedUsers!
            .Where(u =>
                (u.UserPrincipalName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (u.DisplayName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderByDescending(u =>
                u.UserPrincipalName?.StartsWith(q, StringComparison.OrdinalIgnoreCase) ?? false)
            .ThenByDescending(u =>
                u.DisplayName?.StartsWith(q, StringComparison.OrdinalIgnoreCase) ?? false)
            .ThenBy(u => u.DisplayName ?? u.UserPrincipalName ?? u.UserId.ToString())
            .Take(limit)
            .Select(u => new EligibleUserDto(u.UserId, u.DisplayName, u.UserPrincipalName, []))
            .ToList();
    }

    private async Task EnsureCacheAsync(CancellationToken cancellationToken)
    {
        if (_cachedUsers is not null && DateTimeOffset.UtcNow < _cacheExpires)
            return;

        await _cacheLock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedUsers is not null && DateTimeOffset.UtcNow < _cacheExpires)
                return;

            var userRoleId = await ResolveUserAppRoleIdAsync(cancellationToken);
            var directAssignees = await GetDirectUserAssigneesAsync(userRoleId, cancellationToken);
            var userRoleGroups = await GetUserRoleGroupsAsync(userRoleId, cancellationToken);

            var byUserId = new Dictionary<Guid, (User user, List<UserGroupMembershipDto> groups)>();

            foreach (var (groupId, groupDisplayName) in userRoleGroups)
            {
                await foreach (var user in EnumerateGroupUsersAsync(groupId, cancellationToken))
                {
                    if (user.Id is null || !Guid.TryParse(user.Id, out var uid))
                        continue;

                    if (directAssignees.Contains(uid))
                        continue;

                    if (!byUserId.TryGetValue(uid, out var entry))
                    {
                        entry = (user, []);
                        byUserId[uid] = entry;
                    }

                    entry.groups.Add(new UserGroupMembershipDto(groupId, groupDisplayName));
                }
            }

            _cachedUsers = byUserId.Values
                .Select(e => new EligibleUserDto(
                    Guid.Parse(e.user.Id!),
                    e.user.DisplayName,
                    e.user.UserPrincipalName,
                    e.groups.OrderBy(g => g.GroupDisplayName).ToList()))
                .OrderBy(u => u.DisplayName ?? u.UserPrincipalName)
                .ToList();

            _cachedByUserId = _cachedUsers.ToDictionary(u => u.UserId);
            _cacheExpires = DateTimeOffset.UtcNow.AddMinutes(_options.AllowedGroupsCacheMinutes);

            _logger.LogInformation(
                "Refreshed eligible users cache: {Count} users ({Excluded} direct assignments excluded)",
                _cachedUsers.Count,
                directAssignees.Count);
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    private async Task<Guid> ResolveUserAppRoleIdAsync(CancellationToken cancellationToken)
    {
        var application = await _graph.ApplicationsWithAppId(_options.ClientId)
            .GetAsync(config =>
            {
                config.QueryParameters.Select = ["appRoles"];
            }, cancellationToken);

        var roleName = _options.UserAppRoleValue;
        var role = application?.AppRoles?
            .FirstOrDefault(r =>
                string.Equals(r.Value, roleName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(r.DisplayName, roleName, StringComparison.OrdinalIgnoreCase));

        if (role?.Id is null)
        {
            throw new InvalidOperationException(
                $"App role '{roleName}' was not found on application '{_options.ClientId}'. " +
                "Define it under App registrations → App roles and set Graph:UserAppRoleValue if needed.");
        }

        return role.Id.Value;
    }

    private async Task<HashSet<Guid>> GetDirectUserAssigneesAsync(
        Guid userRoleId,
        CancellationToken cancellationToken)
    {
        var direct = new HashSet<Guid>();

        await foreach (var assignment in EnumerateAppRoleAssignmentsAsync(cancellationToken))
        {
            if (assignment.PrincipalType != "User")
                continue;

            if (assignment.AppRoleId != userRoleId)
                continue;

            if (assignment.PrincipalId is Guid userId)
                direct.Add(userId);
        }

        return direct;
    }

    private async Task<IReadOnlyList<(Guid GroupId, string? DisplayName)>> GetUserRoleGroupsAsync(
        Guid userRoleId,
        CancellationToken cancellationToken)
    {
        var allowed = (await _allowedGroups.GetAllowedGroupsAsync(cancellationToken))
            .Select(g => g.GroupId)
            .ToHashSet();

        var groups = new List<(Guid, string?)>();

        await foreach (var assignment in EnumerateAppRoleAssignmentsAsync(cancellationToken))
        {
            if (assignment.PrincipalType != "Group")
                continue;

            if (assignment.AppRoleId != userRoleId)
                continue;

            if (assignment.PrincipalId is not Guid groupId)
                continue;

            if (!allowed.Contains(groupId))
                continue;

            if (!groups.Any(g => g.Item1 == groupId))
                groups.Add((groupId, assignment.PrincipalDisplayName));
        }

        return groups;
    }

    private async IAsyncEnumerable<AppRoleAssignment> EnumerateAppRoleAssignmentsAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var servicePrincipal = await _graph.ServicePrincipalsWithAppId(_options.ClientId)
            .GetAsync(config => config.QueryParameters.Select = ["id"], cancellationToken);

        if (string.IsNullOrEmpty(servicePrincipal?.Id))
        {
            throw new InvalidOperationException(
                $"Service principal for app '{_options.ClientId}' was not found.");
        }

        var page = await _graph.ServicePrincipals[servicePrincipal.Id]
            .AppRoleAssignedTo
            .GetAsync(cancellationToken: cancellationToken);

        while (page?.Value is not null)
        {
            foreach (var assignment in page.Value)
                yield return assignment;

            if (string.IsNullOrEmpty(page.OdataNextLink))
                yield break;

            page = await _graph.ServicePrincipals[servicePrincipal.Id]
                .AppRoleAssignedTo
                .WithUrl(page.OdataNextLink)
                .GetAsync(cancellationToken: cancellationToken);
        }
    }

    private async IAsyncEnumerable<User> EnumerateGroupUsersAsync(
        Guid groupId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var page = await _graph.Groups[groupId.ToString()]
            .Members
            .GetAsync(config =>
            {
                config.QueryParameters.Select = ["id", "displayName", "userPrincipalName"];
            }, cancellationToken);

        while (page?.Value is not null)
        {
            foreach (var member in page.Value.OfType<User>())
                yield return member;

            if (string.IsNullOrEmpty(page.OdataNextLink))
                yield break;

            page = await _graph.Groups[groupId.ToString()]
                .Members
                .WithUrl(page.OdataNextLink)
                .GetAsync(cancellationToken: cancellationToken);
        }
    }
}
