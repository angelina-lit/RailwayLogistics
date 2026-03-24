using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Train;
using TrainService.Infrastructure;

namespace TrainService.Grpc;

public class TrainServiceGrpc : RailwayLogistics.Train.TrainService.TrainServiceBase
{
    private readonly ITrainRepository _repository;
    private readonly ILogger<TrainServiceGrpc> _logger;

    public TrainServiceGrpc(ITrainRepository repository, ILogger<TrainServiceGrpc> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public override async Task<TrainDetail> GetTrain(TrainRequest request, ServerCallContext context)
    {
        _logger.LogInformation("GetTrain called with TrainId={TrainId}", request.TrainId);

        var train = await _repository.GetTrainAsync(request.TrainId, context.CancellationToken);
        if (train == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Train {request.TrainId} not found"));
        }

        var wagons = await _repository.GetTrainWagonsAsync(request.TrainId, context.CancellationToken);

        var response = new TrainDetail
        {
            Id = train.Id,
            Number = train.Number,
            StationName = train.StationName,
            Status = train.Status,
            WagonCount = train.WagonCount
        };

        if (train.DepartureTimeUtc.HasValue)
        {
            response.DepartureTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(train.DepartureTimeUtc.Value, DateTimeKind.Utc));
        }

        if (train.ArrivalTimeUtc.HasValue)
        {
            response.ArrivalTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(train.ArrivalTimeUtc.Value, DateTimeKind.Utc));
        }

        foreach (var wagon in wagons)
        {
            response.Wagons.Add(new TrainWagonItem
            {
                PositionInTrain = wagon.PositionInTrain,
                InventoryNumber = wagon.InventoryNumber
            });
        }

        return response;
    }

    public override async Task<TrainsResponse> GetTrains(TrainsRequest request, ServerCallContext context)
    {
        var startUtc = request.Start.ToDateTime();
        var endUtc = request.End.ToDateTime();
        var timeZone = request.TimeZone;
        var stationId = request.HasStationId ? request.StationId : (int?)null;
        var trainNumber = request.HasTrainNumber ? request.TrainNumber : null;
        var status = request.Status;

        _logger.LogInformation("GetTrains called with Start={Start}, End={End}, TimeZone={TimeZone}, StationId={StationId}, TrainNumber={TrainNumber}, Status={Status}",
            startUtc, endUtc, timeZone, stationId, trainNumber, status);

        var trains = await _repository.GetTrainsAsync(
            startUtc,
            endUtc,
            timeZone,
            stationId,
            trainNumber,
            status,
            context.CancellationToken);

        var response = new TrainsResponse();
        foreach (var train in trains)
        {
            var item = new TrainItem
            {
                Id = train.Id,
                Number = train.Number,
                StationName = train.StationName,
                Status = train.Status,
                WagonCount = train.WagonCount
            };

            if (train.DepartureTimeUtc.HasValue)
            {
                item.DepartureTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(train.DepartureTimeUtc.Value, DateTimeKind.Utc));
            }

            if (train.ArrivalTimeUtc.HasValue)
            {
                item.ArrivalTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(train.ArrivalTimeUtc.Value, DateTimeKind.Utc));
            }

            if (train.DepartureTimeLocal.HasValue)
            {
                item.DepartureTimeLocal = train.DepartureTimeLocal.Value.ToString("yyyy-MM-dd HH:mm:ss");
            }

            if (train.ArrivalTimeLocal.HasValue)
            {
                item.ArrivalTimeLocal = train.ArrivalTimeLocal.Value.ToString("yyyy-MM-dd HH:mm:ss");
            }

            response.Trains.Add(item);
        }

        _logger.LogInformation("Returning {Count} trains", response.Trains.Count);
        return response;
    }

    public override async Task<UniqueTrainsResponse> GetUniqueTrains(RailwayLogistics.Train.Empty request, ServerCallContext context)
    {
        _logger.LogInformation("GetUniqueTrains called");

        var trains = await _repository.GetUniqueTrainsAsync(context.CancellationToken);

        var response = new UniqueTrainsResponse();
        foreach (var train in trains)
        {
            response.Trains.Add(new TrainOption
            {
                Id = train.Id,
                Number = train.Number
            });
        }

        return response;
    }

    public override async Task<UpdateTrainResponse> UpdateTrain(UpdateTrainRequest request, ServerCallContext context)
    {
        _logger.LogInformation("UpdateTrain called for TrainId={TrainId}", request.Id);

        try
        {
            var departureUtc = request.DepartureTimeUtc?.ToDateTime();
            var arrivalUtc = request.ArrivalTimeUtc?.ToDateTime();

            var success = await _repository.UpdateTrainAsync(
                request.Id,
                request.Number,
                request.StationId,
                departureUtc,
                arrivalUtc,
                request.Status,
                context.CancellationToken);

            if (!success)
            {
                return new UpdateTrainResponse
                {
                    Success = false,
                    Message = "Поезд не найден"
                };
            }

            return new UpdateTrainResponse
            {
                Success = true,
                Message = "Поезд успешно обновлен"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating train {TrainId}", request.Id);
            return new UpdateTrainResponse
            {
                Success = false,
                Message = $"Ошибка обновления: {ex.Message}"
            };
        }
    }

    public override async Task<CreateTrainResponse> CreateTrain(CreateTrainRequest request, ServerCallContext context)
    {
        _logger.LogInformation("CreateTrain called with Number={Number}", request.Number);

        try
        {
            var departureUtc = request.DepartureTimeUtc != null ? request.DepartureTimeUtc.ToDateTime() : (DateTime?)null;
            var arrivalUtc = request.ArrivalTimeUtc != null ? request.ArrivalTimeUtc.ToDateTime() : (DateTime?)null;

            var id = await _repository.CreateTrainAsync(
                request.Number,
                request.StationId,
                departureUtc,
                arrivalUtc,
                request.Status,
                context.CancellationToken);

            return new CreateTrainResponse
            {
                Success = true,
                Message = "Поезд успешно создан",
                Id = id
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating train");
            return new CreateTrainResponse
            {
                Success = false,
                Message = ex.Message
            };
        }
    }
}
