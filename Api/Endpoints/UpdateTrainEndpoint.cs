using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Train;

namespace Api.Endpoints;

internal sealed class UpdateTrainEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/trains/{trainId:int}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        int trainId,
        UpdateTrainDto dto,
        RailwayLogistics.Train.TrainService.TrainServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("UpdateTrain");

        try
        {
            var request = new UpdateTrainRequest
            {
                Id = trainId,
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

            var response = await grpcClient.UpdateTrainAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
            {
                return Results.BadRequest(new { success = false, message = response.Message });
            }

            return Results.Ok(new { success = true, message = response.Message });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error while updating train {TrainId}", trainId);
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while updating train {TrainId}", trainId);
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}

public record UpdateTrainDto(
    string Number,
    int StationId,
    DateTime? DepartureTimeUtc,
    DateTime? ArrivalTimeUtc,
    int Status
);
