using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Server.Application.Common;
using Server.Application.Services;
using Server.Infrastructure;
using Server.Models;

namespace Server.Application;

public sealed class GetDepartedWagonsUseCase : IGetDepartedWagonsUseCase
{
    private readonly ILogger<GetDepartedWagonsUseCase> _logger;
    private readonly IPeriodService _periodService;
    private readonly IWagonRepository _repository;

    public GetDepartedWagonsUseCase(
        IWagonRepository repository,
        IPeriodService periodService,
        ILogger<GetDepartedWagonsUseCase> logger)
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
        CancellationToken cancellationToken)
    {
        var periodResult = _periodService.Normalize(startUtc, endUtc, timeZoneId);
        if (periodResult.IsFailure)
        {
            return Result<IReadOnlyList<WagonDto>>.Failure(periodResult.Error!);
        }

        var period = periodResult.Value;

        _logger.LogInformation(
            "Fetching departed wagons between {Start} and {End} (UTC) using time zone {TimeZone}, stationId={StationId}",
            period.StartUtc,
            period.EndUtc,
            period.TimeZoneId,
            stationId);

        var wagons = await _repository.GetDepartedAsync(
            period.StartUtc,
            period.EndUtc,
            period.TimeZoneId,
            stationId,
            cancellationToken);

        _logger.LogInformation("Retrieved {Count} wagons for the requested period", wagons.Count);
        return Result<IReadOnlyList<WagonDto>>.Success(wagons);
    }
}
