using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain;

namespace Client.Application;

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

    Task<IReadOnlyList<StationInfo>> GetStationsAsync(CancellationToken cancellationToken);

    Task<Train?> GetTrainAsync(int trainId, CancellationToken cancellationToken);
}
