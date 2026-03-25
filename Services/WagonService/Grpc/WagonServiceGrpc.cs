using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;
using WagonService.Infrastructure;

namespace WagonService.Grpc;

public class WagonServiceGrpc : RailwayLogistics.Wagon.WagonService.WagonServiceBase
{
    private readonly IWagonRepository _repository;
    private readonly ILogger<WagonServiceGrpc> _logger;

    public WagonServiceGrpc(IWagonRepository repository, ILogger<WagonServiceGrpc> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public override async Task<WagonList> GetWagons(PeriodRequest request, ServerCallContext context)
    {
        var startUtc = request.Start.ToDateTime();
        var endUtc = request.End.ToDateTime();
        var timeZone = request.TimeZone;
        var stationId = request.HasStationId ? request.StationId : (int?)null;
        var trainId = request.HasTrainId ? request.TrainId : (int?)null;
        var direction = request.Direction;

        _logger.LogInformation("GetWagons called with Start={Start}, End={End}, TimeZone={TimeZone}, StationId={StationId}, Direction={Direction}, TrainId={TrainId}",
            startUtc, endUtc, timeZone, stationId, direction, trainId);

        var wagons = await _repository.GetWagonsAsync(
            startUtc,
            endUtc,
            timeZone,
            stationId,
            direction,
            context.CancellationToken,
            trainId);

        var response = new WagonList();
        foreach (var wagon in wagons)
        {
            var item = new RailwayLogistics.Wagon.Wagon
            {
                InventoryNumber = wagon.InventoryNumber,
                StationName = wagon.StationName,
                EventType = wagon.EventType,
                TrainNumber = wagon.TrainNumber,
                PositionInTrain = wagon.PositionInTrain
            };

            if (wagon.ArrivalTimeUtc != DateTime.MinValue)
            {
                item.ArrivalTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(wagon.ArrivalTimeUtc, DateTimeKind.Utc));
            }

            if (wagon.DepartureTimeUtc != DateTime.MinValue)
            {
                item.DepartureTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(wagon.DepartureTimeUtc, DateTimeKind.Utc));
            }

            if (wagon.ArrivalTimeLocal != DateTime.MinValue)
            {
                item.ArrivalTimeLocal = wagon.ArrivalTimeLocal.ToString("yyyy-MM-dd HH:mm:ss");
            }

            if (wagon.DepartureTimeLocal != DateTime.MinValue)
            {
                item.DepartureTimeLocal = wagon.DepartureTimeLocal.ToString("yyyy-MM-dd HH:mm:ss");
            }

            if (wagon.TrainId.HasValue)
            {
                item.TrainId = wagon.TrainId.Value;
            }

            response.Items.Add(item);
        }

        _logger.LogInformation("Returning {Count} wagons", response.Items.Count);
        return response;
    }

    public override async Task<RailwayLogistics.Wagon.Wagon> GetWagon(GetWagonRequest request, ServerCallContext context)
    {
        _logger.LogInformation("GetWagon called for InventoryNumber={InventoryNumber}", request.InventoryNumber);

        var wagon = await _repository.GetWagonAsync(request.InventoryNumber, context.CancellationToken);

        if (wagon == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Wagon {request.InventoryNumber} not found"));
        }

        var result = new RailwayLogistics.Wagon.Wagon
        {
            InventoryNumber = wagon.InventoryNumber,
            StationName = wagon.StationName,
            EventType = wagon.EventType,
            TrainNumber = wagon.TrainNumber,
            PositionInTrain = wagon.PositionInTrain
        };

        if (wagon.TrainId.HasValue)
        {
            result.TrainId = wagon.TrainId.Value;
        }

        if (wagon.ManualStationId.HasValue)
        {
            result.ManualStationId = wagon.ManualStationId.Value;
        }

        return result;
    }

    public override async Task<WagonResponse> UpdateWagon(UpdateWagonRequest request, ServerCallContext context)
    {
        _logger.LogInformation("UpdateWagon called for InventoryNumber={InventoryNumber}", request.InventoryNumber);

        try
        {
            var success = await _repository.UpdateWagonAsync(
                request.InventoryNumber,
                request.HasTrainId ? request.TrainId : null,
                request.PositionInTrain,
                request.HasStationId ? request.StationId : null,
                context.CancellationToken);

            if (!success)
            {
                var invLen = request.InventoryNumber?.Length ?? -1;
                return new WagonResponse
                {
                    Success = false,
                    Message = $"Вагон не найден: inv='{request.InventoryNumber}' len={invLen} trainId={request.TrainId} hasTrain={request.HasTrainId}"
                };
            }

            return new WagonResponse
            {
                Success = true,
                Message = "Вагон успешно обновлен"
            };
        }
        catch (InvalidOperationException ex)
        {
            return new WagonResponse { Success = false, Message = ex.Message };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating wagon {InventoryNumber}", request.InventoryNumber);
            return new WagonResponse { Success = false, Message = ex.Message };
        }
    }

    public override async Task<WagonResponse> DeleteWagon(DeleteWagonRequest request, ServerCallContext context)
    {
        _logger.LogInformation("DeleteWagon called for InventoryNumber={InventoryNumber}", request.InventoryNumber);

        try
        {
            var success = await _repository.DeleteWagonAsync(request.InventoryNumber, context.CancellationToken);

            if (!success)
            {
                return new WagonResponse
                {
                    Success = false,
                    Message = "Вагон не найден"
                };
            }

            return new WagonResponse
            {
                Success = true,
                Message = "Вагон успешно удален"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting wagon {InventoryNumber}", request.InventoryNumber);
            return new WagonResponse { Success = false, Message = ex.Message };
        }
    }

    public override async Task<WagonResponse> RemoveFromTrain(RemoveFromTrainRequest request, ServerCallContext context)
    {
        _logger.LogInformation("RemoveFromTrain called for InventoryNumber={InventoryNumber}, TrainId={TrainId}", request.InventoryNumber, request.TrainId);

        try
        {
            var success = await _repository.RemoveFromTrainAsync(
                request.InventoryNumber,
                request.TrainId,
                context.CancellationToken);

            return new WagonResponse
            {
                Success = success,
                Message = success ? "Вагон удален из поезда" : "Вагон не найден в этом поезде"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing wagon {InventoryNumber} from train {TrainId}", request.InventoryNumber, request.TrainId);
            return new WagonResponse { Success = false, Message = ex.Message };
        }
    }

    public override async Task<WagonResponse> CreateWagon(CreateWagonRequest request, ServerCallContext context)
    {
        _logger.LogInformation("CreateWagon called for InventoryNumber={InventoryNumber}", request.InventoryNumber);

        try
        {
            var success = await _repository.CreateWagonAsync(request.InventoryNumber, context.CancellationToken);

            return new WagonResponse
            {
                Success = success,
                Message = success ? "Вагон успешно создан" : "Не удалось создать вагон"
            };
        }
        catch (InvalidOperationException ex)
        {
            return new WagonResponse { Success = false, Message = ex.Message };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating wagon {InventoryNumber}", request.InventoryNumber);
            return new WagonResponse { Success = false, Message = ex.Message };
        }
    }
}
