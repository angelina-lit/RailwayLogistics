namespace Web.Services;

public interface IWagonApiClient
{
    Task<WagonApiResponse> GetWagonsAsync(DateTime start, DateTime end, string timeZone, int? stationId, int direction, int? trainId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StationOptionDto>> GetStationsAsync(CancellationToken cancellationToken = default);
    Task<TrainDetailDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken = default);
    Task<StationDetailApiDto?> GetStationDetailAsync(int stationId, string? start = null, string? end = null, CancellationToken cancellationToken = default);
    Task<WagonDetailDto?> GetWagonAsync(string inventoryNumber, CancellationToken cancellationToken = default);
    Task<WagonUpdateResponse> UpdateWagonAsync(string inventoryNumber, UpdateWagonRequest request, CancellationToken cancellationToken = default);
    Task<WagonUpdateResponse> DeleteWagonAsync(string inventoryNumber, CancellationToken cancellationToken = default);
    Task<WagonUpdateResponse> RemoveFromTrainAsync(string inventoryNumber, int trainId, CancellationToken cancellationToken = default);
    Task<WagonUpdateResponse> CreateWagonAsync(string inventoryNumber, CancellationToken cancellationToken = default);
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
    DateTime? DepartureTimeUtc,
    DateTime? ArrivalTimeUtc,
    int Status,
    int WagonCount,
    IReadOnlyList<TrainWagonDto> Wagons
);

public record TrainWagonDto(int PositionInTrain, string InventoryNumber);

public record StationDetailApiDto(
    int Id,
    string Name,
    int TotalDepartures,
    int TotalArrivals,
    int TotalTrains,
    int TotalWagons,
    IReadOnlyList<DailyStatsApiDto> DailyStats
);

public record DailyStatsApiDto(string Date, int Departures, int Arrivals);

public record WagonDetailDto(
    string InventoryNumber,
    string StationName,
    string EventType,
    int? TrainId,
    string TrainNumber,
    int PositionInTrain,
    int? ManualStationId = null
);

public record UpdateWagonRequest(
    int? TrainId,
    int PositionInTrain,
    int? StationId = null
);

public record WagonUpdateResponse(
    bool Success,
    string Message
);
