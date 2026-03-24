using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Api.Application;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Station;

namespace Api.Endpoints;

internal sealed class GetStationDetailEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stations/{stationId:int}", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        int stationId,
        string? start,
        string? end,
        RailwayLogistics.Station.StationService.StationServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetStationDetail");

        try
        {
            var request = new RailwayLogistics.Station.StationDetailRequest { StationId = stationId };

            if (DateTime.TryParse(start, out var startDt))
                request.Start = Timestamp.FromDateTime(DateTime.SpecifyKind(startDt, DateTimeKind.Utc));
            if (DateTime.TryParse(end, out var endDt))
                request.End = Timestamp.FromDateTime(DateTime.SpecifyKind(endDt, DateTimeKind.Utc));

            var response = await grpcClient
                .GetStationDetailAsync(request, cancellationToken: cancellationToken)
                .ResponseAsync
                .ConfigureAwait(false);

            return Results.Ok(new
            {
                id = response.Id,
                name = response.Name,
                totalDepartures = response.TotalDepartures,
                totalArrivals = response.TotalArrivals,
                totalTrains = response.TotalTrains,
                totalWagons = response.TotalWagons,
                dailyStats = response.DailyStats.Select(ds => new
                {
                    date = ds.Date,
                    departures = ds.Departures,
                    arrivals = ds.Arrivals,
                    trainIds = ds.TrainIds.ToList(),
                    wagonIds = ds.WagonIds.ToList()
                })
            });
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return Results.NotFound(new { error = $"Station {stationId} not found" });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed for station {StationId}", stationId);
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
