using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;

namespace Api.Endpoints;

internal sealed class GetWagonEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/wagons/{inventoryNumber}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        string inventoryNumber,
        WagonService.WagonServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetWagon");

        try
        {
            var request = new GetWagonRequest
            {
                InventoryNumber = inventoryNumber
            };

            var response = await grpcClient.GetWagonAsync(request, cancellationToken: cancellationToken);

            var result = new
            {
                inventoryNumber = response.InventoryNumber,
                stationName = response.StationName,
                eventType = response.EventType,
                trainId = response.HasTrainId ? (int?)response.TrainId : null,
                trainNumber = response.TrainNumber,
                positionInTrain = response.PositionInTrain,
                manualStationId = response.HasManualStationId ? (int?)response.ManualStationId : null
            };

            return Results.Ok(result);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            logger.LogWarning("Wagon {InventoryNumber} not found", inventoryNumber);
            return Results.NotFound(new { error = $"Wagon {inventoryNumber} not found" });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while getting wagon {InventoryNumber}", inventoryNumber);
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while getting wagon {InventoryNumber}", inventoryNumber);
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}
