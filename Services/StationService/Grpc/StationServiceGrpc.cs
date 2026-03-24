using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Station;
using StationService.Infrastructure;

namespace StationService.Grpc;

public class StationServiceGrpc : RailwayLogistics.Station.StationService.StationServiceBase
{
    private readonly IStationRepository _repository;
    private readonly ILogger<StationServiceGrpc> _logger;

    public StationServiceGrpc(IStationRepository repository, ILogger<StationServiceGrpc> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public override async Task<StationList> GetStations(RailwayLogistics.Station.Empty request, ServerCallContext context)
    {
        _logger.LogInformation("GetStations called");

        var stations = await _repository.GetStationsAsync(context.CancellationToken);

        var response = new StationList();
        foreach (var station in stations)
        {
            response.Items.Add(new StationItem
            {
                Id = station.Id,
                Name = station.Name
            });
        }

        _logger.LogInformation("Returning {Count} stations", response.Items.Count);
        return response;
    }

    public override async Task<StationDetailResponse> GetStationDetail(StationDetailRequest request, ServerCallContext context)
    {
        _logger.LogInformation("GetStationDetail called with StationId={StationId}", request.StationId);

        var detail = await _repository.GetStationDetailAsync(request.StationId, context.CancellationToken);
        if (detail == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Station {request.StationId} not found"));
        }

        DateTime? startUtc = request.Start != null ? request.Start.ToDateTime() : null;
        DateTime? endUtc = request.End != null ? request.End.ToDateTime() : null;

        var dailyStats = await _repository.GetStationDailyStatsAsync(
            request.StationId,
            startUtc,
            endUtc,
            context.CancellationToken);

        var response = new StationDetailResponse
        {
            Id = detail.Id,
            Name = detail.Name,
            TotalDepartures = detail.TotalDepartures,
            TotalArrivals = detail.TotalArrivals,
            TotalTrains = detail.TotalTrains,
            TotalWagons = detail.TotalWagons
        };

        foreach (var stat in dailyStats)
        {
            var dailyStat = new DailyStats
            {
                Date = stat.Date.ToString("yyyy-MM-dd"),
                Departures = stat.Departures,
                Arrivals = stat.Arrivals
            };

            dailyStat.TrainIds.AddRange(stat.TrainIds);
            dailyStat.WagonIds.AddRange(stat.WagonIds);

            response.DailyStats.Add(dailyStat);
        }

        return response;
    }
}
