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
    
    Task<bool> UpdateWagonAsync(string inventoryNumber, int? trainId, int positionInTrain, int? stationId, CancellationToken cancellationToken);

    Task<bool> DeleteWagonAsync(string inventoryNumber, CancellationToken cancellationToken);

    Task<bool> RemoveFromTrainAsync(string inventoryNumber, int trainId, CancellationToken cancellationToken);

    Task<bool> CreateWagonAsync(string inventoryNumber, CancellationToken cancellationToken);
}
