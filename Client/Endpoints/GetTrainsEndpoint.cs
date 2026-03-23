using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Client.Application;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Station;

namespace Client.Endpoints;

internal sealed class GetTrainsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/trains", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        DateTime startDate,
        DateTime endDate,
        string timeZone,
        int? stationId,
        string? trainNumber,
        int status,
        WagonService.WagonServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetTrains");

        try
        {
            var request = new TrainsRequest
            {
                Start = Timestamp.FromDateTime(DateTime.SpecifyKind(startDate, DateTimeKind.Utc)),
                End = Timestamp.FromDateTime(DateTime.SpecifyKind(endDate, DateTimeKind.Utc)),
                TimeZone = timeZone,
                Status = status
            };

            if (stationId.HasValue)
                request.StationId = stationId.Value;

            if (!string.IsNullOrEmpty(trainNumber))
                request.TrainNumber = trainNumber;

            var response = await grpcClient
                .GetTrainsAsync(request, cancellationToken: cancellationToken)
                .ResponseAsync
                .ConfigureAwait(false);

            return Results.Ok(response.Trains.Select(t => new
            {
                id = t.Id,
                number = t.Number,
                stationName = t.StationName,
                departureTimeUtc = t.DepartureTimeUtc.ToDateTime() == DateTime.MinValue ? (DateTime?)null : t.DepartureTimeUtc.ToDateTime(),
                arrivalTimeUtc = t.ArrivalTimeUtc.ToDateTime() == DateTime.MinValue ? (DateTime?)null : t.ArrivalTimeUtc.ToDateTime(),
                departureTimeLocal = !string.IsNullOrEmpty(t.DepartureTimeLocal) ? DateTime.Parse(t.DepartureTimeLocal) : (DateTime?)null,
                arrivalTimeLocal = !string.IsNullOrEmpty(t.ArrivalTimeLocal) ? DateTime.Parse(t.ArrivalTimeLocal) : (DateTime?)null,
                status = t.Status,
                wagonCount = t.WagonCount
            }));
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed for trains search");
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
