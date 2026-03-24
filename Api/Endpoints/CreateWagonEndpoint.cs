using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;

namespace Api.Endpoints;

internal sealed class CreateWagonEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/wagons", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        CreateWagonDto dto,
        WagonService.WagonServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("CreateWagon");

        try
        {
            var request = new CreateWagonRequest
            {
                InventoryNumber = dto.InventoryNumber
            };

            var response = await grpcClient.CreateWagonAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
                return Results.BadRequest(new { success = false, message = response.Message });

            return Results.Ok(new { success = true, message = response.Message });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while creating wagon");
            return Results.Problem(statusCode: 500, detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while creating wagon");
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}

public record CreateWagonDto(string InventoryNumber);
