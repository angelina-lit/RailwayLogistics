namespace Station.Web.Services;

public interface IWagonApiClient
{
    Task<WagonApiResponse> GetWagonsAsync(DateTime start, DateTime end, string timeZone, int? stationId, int direction, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StationOptionDto>> GetStationsAsync(CancellationToken cancellationToken = default);
    Task<TrainDetailDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken = default);
}

public record WagonApiResponse(
    IReadOnlyList<WagonDto> Wagons,
    bool IsSuccess,
    string? ErrorMessage = null
);

public record WagonDto(
    string Epc,
    DateTime DepartureTimeUtc,
    DateTime DepartureTimeLocal,
    DateTime? ArrivalTimeUtc,
    DateTime? ArrivalTimeLocal,
    string StationName,
    string EventType,
    int? TrainId,
    string TrainNumber,
    int PositionInTrain
);

public record StationOptionDto(int Id, string Name);

public record TrainDetailDto(
    int Id,
    string Number,
    string StationName,
    DateTime DepartureTimeUtc,
    DateTime ArrivalTimeUtc,
    int Status,
    int WagonCount,
    IReadOnlyList<TrainWagonDto> Wagons
);

public record TrainWagonDto(int PositionInTrain, string InventoryNumber);
