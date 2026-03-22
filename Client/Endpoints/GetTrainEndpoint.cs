using System.Threading;
using System.Threading.Tasks;
using Client.Application;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Client.Endpoints;

internal sealed class GetTrainEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/trains/{trainId:int}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        int trainId,
        IWagonGateway gateway,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetTrain");

        try
        {
            var train = await gateway.GetTrainAsync(trainId, cancellationToken);
            if (train == null)
                return Results.NotFound(new { error = $"Train {trainId} not found" });

            return Results.Ok(train);
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed while fetching train {TrainId}", trainId);
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
