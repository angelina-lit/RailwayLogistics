using WagonService.Models;

namespace WagonService.Infrastructure;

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
}
