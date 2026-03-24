using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;

namespace Api.Endpoints;

internal sealed class RemoveFromTrainEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/wagons/{inventoryNumber}/remove-from-train", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        string inventoryNumber,
        RemoveFromTrainDto dto,
        WagonService.WagonServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("RemoveFromTrain");

        try
        {
            var request = new RemoveFromTrainRequest
            {
                InventoryNumber = inventoryNumber,
                TrainId = dto.TrainId
            };

            var response = await grpcClient.RemoveFromTrainAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
                return Results.BadRequest(new { success = false, message = response.Message });

            return Results.Ok(new { success = true, message = response.Message });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while removing wagon {InventoryNumber} from train", inventoryNumber);
            return Results.Problem(statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500, detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while removing wagon {InventoryNumber} from train", inventoryNumber);
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}

public record RemoveFromTrainDto(int TrainId);
