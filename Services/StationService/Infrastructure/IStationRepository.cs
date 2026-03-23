using StationService.Models;

namespace StationService.Infrastructure;

public interface IStationRepository
{
    Task<IReadOnlyList<StationDto>> GetStationsAsync(CancellationToken cancellationToken);
    
    Task<StationDetailDto?> GetStationDetailAsync(int stationId, CancellationToken cancellationToken);
    
    Task<IReadOnlyList<DailyStatsRow>> GetStationDailyStatsAsync(
        int stationId, 
        DateTime? startUtc, 
        DateTime? endUtc, 
        CancellationToken cancellationToken);
}
