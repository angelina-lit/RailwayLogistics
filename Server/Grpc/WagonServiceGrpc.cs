using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Server.Application;
using Server.Application.Common;
using Server.Infrastructure;
using Station;

namespace Server.Grpc;

public sealed class WagonServiceGrpc : WagonService.WagonServiceBase
{
    private readonly IGetWagonsUseCase _useCase;
    private readonly IWagonRepository _repository;
    private readonly ILogger<WagonServiceGrpc> _logger;

    public WagonServiceGrpc(IGetWagonsUseCase useCase, IWagonRepository repository, ILogger<WagonServiceGrpc> logger)
    {
        _useCase = useCase;
        _repository = repository;
        _logger = logger;
    }

    public override async Task<WagonList> GetWagons(PeriodRequest request, ServerCallContext context)
    {
        var startUtc = DateTime.SpecifyKind(request.Start.ToDateTime(), DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(request.End.ToDateTime(), DateTimeKind.Utc);
        int? stationId = request.HasStationId ? request.StationId : null;
        int? trainId = request.HasTrainId ? request.TrainId : null;

        try
        {
            var result = await _useCase.ExecuteAsync(startUtc, endUtc, request.TimeZone, stationId, request.Direction, context.CancellationToken, trainId);
            if (result.IsFailure)
            {
                var error = result.Error!;
                if (error.Type == ApplicationErrorType.Validation)
                {
                    _logger.LogWarning(
                        "Validation failed for request with period {Start} - {End}: {Message}",
                        request.Start,
                        request.End,
                        error.Message);

                    throw new RpcException(new Status(StatusCode.InvalidArgument, error.Message));
                }

                _logger.LogError(
                    "Use case returned an unexpected error with code {Code}: {Message}",
                    error.Code,
                    error.Message);

                throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred."));
            }

            var wagons = result.Value;
            var response = new WagonList();
            response.Items.AddRange(wagons.Select(w => new Wagon
            {
                InventoryNumber = w.InventoryNumber,
                ArrivalTimeUtc = w.ArrivalTimeUtc != DateTime.MinValue
                    ? Timestamp.FromDateTime(w.ArrivalTimeUtc)
                    : Timestamp.FromDateTime(DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
                DepartureTimeUtc = w.DepartureTimeUtc != DateTime.MinValue
                    ? Timestamp.FromDateTime(w.DepartureTimeUtc)
                    : Timestamp.FromDateTime(DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
                ArrivalTimeLocal = w.ArrivalTimeLocal != DateTime.MinValue ? FormatLocal(w.ArrivalTimeLocal) : "",
                DepartureTimeLocal = w.DepartureTimeLocal != DateTime.MinValue ? FormatLocal(w.DepartureTimeLocal) : "",
                StationName = w.StationName,
                EventType = w.EventType,
                TrainId = w.TrainId ?? 0,
                TrainNumber = w.TrainNumber,
                PositionInTrain = w.PositionInTrain
            }));

            return response;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while handling GetWagons request");
            throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred."));
        }
    }

    public override async Task<StationList> GetStations(Station.Empty request, ServerCallContext context)
    {
        var stations = await _repository.GetStationsAsync(context.CancellationToken);
        var response = new StationList();
        response.Items.AddRange(stations.Select(s => new StationItem
        {
            Id = s.Id,
            Name = s.Name
        }));
        return response;
    }

    public override async Task<TrainDetail> GetTrain(TrainRequest request, ServerCallContext context)
    {
        var train = await _repository.GetTrainAsync(request.TrainId, context.CancellationToken);
        if (train == null)
            throw new RpcException(new Status(StatusCode.NotFound, $"Train {request.TrainId} not found"));

        var wagons = await _repository.GetTrainWagonsAsync(request.TrainId, context.CancellationToken);

        var detail = new TrainDetail
        {
            Id = train.Id,
            Number = train.Number,
            StationName = train.StationName,
            DepartureTimeUtc = train.DepartureTimeUtc.HasValue
                ? Timestamp.FromDateTime(DateTime.SpecifyKind(train.DepartureTimeUtc.Value, DateTimeKind.Utc))
                : Timestamp.FromDateTime(DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
            ArrivalTimeUtc = train.ArrivalTimeUtc.HasValue
                ? Timestamp.FromDateTime(DateTime.SpecifyKind(train.ArrivalTimeUtc.Value, DateTimeKind.Utc))
                : Timestamp.FromDateTime(DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
            Status = train.Status,
            WagonCount = train.WagonCount
        };
        detail.Wagons.AddRange(wagons.Select(w => new TrainWagonItem
        {
            PositionInTrain = w.PositionInTrain,
            InventoryNumber = w.InventoryNumber.Trim()
        }));
        return detail;
    }

    public override async Task<StationDetailResponse> GetStationDetail(StationDetailRequest request, ServerCallContext context)
    {
        var detail = await _repository.GetStationDetailAsync(request.StationId, context.CancellationToken);
        if (detail == null)
            throw new RpcException(new Status(StatusCode.NotFound, $"Station {request.StationId} not found"));

        DateTime? startUtc = request.Start != null ? request.Start.ToDateTime() : null;
        DateTime? endUtc = request.End != null ? request.End.ToDateTime() : null;

        _logger.LogInformation("GetStationDetail: stationId={StationId}, start={Start}, end={End}, hasStart={HasStart}, hasEnd={HasEnd}",
            request.StationId, startUtc, endUtc, request.Start != null, request.End != null);

        var dailyStats = await _repository.GetStationDailyStatsAsync(request.StationId, startUtc, endUtc, context.CancellationToken);

        var response = new StationDetailResponse
        {
            Id = detail.Id,
            Name = detail.Name,
            TotalDepartures = detail.TotalDepartures,
            TotalArrivals = detail.TotalArrivals,
            TotalTrains = detail.TotalTrains,
            TotalWagons = detail.TotalWagons
        };
        response.DailyStats.AddRange(dailyStats.Select(ds => new DailyStats
        {
            Date = ds.Date.ToString("yyyy-MM-dd"),
            Departures = ds.Departures,
            Arrivals = ds.Arrivals,
            TrainIds = { ds.TrainIds },
            WagonIds = { ds.WagonIds }
        }));
        return response;
    }

    public override async Task<TrainsResponse> GetTrains(TrainsRequest request, ServerCallContext context)
    {
        _logger.LogInformation("GetTrains called with Start={Start}, End={End}, TimeZone={TimeZone}, StationId={StationId}, TrainNumber={TrainNumber}, Status={Status}", 
            request.Start, request.End, request.TimeZone, request.StationId, request.TrainNumber, request.Status);

        try
        {
            var startUtc = DateTime.SpecifyKind(request.Start.ToDateTime(), DateTimeKind.Utc);
            var endUtc = DateTime.SpecifyKind(request.End.ToDateTime(), DateTimeKind.Utc);
            int? stationId = request.HasStationId ? request.StationId : null;
            string? trainNumber = !string.IsNullOrEmpty(request.TrainNumber) ? request.TrainNumber : null;

            var trains = await _repository.GetTrainsAsync(
                startUtc,
                endUtc,
                request.TimeZone,
                stationId,
                trainNumber,
                request.Status,
                context.CancellationToken);

            var response = new TrainsResponse();
            response.Trains.AddRange(trains.Select(t => new TrainItem
            {
                Id = t.Id,
                Number = t.Number,
                StationName = t.StationName,
                DepartureTimeUtc = t.DepartureTimeUtc.HasValue
                    ? Timestamp.FromDateTime(DateTime.SpecifyKind(t.DepartureTimeUtc.Value, DateTimeKind.Utc))
                    : Timestamp.FromDateTime(DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
                ArrivalTimeUtc = t.ArrivalTimeUtc.HasValue
                    ? Timestamp.FromDateTime(DateTime.SpecifyKind(t.ArrivalTimeUtc.Value, DateTimeKind.Utc))
                    : Timestamp.FromDateTime(DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)),
                DepartureTimeLocal = t.DepartureTimeLocal.HasValue ? FormatLocal(t.DepartureTimeLocal.Value) : "",
                ArrivalTimeLocal = t.ArrivalTimeLocal.HasValue ? FormatLocal(t.ArrivalTimeLocal.Value) : "",
                Status = t.Status,
                WagonCount = t.WagonCount
            }));

            return response;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while handling GetTrains request");
            throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred."));
        }
    }

    public override async Task<UniqueTrainsResponse> GetUniqueTrains(Station.Empty request, ServerCallContext context)
    {
        _logger.LogInformation("GetUniqueTrains called");

        try
        {
            var trains = await _repository.GetUniqueTrainsAsync(context.CancellationToken);
            
            var response = new UniqueTrainsResponse();
            response.Trains.AddRange(trains.Select(t => new TrainOption
            {
                Id = t.Id,
                Number = t.Number
            }));

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while handling GetUniqueTrains request");
            throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred."));
        }
    }

    private static string FormatLocal(DateTime value)
    {
        return value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }
}
