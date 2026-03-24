using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Api.Application;
using Api.Domain;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Wagon;
using DomainWagon = Api.Domain.Wagon;

namespace Api.Services;

internal sealed class GrpcWagonGateway : IWagonGateway
{
    private readonly RailwayLogistics.Wagon.WagonService.WagonServiceClient _client;
    private readonly ILogger<GrpcWagonGateway> _logger;

    public GrpcWagonGateway(RailwayLogistics.Wagon.WagonService.WagonServiceClient client, ILogger<GrpcWagonGateway> logger)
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
        var request = new RailwayLogistics.Wagon.PeriodRequest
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

    private static DomainWagon MapToDomain(RailwayLogistics.Wagon.Wagon item, string timeZoneId)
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
}
