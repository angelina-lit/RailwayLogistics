using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;

namespace Api.Endpoints;

internal sealed class DeleteWagonEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/wagons/{inventoryNumber}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        string inventoryNumber,
        WagonService.WagonServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("DeleteWagon");

        try
        {
            var request = new DeleteWagonRequest
            {
                InventoryNumber = inventoryNumber
            };

            var response = await grpcClient.DeleteWagonAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
            {
                return Results.BadRequest(new { success = false, message = response.Message });
            }

            return Results.Ok(new { success = true, message = response.Message });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while deleting wagon {InventoryNumber}", inventoryNumber);
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while deleting wagon {InventoryNumber}", inventoryNumber);
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}
