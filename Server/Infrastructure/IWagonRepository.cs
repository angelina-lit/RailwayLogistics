using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Server.Models;

namespace Server.Infrastructure;

public interface IWagonRepository
{
    Task<IReadOnlyList<WagonDto>> GetDepartedAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<StationDto>> GetDepartureStationsAsync(CancellationToken cancellationToken);
}
