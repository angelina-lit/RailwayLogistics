using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Train;

namespace Api.Endpoints;

internal sealed class CreateTrainEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/trains", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        CreateTrainDto dto,
        RailwayLogistics.Train.TrainService.TrainServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("CreateTrain");

        try
        {
            var request = new CreateTrainRequest
            {
                Number = dto.Number,
                StationId = dto.StationId,
                Status = dto.Status
            };

            if (dto.DepartureTimeUtc.HasValue)
            {
                request.DepartureTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.DepartureTimeUtc.Value, DateTimeKind.Utc));
            }

            if (dto.ArrivalTimeUtc.HasValue)
            {
                request.ArrivalTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.ArrivalTimeUtc.Value, DateTimeKind.Utc));
            }

            var response = await grpcClient.CreateTrainAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
            {
                return Results.BadRequest(new { success = false, message = response.Message });
            }

            return Results.Ok(new { success = true, message = response.Message, id = response.Id });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while creating train");
            return Results.Problem(statusCode: 500, detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while creating train");
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}

public record CreateTrainDto(
    string Number,
    int StationId,
    DateTime? DepartureTimeUtc,
    DateTime? ArrivalTimeUtc,
    int Status
);
