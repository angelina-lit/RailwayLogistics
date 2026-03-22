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

        try
        {
            var result = await _useCase.ExecuteAsync(startUtc, endUtc, request.TimeZone, stationId, request.Direction, context.CancellationToken);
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
                EventType = w.EventType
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

    private static string FormatLocal(DateTime value)
    {
        return value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }
}
