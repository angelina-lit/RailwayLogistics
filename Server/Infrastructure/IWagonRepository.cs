using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Server.Models;

namespace Server.Infrastructure;

public interface IWagonRepository
{
    Task<IReadOnlyList<WagonDto>> GetWagonsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken,
        int? trainId = null);

    Task<IReadOnlyList<StationDto>> GetStationsAsync(CancellationToken cancellationToken);

    Task<TrainDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TrainWagonDto>> GetTrainWagonsAsync(int trainId, CancellationToken cancellationToken);
    Task<StationDetailDto?> GetStationDetailAsync(int stationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DailyStatsRow>> GetStationDailyStatsAsync(int stationId, DateTime? startUtc, DateTime? endUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<(int Id, string Number)>> GetUniqueTrainsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<TrainDto>> GetTrainsAsync(DateTime startUtc, DateTime endUtc, string timeZoneId, int? stationId, string? trainNumber, int status, CancellationToken cancellationToken);
}
