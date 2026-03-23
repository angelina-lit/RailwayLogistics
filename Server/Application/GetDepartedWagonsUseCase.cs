using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Server.Application.Common;
using Server.Application.Services;
using Server.Infrastructure;
using Server.Models;

namespace Server.Application;

public sealed class GetWagonsUseCase : IGetWagonsUseCase
{
    private readonly ILogger<GetWagonsUseCase> _logger;
    private readonly IPeriodService _periodService;
    private readonly IWagonRepository _repository;

    public GetWagonsUseCase(
        IWagonRepository repository,
        IPeriodService periodService,
        ILogger<GetWagonsUseCase> logger)
    {
        _repository = repository;
        _periodService = periodService;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<WagonDto>>> ExecuteAsync(
        DateTime startUtc,
        DateTime endUtc,
        string? timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken,
        int? trainId = null)
    {
        var periodResult = _periodService.Normalize(startUtc, endUtc, timeZoneId);
        if (periodResult.IsFailure)
        {
            return Result<IReadOnlyList<WagonDto>>.Failure(periodResult.Error!);
        }

        var period = periodResult.Value;

        _logger.LogInformation(
            "Fetching wagons between {Start} and {End} (UTC) using time zone {TimeZone}, stationId={StationId}, direction={Direction}, trainId={TrainId}",
            period.StartUtc,
            period.EndUtc,
            period.TimeZoneId,
            stationId,
            direction,
            trainId);

        var wagons = await _repository.GetWagonsAsync(
            period.StartUtc,
            period.EndUtc,
            period.TimeZoneId,
            stationId,
            direction,
            cancellationToken,
            trainId);

        _logger.LogInformation("Retrieved {Count} wagons for the requested period", wagons.Count);
        return Result<IReadOnlyList<WagonDto>>.Success(wagons);
    }
}
