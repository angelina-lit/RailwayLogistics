using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;

namespace Api.Endpoints;

internal sealed class UpdateWagonEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/wagons/{inventoryNumber}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        string inventoryNumber,
        UpdateWagonDto dto,
        WagonService.WagonServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("UpdateWagon");

        try
        {
            var request = new UpdateWagonRequest
            {
                InventoryNumber = inventoryNumber,
                PositionInTrain = dto.PositionInTrain
            };

            if (dto.TrainId.HasValue)
            {
                request.TrainId = dto.TrainId.Value;
            }

            if (dto.StationId.HasValue)
            {
                request.StationId = dto.StationId.Value;
            }

            var response = await grpcClient.UpdateWagonAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
            {
                return Results.BadRequest(new { success = false, message = response.Message });
            }

            return Results.Ok(new { success = true, message = response.Message });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while updating wagon {InventoryNumber}", inventoryNumber);
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while updating wagon {InventoryNumber}", inventoryNumber);
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}

public record UpdateWagonDto(
    int? TrainId,
    int PositionInTrain,
    int? StationId = null
);
