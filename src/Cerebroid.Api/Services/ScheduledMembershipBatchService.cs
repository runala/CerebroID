using Cerebroid.Api.Data;
using Cerebroid.Api.Exceptions;
using Cerebroid.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Graph;
using Microsoft.Graph.Models;

namespace Cerebroid.Api.Services;

public sealed class ScheduledMembershipBatchService
{
    private readonly IDbContextFactory<CerebroidDbContext> _dbFactory;
    private readonly AllowedGroupsService _allowedGroups;
    private readonly GroupMembershipService _membership;
    private readonly GraphServiceClient _graph;
    private readonly ILogger<ScheduledMembershipBatchService> _logger;

    public ScheduledMembershipBatchService(
        IDbContextFactory<CerebroidDbContext> dbFactory,
        AllowedGroupsService allowedGroups,
        GroupMembershipService membership,
        GraphServiceClient graph,
        ILogger<ScheduledMembershipBatchService> logger)
    {
        _dbFactory = dbFactory;
        _allowedGroups = allowedGroups;
        _membership = membership;
        _graph = graph;
        _logger = logger;
    }

    public async Task<ScheduledMembershipBatchDetailDto> ScheduleBulkAsync(
        Guid groupId,
        ScheduleBulkGroupMembersRequest request,
        CancellationToken cancellationToken = default)
    {
        await _allowedGroups.EnsureAllowedAsync(groupId, cancellationToken);

        if (request.UserIds is not { Count: > 0 })
            throw new ArgumentException("At least one userId is required.");

        var distinctUserIds = request.UserIds.Distinct().ToList();
        var (startsAt, endsAt) = ScheduleWindow.Resolve(request);

        var members = new List<ScheduledMembershipBatchMember>();
        foreach (var userId in distinctUserIds)
        {
            var userIdString = userId.ToString();
            string? displayName = null;
            string? upn = null;
            try
            {
                var user = await _graph.Users[userIdString]
                    .GetAsync(
                        config => config.QueryParameters.Select = ["displayName", "userPrincipalName"],
                        cancellationToken);
                displayName = user?.DisplayName;
                upn = user?.UserPrincipalName;
            }
            catch
            {
                // Optional enrichment
            }

            members.Add(new ScheduledMembershipBatchMember
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                UserDisplayName = displayName,
                UserPrincipalName = upn,
                Status = ScheduledMembershipStatus.Pending
            });
        }

        var batch = new ScheduledMembershipBatch
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            SourceGroupId = request.SourceGroupId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = ScheduledMembershipStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow,
            Members = members
        };

        foreach (var m in members)
            m.BatchId = batch.Id;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        db.ScheduledMembershipBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created schedule batch {BatchId}: {MemberCount} members for group {GroupId} {StartsAt} -> {EndsAt}",
            batch.Id, members.Count, groupId, startsAt, endsAt);

        return ToDetailDto(batch);
    }

    public async Task<ScheduledMembershipBatchDetailDto?> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batch = await db.ScheduledMembershipBatches
            .AsNoTracking()
            .Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        return batch is null ? null : ToDetailDto(batch);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.ScheduledMembershipBatches.CountAsync(cancellationToken);
    }

    public async Task<int> CountByStatusAsync(
        ScheduledMembershipStatus status,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.ScheduledMembershipBatches.CountAsync(x => x.Status == status, cancellationToken);
    }

    public async Task<IReadOnlyList<ScheduledMembershipBatchSummaryDto>> ListAsync(
        ScheduledMembershipStatus? status,
        Guid? groupId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.ScheduledMembershipBatches.AsNoTracking().Include(x => x.Members).AsQueryable();

        if (groupId is not null)
            query = query.Where(x => x.GroupId == groupId);

        var batches = await query.ToListAsync(cancellationToken);

        if (status is not null)
            batches = batches.Where(x => x.Status == status).ToList();

        return batches
            .OrderByDescending(x => x.CreatedAt)
            .Select(ToSummaryDto)
            .ToList();
    }

    public async Task<ScheduledMembershipBatchDetailDto?> CancelBatchAsync(
        Guid batchId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batch = await db.ScheduledMembershipBatches
            .Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken);

        if (batch is null)
            return null;

        if (batch.Status is ScheduledMembershipStatus.Completed
            or ScheduledMembershipStatus.Cancelled
            or ScheduledMembershipStatus.Failed)
        {
            throw new InvalidOperationException($"Cannot cancel batch in status '{batch.Status}'.");
        }

        foreach (var member in batch.Members.Where(m => m.Status == ScheduledMembershipStatus.Active))
        {
            try
            {
                await _membership.RemoveMemberAsync(batch.GroupId, member.UserId, cancellationToken);
                member.RemovedAt = DateTimeOffset.UtcNow;
            }
            catch (Exception ex)
            {
                member.LastError = ex.Message;
                member.Status = ScheduledMembershipStatus.Failed;
                await db.SaveChangesAsync(cancellationToken);
                throw;
            }

            member.Status = ScheduledMembershipStatus.Cancelled;
        }

        foreach (var member in batch.Members.Where(m => m.Status == ScheduledMembershipStatus.Pending))
            member.Status = ScheduledMembershipStatus.Cancelled;

        batch.Status = ScheduledMembershipStatus.Cancelled;
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Cancelled schedule batch {BatchId}", batchId);
        return ToDetailDto(batch);
    }

    public async Task<bool> DeleteRecordAsync(Guid batchId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batch = await db.ScheduledMembershipBatches
            .Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken);

        if (batch is null)
            return false;

        if (batch.Status is ScheduledMembershipStatus.Pending or ScheduledMembershipStatus.Active)
        {
            throw new InvalidOperationException(
                $"Cannot delete batch in status '{batch.Status}'. Cancel it first, or wait until it completes.");
        }

        db.ScheduledMembershipBatches.Remove(batch);
        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Deleted schedule batch record {BatchId}", batchId);
        return true;
    }

    public async Task<ScheduledMembershipBatchMemberDto?> RemoveMemberAsync(
        Guid batchId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batch = await db.ScheduledMembershipBatches
            .Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken);

        if (batch is null)
            return null;

        if (batch.Status is ScheduledMembershipStatus.Completed or ScheduledMembershipStatus.Cancelled)
        {
            throw new InvalidOperationException($"Cannot remove members from batch in status '{batch.Status}'.");
        }

        var member = batch.Members.FirstOrDefault(m => m.UserId == userId);
        if (member is null)
            return null;

        if (member.Status is ScheduledMembershipStatus.Cancelled
            or ScheduledMembershipStatus.Completed
            or ScheduledMembershipStatus.Failed)
        {
            throw new InvalidOperationException($"Member is already in status '{member.Status}'.");
        }

        if (member.Status == ScheduledMembershipStatus.Active)
        {
            try
            {
                await _membership.RemoveMemberAsync(batch.GroupId, member.UserId, cancellationToken);
                member.RemovedAt = DateTimeOffset.UtcNow;
            }
            catch (Exception ex)
            {
                member.LastError = ex.Message;
                member.Status = ScheduledMembershipStatus.Failed;
                await db.SaveChangesAsync(cancellationToken);
                throw;
            }
        }

        member.Status = ScheduledMembershipStatus.Cancelled;
        await db.SaveChangesAsync(cancellationToken);
        await RefreshBatchStatusAsync(db, batch, cancellationToken);

        _logger.LogInformation("Removed user {UserId} from schedule batch {BatchId}", userId, batchId);
        return ToMemberDto(member);
    }

    public async Task<ScheduledMembershipBatchDetailDto?> EndSoonAsync(
        Guid batchId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batch = await db.ScheduledMembershipBatches
            .Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken);

        if (batch is null)
            return null;

        if (batch.Status is not (ScheduledMembershipStatus.Pending or ScheduledMembershipStatus.Active))
        {
            throw new InvalidOperationException(
                $"Cannot end batch in status '{batch.Status}'. Only Pending or Active are supported.");
        }

        batch.EndsAt = DateTimeOffset.UtcNow.AddMinutes(1);
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Batch {BatchId} end time set to {EndsAt}", batchId, batch.EndsAt);
        return ToDetailDto(batch);
    }

    public async Task<ScheduledMembershipBatchDetailDto?> EndSoonMembersAsync(
        Guid batchId,
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
            throw new ArgumentException("At least one userId is required.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batch = await db.ScheduledMembershipBatches
            .Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken);

        if (batch is null)
            return null;

        if (batch.Status is ScheduledMembershipStatus.Completed
            or ScheduledMembershipStatus.Cancelled
            or ScheduledMembershipStatus.Failed)
        {
            throw new InvalidOperationException($"Cannot end members on batch in status '{batch.Status}'.");
        }

        var endsAt = DateTimeOffset.UtcNow.AddMinutes(1);
        var idSet = userIds.ToHashSet();
        var updated = 0;

        foreach (var member in batch.Members.Where(m => idSet.Contains(m.UserId)))
        {
            if (member.Status is not (ScheduledMembershipStatus.Pending or ScheduledMembershipStatus.Active))
                continue;

            member.EndsAt = endsAt;
            updated++;
        }

        if (updated == 0)
            throw new ArgumentException("No Pending or Active members matched the given userIds.");

        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Batch {BatchId}: set end time to {EndsAt} for {Count} member(s)",
            batchId, endsAt, updated);

        return ToDetailDto(batch);
    }

    public async Task ProcessDueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var batches = await db.ScheduledMembershipBatches
            .Include(x => x.Members)
            .ToListAsync(cancellationToken);

        foreach (var batch in batches.Where(b =>
                     b.Status == ScheduledMembershipStatus.Pending && b.StartsAt <= now))
        {
            await TryStartBatchAsync(db, batch, cancellationToken);
        }

        foreach (var batch in batches.Where(b =>
                     b.Status is ScheduledMembershipStatus.Pending or ScheduledMembershipStatus.Active))
        {
            foreach (var member in batch.Members.Where(m => m.Status == ScheduledMembershipStatus.Active))
            {
                var effectiveEnd = member.EndsAt ?? batch.EndsAt;
                if (effectiveEnd <= now)
                    await TryCompleteMemberAsync(db, batch, member, cancellationToken);
            }

            await RefreshBatchStatusAsync(db, batch, cancellationToken);
        }
    }

    private async Task TryStartBatchAsync(
        CerebroidDbContext db,
        ScheduledMembershipBatch batch,
        CancellationToken cancellationToken)
    {
        batch.Status = ScheduledMembershipStatus.Active;
        batch.StartedAt = DateTimeOffset.UtcNow;

        foreach (var member in batch.Members.Where(m => m.Status == ScheduledMembershipStatus.Pending))
        {
            try
            {
                await _membership.AddMemberByIdAsync(
                    batch.GroupId,
                    member.UserId.ToString(),
                    cancellationToken);
                member.Status = ScheduledMembershipStatus.Active;
                member.AddedAt = DateTimeOffset.UtcNow;
                member.LastError = null;
            }
            catch (GroupNotAllowedException ex)
            {
                member.Status = ScheduledMembershipStatus.Failed;
                member.LastError = ex.Message;
            }
            catch (Exception ex)
            {
                member.Status = ScheduledMembershipStatus.Failed;
                member.LastError = ex.Message;
                _logger.LogError(ex, "Batch {BatchId} failed to add user {UserId}", batch.Id, member.UserId);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Started schedule batch {BatchId}", batch.Id);
    }

    private async Task TryCompleteMemberAsync(
        CerebroidDbContext db,
        ScheduledMembershipBatch batch,
        ScheduledMembershipBatchMember member,
        CancellationToken cancellationToken)
    {
        try
        {
            await _membership.RemoveMemberAsync(batch.GroupId, member.UserId, cancellationToken);
            member.Status = ScheduledMembershipStatus.Completed;
            member.RemovedAt = DateTimeOffset.UtcNow;
            member.LastError = null;
            _logger.LogInformation(
                "Completed batch {BatchId} member {UserId}",
                batch.Id,
                member.UserId);
        }
        catch (Exception ex)
        {
            member.LastError = ex.Message;
            _logger.LogError(ex, "Batch {BatchId} failed to remove user {UserId}", batch.Id, member.UserId);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task RefreshBatchStatusAsync(
        CerebroidDbContext db,
        ScheduledMembershipBatch batch,
        CancellationToken cancellationToken)
    {
        if (batch.Members.All(m => m.Status is ScheduledMembershipStatus.Cancelled or ScheduledMembershipStatus.Failed))
            batch.Status = ScheduledMembershipStatus.Cancelled;
        else if (batch.Members.All(m => m.Status is ScheduledMembershipStatus.Completed
                                         or ScheduledMembershipStatus.Cancelled
                                         or ScheduledMembershipStatus.Failed))
            batch.Status = ScheduledMembershipStatus.Completed;
        else if (batch.Members.Any(m => m.Status == ScheduledMembershipStatus.Failed)
                 && batch.Members.All(m => m.Status is ScheduledMembershipStatus.Failed
                     or ScheduledMembershipStatus.Cancelled
                     or ScheduledMembershipStatus.Completed))
            batch.Status = ScheduledMembershipStatus.Failed;

        await db.SaveChangesAsync(cancellationToken);
    }

    private static ScheduledMembershipBatchMemberDto ToMemberDto(ScheduledMembershipBatchMember entity) =>
        new(
            entity.Id,
            entity.UserId,
            entity.UserDisplayName,
            entity.UserPrincipalName,
            entity.Status,
            entity.EndsAt,
            entity.AddedAt,
            entity.RemovedAt,
            entity.LastError);

    private static ScheduledMembershipBatchSummaryDto ToSummaryDto(ScheduledMembershipBatch batch) =>
        new(
            batch.Id,
            batch.GroupId,
            batch.SourceGroupId,
            batch.StartsAt,
            batch.EndsAt,
            batch.Status,
            batch.CreatedAt,
            batch.StartedAt,
            batch.CompletedAt,
            batch.Members.Count,
            batch.Members.Count(m => m.Status == ScheduledMembershipStatus.Pending),
            batch.Members.Count(m => m.Status == ScheduledMembershipStatus.Active),
            batch.Members.Count(m => m.Status == ScheduledMembershipStatus.Completed),
            batch.Members.Count(m => m.Status == ScheduledMembershipStatus.Cancelled),
            batch.Members.Count(m => m.Status == ScheduledMembershipStatus.Failed),
            batch.LastError);

    private static ScheduledMembershipBatchDetailDto ToDetailDto(ScheduledMembershipBatch batch) =>
        new(
            batch.Id,
            batch.GroupId,
            batch.SourceGroupId,
            batch.StartsAt,
            batch.EndsAt,
            batch.Status,
            batch.CreatedAt,
            batch.StartedAt,
            batch.CompletedAt,
            batch.LastError,
            batch.Members
                .OrderBy(m => m.UserDisplayName ?? m.UserPrincipalName ?? m.UserId.ToString())
                .Select(ToMemberDto)
                .ToList());
}
