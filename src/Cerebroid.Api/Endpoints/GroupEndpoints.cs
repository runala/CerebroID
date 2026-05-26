using Cerebroid.Api.Exceptions;
using Cerebroid.Api.Models;
using Cerebroid.Api.Services;
using Microsoft.Graph.Models.ODataErrors;

namespace Cerebroid.Api.Endpoints;

public static class GroupEndpoints
{
    public static IEndpointRouteBuilder MapGroupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", (IConfiguration config) =>
        {
            var tenantId = config["Graph:TenantId"];
            var clientId = config["Graph:ClientId"];
            var hasSecret = !string.IsNullOrWhiteSpace(config["Graph:ClientSecret"]);

            if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId) || !hasSecret)
            {
                return Results.Problem(
                    title: "Configuration incomplete",
                    detail: "Set Graph:TenantId, Graph:ClientId, and Graph:ClientSecret.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Ok(new { status = "healthy" });
        });

        app.MapGet("/groups", async (AllowedGroupsService allowedGroups, CancellationToken ct) =>
            Results.Ok(await allowedGroups.GetAllowedGroupsAsync(ct)));

        app.MapPost("/groups/refresh", (AllowedGroupsService allowedGroups, EligibleUsersService eligibleUsers) =>
        {
            allowedGroups.InvalidateCache();
            eligibleUsers.InvalidateCache();
            return Results.NoContent();
        });

        app.MapGet("/groups/{groupId:guid}/members", async (
            Guid groupId,
            GroupMembershipService membership,
            CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await membership.ListMembersAsync(groupId, ct));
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

        app.MapPost("/groups/{groupId:guid}/members", async (
            Guid groupId,
            AddGroupMemberRequest request,
            GroupMembershipService membership,
            CancellationToken ct) =>
        {
            try
            {
                await membership.AddMemberAsync(groupId, request, ct);
                return Results.NoContent();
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
                    title: "Graph request failed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
            catch (ODataError ex)
            {
                return GraphErrorResults.Problem(ex);
            }
        });

        app.MapDelete("/groups/{groupId:guid}/members/{userId:guid}", async (
            Guid groupId,
            Guid userId,
            GroupMembershipService membership,
            CancellationToken ct) =>
        {
            try
            {
                await membership.RemoveMemberAsync(groupId, userId, ct);
                return Results.NoContent();
            }
            catch (GroupNotAllowedException ex)
            {
                return Results.Problem(
                    title: "Group not allowed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status403Forbidden);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "Graph request failed",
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
