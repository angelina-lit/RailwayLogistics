using Web.Models;

namespace Web.Services;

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

    Task<UpdateTrainResponse> UpdateTrainAsync(int id, UpdateTrainRequest request, CancellationToken cancellationToken);

    Task<CreateTrainResponse> CreateTrainAsync(CreateTrainRequest request, CancellationToken cancellationToken);
}

public class UpdateTrainRequest
{
    public string Number { get; set; } = string.Empty;
    public int StationId { get; set; }
    public DateTime? DepartureTimeUtc { get; set; }
    public DateTime? ArrivalTimeUtc { get; set; }
    public int Status { get; set; }
}

public class UpdateTrainResponse
{
    public bool Success { get; set; }
    public string? Message { get; set; }
}

public class CreateTrainRequest
{
    public string Number { get; set; } = string.Empty;
    public int StationId { get; set; }
    public DateTime? DepartureTimeUtc { get; set; }
    public DateTime? ArrivalTimeUtc { get; set; }
    public int Status { get; set; }
}

public class CreateTrainResponse
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public int Id { get; set; }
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
    public string? DepartureTimeLocal { get; set; }
    public string? ArrivalTimeLocal { get; set; }
    public int Status { get; set; }
    public int WagonCount { get; set; }
}

// Используем существующие типы из IWagonApiClient
// public class TrainDetailDto - уже существует в IWagonApiClient
// public class TrainWagonDto - уже существует в IWagonApiClient
// public class StationOptionDto - уже существует в IWagonApiClient
