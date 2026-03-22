using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Server.Application.Common;
using Server.Models;

namespace Server.Application;

public interface IGetDepartedWagonsUseCase
{
    Task<Result<IReadOnlyList<WagonDto>>> ExecuteAsync(
        DateTime startUtc,
        DateTime endUtc,
        string? timeZoneId,
        int? stationId,
        CancellationToken cancellationToken);
}
