using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Client.Application;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Client.Endpoints;

internal sealed class GetStationsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stations", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        IWagonGateway gateway,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetStations");

        try
        {
            var stations = await gateway.GetDepartureStationsAsync(cancellationToken);
            return Results.Ok(stations);
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed while fetching stations");
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
