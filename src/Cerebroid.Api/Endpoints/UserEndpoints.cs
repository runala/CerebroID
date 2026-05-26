using Cerebroid.Api.Services;
using Microsoft.Graph.Models.ODataErrors;

namespace Cerebroid.Api.Endpoints;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/users", async (EligibleUsersService users, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await users.ListEligibleUsersAsync(ct));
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

        app.MapGet("/users/search", async (
            string q,
            int? limit,
            EligibleUsersService users,
            CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await users.SearchAsync(q, limit ?? 15, ct));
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

        app.MapGet("/users/{userId:guid}", async (
            Guid userId,
            EligibleUsersService users,
            CancellationToken ct) =>
        {
            try
            {
                var user = await users.GetEligibleUserAsync(userId, ct);
                return user is null
                    ? Results.Problem(
                        title: "User not eligible",
                        detail: "User is not listed via group membership with the User app role, or has a direct app role assignment.",
                        statusCode: StatusCodes.Status404NotFound)
                    : Results.Ok(user);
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
