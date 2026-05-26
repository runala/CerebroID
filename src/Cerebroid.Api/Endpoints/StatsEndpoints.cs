using Cerebroid.Api.Data;
using Cerebroid.Api.Models;
using Cerebroid.Api.Services;
using Microsoft.Graph.Models.ODataErrors;

namespace Cerebroid.Api.Endpoints;

public static class StatsEndpoints
{
    public static IEndpointRouteBuilder MapStatsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/stats", async (
            AllowedGroupsService allowedGroups,
            EligibleUsersService eligibleUsers,
            ScheduledMembershipService schedules,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                var groupsCount = await allowedGroups.GetCountAsync(ct);
                var usersCount = await eligibleUsers.GetCountAsync(ct);
                var singleSchedulesCount = await schedules.CountAsync(ct);
                var scheduleBatchesCount = await batches.CountAsync(ct);

                var pendingSingles = await schedules.CountByStatusAsync(ScheduledMembershipStatus.Pending, ct);
                var pendingBatches = await batches.CountByStatusAsync(ScheduledMembershipStatus.Pending, ct);
                var activeSingles = await schedules.CountByStatusAsync(ScheduledMembershipStatus.Active, ct);
                var activeBatches = await batches.CountByStatusAsync(ScheduledMembershipStatus.Active, ct);
                var failedSingles = await schedules.CountByStatusAsync(ScheduledMembershipStatus.Failed, ct);
                var failedBatches = await batches.CountByStatusAsync(ScheduledMembershipStatus.Failed, ct);

                return Results.Ok(new DashboardStatsDto(
                    groupsCount,
                    usersCount,
                    singleSchedulesCount,
                    scheduleBatchesCount,
                    pendingSingles + pendingBatches,
                    activeSingles + activeBatches,
                    failedSingles + failedBatches));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Configuration or Graph error",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        return app;
    }
}
