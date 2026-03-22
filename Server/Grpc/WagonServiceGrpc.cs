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
    private readonly IGetDepartedWagonsUseCase _useCase;
    private readonly IWagonRepository _repository;
    private readonly ILogger<WagonServiceGrpc> _logger;

    public WagonServiceGrpc(IGetDepartedWagonsUseCase useCase, IWagonRepository repository, ILogger<WagonServiceGrpc> logger)
    {
        _useCase = useCase;
        _repository = repository;
        _logger = logger;
    }

    public override async Task<WagonList> GetDepartedWagons(PeriodRequest request, ServerCallContext context)
    {
        var startUtc = DateTime.SpecifyKind(request.Start.ToDateTime(), DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(request.End.ToDateTime(), DateTimeKind.Utc);
        int? stationId = request.HasStationId ? request.StationId : null;

        try
        {
            var result = await _useCase.ExecuteAsync(startUtc, endUtc, request.TimeZone, stationId, context.CancellationToken);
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
                ArrivalTimeUtc = Timestamp.FromDateTime(w.ArrivalTimeUtc),
                DepartureTimeUtc = Timestamp.FromDateTime(w.DepartureTimeUtc),
                ArrivalTimeLocal = FormatLocal(w.ArrivalTimeLocal),
                DepartureTimeLocal = FormatLocal(w.DepartureTimeLocal),
                StationName = w.StationName
            }));

            return response;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while handling GetDepartedWagons request");
            throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred."));
        }
    }

    public override async Task<StationList> GetDepartureStations(Station.Empty request, ServerCallContext context)
    {
        var stations = await _repository.GetDepartureStationsAsync(context.CancellationToken);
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
