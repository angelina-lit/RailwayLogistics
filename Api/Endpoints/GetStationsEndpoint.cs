using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Api.Application;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Station;

namespace Api.Endpoints;

internal sealed class GetStationsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stations", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        RailwayLogistics.Station.StationService.StationServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetStations");

        try
        {
            var request = new RailwayLogistics.Station.Empty();
            var response = await grpcClient.GetStationsAsync(request, cancellationToken: cancellationToken);
            
            return Results.Ok(response.Items.Select(s => new
            {
                id = s.Id,
                name = s.Name
            }));
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed while fetching stations");
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
