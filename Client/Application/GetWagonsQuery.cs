using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain;
using Microsoft.Extensions.Logging;

namespace Client.Application;

internal sealed class GetWagonsQuery : IGetWagonsQuery
{
    private readonly IWagonGateway _wagonGateway;
    private readonly ILogger<GetWagonsQuery> _logger;

    public GetWagonsQuery(IWagonGateway wagonGateway, ILogger<GetWagonsQuery> logger)
    {
        _wagonGateway = wagonGateway;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Wagon>> ExecuteAsync(
        GetWagonsQueryRequest request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Fetching wagons between {StartUtc} and {EndUtc} for time zone {TimeZoneId}",
            request.StartUtc,
            request.EndUtc,
            request.TimeZoneId);

        return await _wagonGateway
            .GetWagonsAsync(request.StartUtc, request.EndUtc, request.TimeZoneId, request.StationId, request.Direction, cancellationToken, request.TrainId)
            .ConfigureAwait(false);
    }
}
