namespace Cerebroid.Api.Models;

public sealed record DashboardStatsDto(
    int AllowedGroupsCount,
    int EligibleUsersCount,
    int SingleSchedulesCount,
    int ScheduleBatchesCount,
    int PendingSchedulesCount,
    int ActiveSchedulesCount,
    int FailedSchedulesCount)
{
    public int TotalSchedulesCount => SingleSchedulesCount + ScheduleBatchesCount;

    public int InFlightSchedulesCount => PendingSchedulesCount + ActiveSchedulesCount;
}
