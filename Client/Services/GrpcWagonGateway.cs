using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Client.Application;
using Client.Domain;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Logging;
using Station;
using PeriodResponseItem = Station.Wagon;
using DomainWagon = Client.Domain.Wagon;

namespace Client.Services;

internal sealed class GrpcWagonGateway : IWagonGateway
{
    private readonly WagonService.WagonServiceClient _client;
    private readonly ILogger<GrpcWagonGateway> _logger;

    public GrpcWagonGateway(WagonService.WagonServiceClient client, ILogger<GrpcWagonGateway> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DomainWagon>> GetWagonsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken,
        int? trainId = null)
    {
        var request = new PeriodRequest
        {
            Start = Timestamp.FromDateTime(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc)),
            End = Timestamp.FromDateTime(DateTime.SpecifyKind(endUtc, DateTimeKind.Utc)),
            TimeZone = timeZoneId,
            Direction = direction
        };

        if (stationId.HasValue)
            request.StationId = stationId.Value;

        if (trainId.HasValue)
            request.TrainId = trainId.Value;

        _logger.LogDebug(
            "Requesting wagons from {Start} to {End} for time zone {TimeZone}, stationId={StationId}, direction={Direction}, trainId={TrainId}",
            request.Start,
            request.End,
            timeZoneId,
            stationId,
            direction,
            trainId);

        var response = await _client
            .GetWagonsAsync(request, cancellationToken: cancellationToken)
            .ResponseAsync
            .ConfigureAwait(false);

        return response.Items
            .Select(item => MapToDomain(item, timeZoneId))
            .ToList();
    }

    private static DomainWagon MapToDomain(PeriodResponseItem item, string timeZoneId)
    {
        var arrivalUtc = item.ArrivalTimeUtc?.ToDateTime() ?? DateTime.MinValue;
        var departureUtc = item.DepartureTimeUtc?.ToDateTime() ?? DateTime.MinValue;

        return new DomainWagon(
            item.InventoryNumber,
            arrivalUtc != DateTime.MinValue ? DateTime.SpecifyKind(arrivalUtc, DateTimeKind.Utc) : DateTime.MinValue,
            departureUtc != DateTime.MinValue ? DateTime.SpecifyKind(departureUtc, DateTimeKind.Utc) : DateTime.MinValue,
            item.ArrivalTimeLocal,
            item.DepartureTimeLocal,
            timeZoneId,
            item.StationName,
            item.EventType,
            item.HasTrainId && item.TrainId > 0 ? item.TrainId : null,
            item.TrainNumber,
            item.PositionInTrain);
    }

    public async Task<IReadOnlyList<Domain.StationInfo>> GetStationsAsync(CancellationToken cancellationToken)
    {
        var response = await _client
            .GetStationsAsync(new Station.Empty(), cancellationToken: cancellationToken)
            .ResponseAsync
            .ConfigureAwait(false);

        return response.Items
            .Select(s => new Domain.StationInfo(s.Id, s.Name))
            .ToList();
    }

    public async Task<Domain.Train?> GetTrainAsync(int trainId, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _client
                .GetTrainAsync(new TrainRequest { TrainId = trainId }, cancellationToken: cancellationToken)
                .ResponseAsync
                .ConfigureAwait(false);

            var depUtc = response.DepartureTimeUtc?.ToDateTime() ?? DateTime.MinValue;
            var arrUtc = response.ArrivalTimeUtc?.ToDateTime() ?? DateTime.MinValue;

            return new Domain.Train(
                response.Id,
                response.Number,
                response.StationName,
                depUtc != DateTime.MinValue ? DateTime.SpecifyKind(depUtc, DateTimeKind.Utc) : DateTime.MinValue,
                arrUtc != DateTime.MinValue ? DateTime.SpecifyKind(arrUtc, DateTimeKind.Utc) : DateTime.MinValue,
                response.Status,
                response.WagonCount,
                response.Wagons.Select(w => new Domain.TrainWagon(w.PositionInTrain, w.InventoryNumber)).ToList());
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return null;
        }
    }
}
