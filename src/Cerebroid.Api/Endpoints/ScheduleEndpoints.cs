using Cerebroid.Api.Data;
using Cerebroid.Api.Exceptions;
using Cerebroid.Api.Models;
using Cerebroid.Api.Services;
using Microsoft.Graph.Models.ODataErrors;

namespace Cerebroid.Api.Endpoints;

public static class ScheduleEndpoints
{
    public static IEndpointRouteBuilder MapScheduleEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/groups/{groupId:guid}/members/schedule", async (
            Guid groupId,
            ScheduleGroupMemberRequest request,
            ScheduledMembershipService schedules,
            CancellationToken ct) =>
        {
            try
            {
                var created = await schedules.ScheduleAsync(groupId, request, ct);
                return Results.Created($"/schedules/{created.Id}", created);
            }
            catch (GroupNotAllowedException ex)
            {
                return Results.Problem(
                    title: "Group not allowed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Request failed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        app.MapGet("/schedules", async (
            ScheduledMembershipStatus? status,
            Guid? groupId,
            Guid? userId,
            ScheduledMembershipService schedules,
            CancellationToken ct) =>
            Results.Ok(await schedules.ListAsync(status, groupId, userId, ct)));

        app.MapDelete("/schedules/{id:guid}/record", async (
            Guid id,
            ScheduledMembershipService schedules,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                if (await schedules.DeleteRecordAsync(id, ct))
                    return Results.NoContent();

                if (await batches.DeleteRecordAsync(id, ct))
                    return Results.NoContent();

                return Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Cannot delete",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status409Conflict);
            }
        });

        app.MapDelete("/schedules/batches/{id:guid}/record", async (
            Guid id,
            ScheduledMembershipService schedules,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                if (await batches.DeleteRecordAsync(id, ct))
                    return Results.NoContent();

                if (await schedules.DeleteRecordAsync(id, ct))
                    return Results.NoContent();

                return Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Cannot delete",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status409Conflict);
            }
        });

        app.MapGet("/schedules/{id:guid}", async (
            Guid id,
            ScheduledMembershipService schedules,
            CancellationToken ct) =>
        {
            var item = await schedules.GetAsync(id, ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        });

        app.MapPost("/groups/{groupId:guid}/members/schedule/bulk", async (
            Guid groupId,
            ScheduleBulkGroupMembersRequest request,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                var created = await batches.ScheduleBulkAsync(groupId, request, ct);
                return Results.Created($"/schedules/batches/{created.Id}", created);
            }
            catch (GroupNotAllowedException ex)
            {
                return Results.Problem(
                    title: "Group not allowed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        app.MapGet("/schedules/batches", async (
            ScheduledMembershipStatus? status,
            Guid? groupId,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
            Results.Ok(await batches.ListAsync(status, groupId, ct)));

        app.MapGet("/schedules/batches/{id:guid}", async (
            Guid id,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            var item = await batches.GetAsync(id, ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        });

        app.MapDelete("/schedules/batches/{id:guid}", async (
            Guid id,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                var item = await batches.CancelBatchAsync(id, ct);
                return item is null ? Results.NotFound() : Results.Ok(item);
            }
            catch (InvalidOperationException ex)
            {
                var status = ex.Message.StartsWith("Cannot cancel", StringComparison.Ordinal)
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status502BadGateway;
                return Results.Problem(
                    title: status == StatusCodes.Status409Conflict ? "Cannot cancel" : "Request failed",
                    detail: ex.Message,
                    statusCode: status);
            }
            catch (GroupNotAllowedException ex)
            {
                return Results.Problem(
                    title: "Group not allowed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        app.MapPost("/schedules/{id:guid}/end-soon", async (
            Guid id,
            ScheduledMembershipService schedules,
            CancellationToken ct) =>
        {
            try
            {
                var item = await schedules.EndSoonAsync(id, ct);
                return item is null ? Results.NotFound() : Results.Ok(item);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Cannot end schedule",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status409Conflict);
            }
        });

        app.MapPost("/schedules/batches/{id:guid}/end-soon", async (
            Guid id,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                var item = await batches.EndSoonAsync(id, ct);
                return item is null ? Results.NotFound() : Results.Ok(item);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Cannot end batch",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status409Conflict);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest);
            }
        });

        app.MapPost("/schedules/batches/{batchId:guid}/members/end-soon", async (
            Guid batchId,
            EndSoonMembersRequest request,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                var item = await batches.EndSoonMembersAsync(batchId, request.UserIds, ct);
                return item is null ? Results.NotFound() : Results.Ok(item);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Cannot end members",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status409Conflict);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest);
            }
        });

        app.MapDelete("/schedules/batches/{batchId:guid}/members/{userId:guid}", async (
            Guid batchId,
            Guid userId,
            ScheduledMembershipBatchService batches,
            CancellationToken ct) =>
        {
            try
            {
                var item = await batches.RemoveMemberAsync(batchId, userId, ct);
                return item is null ? Results.NotFound() : Results.Ok(item);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Cannot remove member",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status409Conflict);
            }
            catch (GroupNotAllowedException ex)
            {
                return Results.Problem(
                    title: "Group not allowed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        app.MapDelete("/schedules/{id:guid}", async (
            Guid id,
            ScheduledMembershipService schedules,
            CancellationToken ct) =>
        {
            try
            {
                var item = await schedules.CancelAsync(id, ct);
                return item is null ? Results.NotFound() : Results.Ok(item);
            }
            catch (InvalidOperationException ex)
            {
                var status = ex.Message.StartsWith("Cannot cancel", StringComparison.Ordinal)
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status502BadGateway;
                return Results.Problem(
                    title: status == StatusCodes.Status409Conflict ? "Cannot cancel" : "Request failed",
                    detail: ex.Message,
                    statusCode: status);
            }
            catch (GroupNotAllowedException ex)
            {
                return Results.Problem(
                    title: "Group not allowed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        return app;
    }
}
