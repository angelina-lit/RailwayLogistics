namespace TrainService.Models;

public sealed record TrainDto(
    int Id,
    string Number,
    string StationName,
    DateTime? DepartureTimeUtc,
    DateTime? ArrivalTimeUtc,
    int Status,
    int WagonCount,
    DateTime? DepartureTimeLocal = null,
    DateTime? ArrivalTimeLocal = null);

public sealed record TrainWagonDto(
    int PositionInTrain,
    string InventoryNumber);
