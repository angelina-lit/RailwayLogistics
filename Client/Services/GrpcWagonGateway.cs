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
        CancellationToken cancellationToken)
    {
        var request = new PeriodRequest
        {
            Start = Timestamp.FromDateTime(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc)),
            End = Timestamp.FromDateTime(DateTime.SpecifyKind(endUtc, DateTimeKind.Utc)),
            TimeZone = timeZoneId
        };

        if (stationId.HasValue)
            request.StationId = stationId.Value;

        _logger.LogDebug(
            "Requesting wagons from {Start} to {End} for time zone {TimeZone}, stationId={StationId}",
            request.Start,
            request.End,
            timeZoneId,
            stationId);

        var response = await _client
            .GetDepartedWagonsAsync(request, cancellationToken: cancellationToken)
            .ResponseAsync
            .ConfigureAwait(false);

        return response.Items
            .Select(item => MapToDomain(item, timeZoneId))
            .ToList();
    }

    private static DomainWagon MapToDomain(PeriodResponseItem item, string timeZoneId)
    {
        var arrivalUtc = item.ArrivalTimeUtc?.ToDateTime()
            ?? throw new InvalidOperationException("gRPC response is missing arrival_time_utc value.");
        var departureUtc = item.DepartureTimeUtc?.ToDateTime()
            ?? throw new InvalidOperationException("gRPC response is missing departure_time_utc value.");

        return new DomainWagon(
            item.InventoryNumber,
            DateTime.SpecifyKind(arrivalUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(departureUtc, DateTimeKind.Utc),
            item.ArrivalTimeLocal,
            item.DepartureTimeLocal,
            timeZoneId,
            item.StationName);
    }

    public async Task<IReadOnlyList<Domain.StationInfo>> GetDepartureStationsAsync(CancellationToken cancellationToken)
    {
        var response = await _client
            .GetDepartureStationsAsync(new Station.Empty(), cancellationToken: cancellationToken)
            .ResponseAsync
            .ConfigureAwait(false);

        return response.Items
            .Select(s => new Domain.StationInfo(s.Id, s.Name))
            .ToList();
    }
}
