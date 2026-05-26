using Cerebroid.Api.Data;
using Cerebroid.Api.Exceptions;
using Cerebroid.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Graph;
using Microsoft.Graph.Models;

namespace Cerebroid.Api.Services;

public sealed class ScheduledMembershipService
{
    private readonly IDbContextFactory<CerebroidDbContext> _dbFactory;
    private readonly AllowedGroupsService _allowedGroups;
    private readonly GroupMembershipService _membership;
    private readonly GraphServiceClient _graph;
    private readonly ILogger<ScheduledMembershipService> _logger;

    public ScheduledMembershipService(
        IDbContextFactory<CerebroidDbContext> dbFactory,
        AllowedGroupsService allowedGroups,
        GroupMembershipService membership,
        GraphServiceClient graph,
        ILogger<ScheduledMembershipService> logger)
    {
        _dbFactory = dbFactory;
        _allowedGroups = allowedGroups;
        _membership = membership;
        _graph = graph;
        _logger = logger;
    }

    public async Task<ScheduledMembershipDto> ScheduleAsync(
        Guid groupId,
        ScheduleGroupMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        await _allowedGroups.EnsureAllowedAsync(groupId, cancellationToken);

        var (startsAt, endsAt) = ScheduleWindow.Resolve(request);

        var addRequest = new AddGroupMemberRequest
        {
            UserId = request.UserId,
            UserPrincipalName = request.UserPrincipalName
        };
        var userIdString = await _membership.ResolveUserIdAsync(addRequest, cancellationToken);
        if (!Guid.TryParse(userIdString, out var userId))
            throw new ArgumentException("Resolved user id is not a valid GUID.");

        string? displayName = null;
        string? upn = request.UserPrincipalName;
        try
        {
            var user = await _graph.Users[userIdString]
                .GetAsync(config => config.QueryParameters.Select = ["displayName", "userPrincipalName"], cancellationToken);
            displayName = user?.DisplayName;
            upn ??= user?.UserPrincipalName;
        }
        catch
        {
            // Optional enrichment only
        }

        var entity = new ScheduledMembership
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            UserId = userId,
            UserDisplayName = displayName,
            UserPrincipalName = upn,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = ScheduledMembershipStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        db.ScheduledMemberships.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Scheduled temp membership {ScheduleId}: user {UserId} group {GroupId} {StartsAt} -> {EndsAt}",
            entity.Id, userId, groupId, startsAt, endsAt);

        return ToDto(entity);
    }

    public async Task<ScheduledMembershipDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ScheduledMemberships.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.ScheduledMemberships.CountAsync(cancellationToken);
    }

    public async Task<int> CountByStatusAsync(
        ScheduledMembershipStatus status,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.ScheduledMemberships.CountAsync(x => x.Status == status, cancellationToken);
    }

    public async Task<IReadOnlyList<ScheduledMembershipDto>> ListAsync(
        ScheduledMembershipStatus? status,
        Guid? groupId,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.ScheduledMemberships.AsNoTracking().AsQueryable();

        if (groupId is not null)
            query = query.Where(x => x.GroupId == groupId);
        if (userId is not null)
            query = query.Where(x => x.UserId == userId);

        var items = await query.ToListAsync(cancellationToken);

        if (status is not null)
            items = items.Where(x => x.Status == status).ToList();

        return items
            .OrderBy(x => x.StartsAt)
            .Select(ToDto)
            .ToList();
    }

    public async Task<ScheduledMembershipDto?> EndSoonAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ScheduledMemberships.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
            return null;

        if (entity.Status is not (ScheduledMembershipStatus.Pending or ScheduledMembershipStatus.Active))
        {
            throw new InvalidOperationException(
                $"Cannot end schedule in status '{entity.Status}'. Only Pending or Active are supported.");
        }

        entity.EndsAt = DateTimeOffset.UtcNow.AddMinutes(1);
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Schedule {ScheduleId} end time set to {EndsAt}", id, entity.EndsAt);
        return ToDto(entity);
    }

    public async Task<ScheduledMembershipDto?> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ScheduledMemberships.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
            return null;

        if (entity.Status is ScheduledMembershipStatus.Completed
            or ScheduledMembershipStatus.Cancelled
            or ScheduledMembershipStatus.Failed)
        {
            throw new InvalidOperationException($"Cannot cancel schedule in status '{entity.Status}'.");
        }

        if (entity.Status == ScheduledMembershipStatus.Active)
        {
            try
            {
                await _membership.RemoveMemberAsync(entity.GroupId, entity.UserId, cancellationToken);
                entity.RemovedAt = DateTimeOffset.UtcNow;
            }
            catch (Exception ex)
            {
                entity.LastError = ex.Message;
                entity.Status = ScheduledMembershipStatus.Failed;
                await db.SaveChangesAsync(cancellationToken);
                throw;
            }
        }

        entity.Status = ScheduledMembershipStatus.Cancelled;
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Cancelled schedule {ScheduleId}", id);
        return ToDto(entity);
    }

    public async Task<bool> DeleteRecordAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ScheduledMemberships.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
            return false;

        if (entity.Status is ScheduledMembershipStatus.Pending or ScheduledMembershipStatus.Active)
        {
            throw new InvalidOperationException(
                $"Cannot delete schedule in status '{entity.Status}'. Cancel it first, or wait until it completes.");
        }

        db.ScheduledMemberships.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Deleted schedule record {ScheduleId}", id);
        return true;
    }

    public async Task ProcessDueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var all = await db.ScheduledMemberships.ToListAsync(cancellationToken);

        var toAdd = all
            .Where(x => x.Status == ScheduledMembershipStatus.Pending && x.StartsAt <= now)
            .ToList();

        foreach (var item in toAdd)
            await TryActivateAsync(db, item, cancellationToken);

        var toRemove = all
            .Where(x => x.Status == ScheduledMembershipStatus.Active && x.EndsAt <= now)
            .ToList();

        foreach (var item in toRemove)
            await TryCompleteAsync(db, item, cancellationToken);
    }

    private async Task TryActivateAsync(
        CerebroidDbContext db,
        ScheduledMembership item,
        CancellationToken cancellationToken)
    {
        try
        {
            await _membership.AddMemberByIdAsync(item.GroupId, item.UserId.ToString(), cancellationToken);
            item.Status = ScheduledMembershipStatus.Active;
            item.AddedAt = DateTimeOffset.UtcNow;
            item.LastError = null;
            _logger.LogInformation("Activated schedule {ScheduleId}", item.Id);
        }
        catch (GroupNotAllowedException ex)
        {
            item.Status = ScheduledMembershipStatus.Failed;
            item.LastError = ex.Message;
            _logger.LogWarning(ex, "Schedule {ScheduleId} failed on add (group not allowed)", item.Id);
        }
        catch (Exception ex)
        {
            item.Status = ScheduledMembershipStatus.Failed;
            item.LastError = ex.Message;
            _logger.LogError(ex, "Schedule {ScheduleId} failed on add", item.Id);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task TryCompleteAsync(
        CerebroidDbContext db,
        ScheduledMembership item,
        CancellationToken cancellationToken)
    {
        try
        {
            await _membership.RemoveMemberAsync(item.GroupId, item.UserId, cancellationToken);
            item.Status = ScheduledMembershipStatus.Completed;
            item.RemovedAt = DateTimeOffset.UtcNow;
            item.LastError = null;
            _logger.LogInformation("Completed schedule {ScheduleId}", item.Id);
        }
        catch (Exception ex)
        {
            item.LastError = ex.Message;
            _logger.LogError(ex, "Schedule {ScheduleId} failed on remove; will retry", item.Id);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static ScheduledMembershipDto ToDto(ScheduledMembership entity) =>
        new(
            entity.Id,
            entity.GroupId,
            entity.UserId,
            entity.UserDisplayName,
            entity.UserPrincipalName,
            entity.StartsAt,
            entity.EndsAt,
            entity.Status,
            entity.CreatedAt,
            entity.AddedAt,
            entity.RemovedAt,
            entity.LastError);
}
