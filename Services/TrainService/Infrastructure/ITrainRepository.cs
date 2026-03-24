using TrainService.Models;

namespace TrainService.Infrastructure;

public interface ITrainRepository
{
    Task<IReadOnlyList<TrainDto>> GetTrainsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        string? trainNumber,
        int status,
        CancellationToken cancellationToken);

    Task<TrainDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TrainWagonDto>> GetTrainWagonsAsync(int trainId, CancellationToken cancellationToken);

    Task<IReadOnlyList<(int Id, string Number)>> GetUniqueTrainsAsync(CancellationToken cancellationToken);

    Task<bool> UpdateTrainAsync(
        int trainId,
        string number,
        int stationId,
        DateTime? departureTimeUtc,
        DateTime? arrivalTimeUtc,
        int status,
        CancellationToken cancellationToken);

    Task<int> CreateTrainAsync(
        string number,
        int stationId,
        DateTime? departureTimeUtc,
        DateTime? arrivalTimeUtc,
        int status,
        CancellationToken cancellationToken);
}
