using Cerebroid.Api.Models;

namespace Cerebroid.Api.Services;

internal static class ScheduleWindow
{
    public static (DateTimeOffset StartsAt, DateTimeOffset EndsAt) Resolve(ScheduleGroupMemberRequest request) =>
        Resolve(request.StartsAt, request.EndAt, request.EndsAt, request.DurationMinutes, request.Duration);

    public static (DateTimeOffset StartsAt, DateTimeOffset EndsAt) Resolve(ScheduleBulkGroupMembersRequest request) =>
        Resolve(request.StartsAt, request.EndAt, request.EndsAt, request.DurationMinutes, request.Duration);

    private static (DateTimeOffset StartsAt, DateTimeOffset EndsAt) Resolve(
        DateTimeOffset startsAt,
        DateTimeOffset? endAt,
        DateTimeOffset? endsAt,
        int? durationMinutes,
        int? duration)
    {
        var start = startsAt.ToUniversalTime();
        var end = endAt ?? endsAt;
        var minutes = durationMinutes ?? duration;

        if (end is not null && minutes is not null)
        {
            throw new ArgumentException(
                "Provide either endAt/endsAt or duration/durationMinutes, not both.");
        }

        if (end is not null)
        {
            var ends = end.Value.ToUniversalTime();
            if (ends <= start)
                throw new ArgumentException("EndsAt must be after StartsAt.");
            return (start, ends);
        }

        if (minutes is > 0)
            return (start, start.AddMinutes(minutes.Value));

        throw new ArgumentException(
            "Provide endAt (or endsAt) or duration (or durationMinutes) for when membership should end.");
    }
}
