using Api.Application;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Train;

namespace Api.Endpoints;

internal sealed class GetUniqueTrainsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/trains/unique", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        RailwayLogistics.Train.TrainService.TrainServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetUniqueTrains");

        try
        {
            var request = new RailwayLogistics.Train.Empty();
            var response = await grpcClient.GetUniqueTrainsAsync(request, cancellationToken: cancellationToken);

            var trains = response.Trains.Select(t => new
            {
                id = t.Id,
                number = t.Number
            }).ToList();

            return Results.Ok(trains);
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while fetching unique trains");
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while fetching unique trains");
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}
