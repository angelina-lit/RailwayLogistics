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
    
    Task<WagonDto?> GetWagonAsync(string inventoryNumber, CancellationToken cancellationToken);
    
    Task<bool> UpdateWagonAsync(string inventoryNumber, int? trainId, int positionInTrain, CancellationToken cancellationToken);
    
    Task<bool> DeleteWagonAsync(string inventoryNumber, CancellationToken cancellationToken);
}
