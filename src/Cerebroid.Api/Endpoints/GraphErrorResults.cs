using Microsoft.Graph.Models.ODataErrors;

namespace Cerebroid.Api.Endpoints;

internal static class GraphErrorResults
{
    public static IResult Problem(ODataError ex)
    {
        var status = ex.ResponseStatusCode switch
        {
            404 => StatusCodes.Status404NotFound,
            409 => StatusCodes.Status409Conflict,
            403 => StatusCodes.Status403Forbidden,
            400 => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status502BadGateway
        };

        return Results.Problem(
            title: ex.Error?.Code ?? "GraphError",
            detail: ex.Error?.Message ?? ex.Message,
            statusCode: status);
    }
}
