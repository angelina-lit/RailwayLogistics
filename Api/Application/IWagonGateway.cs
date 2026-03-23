using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Domain;

namespace Api.Application;

public interface IWagonGateway
{
    Task<IReadOnlyList<Wagon>> GetWagonsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken,
        int? trainId = null);
}
