using Station.Web.Models;

namespace Station.Web.Services;

public interface ITrainApiClient
{
    Task<TrainListResponse> GetTrainsAsync(
        DateTime startDate,
        DateTime endDate,
        string timeZone,
        int? stationId,
        string? trainNumber,
        int status,
        CancellationToken cancellationToken);

    Task<TrainDetailDto?> GetTrainAsync(int id, CancellationToken cancellationToken);
    
    Task<List<StationOptionDto>> GetStationsAsync(CancellationToken cancellationToken);
    
    Task<List<TrainOption>> GetUniqueTrainsAsync(CancellationToken cancellationToken);
}

public class TrainListResponse
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public List<TrainDto> Trains { get; set; } = new();
}

public class TrainDto
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public string StationName { get; set; } = string.Empty;
    public DateTime? DepartureTimeUtc { get; set; }
    public DateTime? ArrivalTimeUtc { get; set; }
    public DateTime? DepartureTimeLocal { get; set; }
    public DateTime? ArrivalTimeLocal { get; set; }
    public int Status { get; set; }
    public int WagonCount { get; set; }
}

// Используем существующие типы из IWagonApiClient
// public class TrainDetailDto - уже существует в IWagonApiClient
// public class TrainWagonDto - уже существует в IWagonApiClient
// public class StationOptionDto - уже существует в IWagonApiClient
