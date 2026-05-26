using Cerebroid.Api.Configuration;
using Cerebroid.Api.Exceptions;
using Cerebroid.Api.Models;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;

namespace Cerebroid.Api.Services;

public sealed class AllowedGroupsService
{
    private readonly GraphServiceClient _graph;
    private readonly GraphOptions _options;
    private readonly ILogger<AllowedGroupsService> _logger;

    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private IReadOnlySet<Guid>? _allowedIds;
    private IReadOnlyList<AllowedGroupDto>? _allowedGroups;
    private DateTimeOffset _cacheExpires = DateTimeOffset.MinValue;

    public AllowedGroupsService(
        GraphServiceClient graph,
        IOptions<GraphOptions> options,
        ILogger<AllowedGroupsService> logger)
    {
        _graph = graph;
        _options = options.Value;
        _logger = logger;
    }

    public void InvalidateCache()
    {
        _allowedIds = null;
        _allowedGroups = null;
        _cacheExpires = DateTimeOffset.MinValue;
    }

    public async Task<IReadOnlyList<AllowedGroupDto>> GetAllowedGroupsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureCacheAsync(cancellationToken);
        return _allowedGroups!;
    }

    public async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        await EnsureCacheAsync(cancellationToken);
        return _allowedGroups!.Count;
    }

    public async Task EnsureAllowedAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        await EnsureCacheAsync(cancellationToken);
        if (!_allowedIds!.Contains(groupId))
            throw new GroupNotAllowedException(groupId);
    }

    private async Task EnsureCacheAsync(CancellationToken cancellationToken)
    {
        if (_allowedGroups is not null && DateTimeOffset.UtcNow < _cacheExpires)
            return;

        await _cacheLock.WaitAsync(cancellationToken);
        try
        {
            if (_allowedGroups is not null && DateTimeOffset.UtcNow < _cacheExpires)
                return;

            var byGroupId = new Dictionary<Guid, AllowedGroupDto>();

            var servicePrincipal = await _graph.ServicePrincipalsWithAppId(_options.ClientId)
                .GetAsync(config => config.QueryParameters.Select = ["id"], cancellationToken);

            if (string.IsNullOrEmpty(servicePrincipal?.Id))
                throw new InvalidOperationException(
                    $"Service principal for app '{_options.ClientId}' was not found. Ensure the app is registered and has an enterprise application.");

            var spId = servicePrincipal.Id;
            var page = await _graph.ServicePrincipals[spId]
                .AppRoleAssignedTo
                .GetAsync(cancellationToken: cancellationToken);

            while (page?.Value is not null)
            {
                foreach (var assignment in page.Value.Where(a => a.PrincipalType == "Group"))
                {
                    if (assignment.PrincipalId is not Guid groupId)
                        continue;

                    if (!byGroupId.ContainsKey(groupId))
                    {
                        byGroupId[groupId] = new AllowedGroupDto(
                            groupId,
                            assignment.PrincipalDisplayName,
                            assignment.AppRoleId);
                    }
                }

                if (string.IsNullOrEmpty(page.OdataNextLink))
                    break;

                page = await _graph.ServicePrincipals[spId]
                    .AppRoleAssignedTo
                    .WithUrl(page.OdataNextLink)
                    .GetAsync(cancellationToken: cancellationToken);
            }

            _allowedGroups = byGroupId.Values.OrderBy(g => g.DisplayName).ToList();
            _allowedIds = _allowedGroups.Select(g => g.GroupId).ToHashSet();
            _cacheExpires = DateTimeOffset.UtcNow.AddMinutes(_options.AllowedGroupsCacheMinutes);

            _logger.LogInformation("Refreshed allowed groups cache: {Count} groups", _allowedGroups.Count);
        }
        finally
        {
            _cacheLock.Release();
        }
    }
}
