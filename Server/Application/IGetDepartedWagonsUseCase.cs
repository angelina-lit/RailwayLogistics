using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Server.Application.Common;
using Server.Models;

namespace Server.Application;

public interface IGetWagonsUseCase
{
    Task<Result<IReadOnlyList<WagonDto>>> ExecuteAsync(
        DateTime startUtc,
        DateTime endUtc,
        string? timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken,
        int? trainId = null);
}
