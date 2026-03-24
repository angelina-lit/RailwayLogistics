using System.Threading;
using System.Threading.Tasks;
using Api.Application;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Train;

namespace Api.Endpoints;

internal sealed class GetTrainEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/trains/{trainId:int}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        int trainId,
        RailwayLogistics.Train.TrainService.TrainServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetTrain");

        try
        {
            var request = new TrainRequest { TrainId = trainId };
            var train = await grpcClient.GetTrainAsync(request, cancellationToken: cancellationToken);
            
            return Results.Ok(new
            {
                id = train.Id,
                number = train.Number,
                stationName = train.StationName,
                departureTimeUtc = train.DepartureTimeUtc?.ToDateTime(),
                arrivalTimeUtc = train.ArrivalTimeUtc?.ToDateTime(),
                status = train.Status,
                wagonCount = train.WagonCount,
                wagons = train.Wagons.Select(w => new
                {
                    positionInTrain = w.PositionInTrain,
                    inventoryNumber = w.InventoryNumber
                })
            });
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return Results.NotFound(new { error = $"Train {trainId} not found" });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed while fetching train {TrainId}", trainId);
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
