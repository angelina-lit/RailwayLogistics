namespace Server.Models;

public sealed record TrainDto(
    int Id,
    string Number,
    string StationName,
    DateTime? DepartureTimeUtc,
    DateTime? ArrivalTimeUtc,
    int Status,
    int WagonCount);

public sealed record TrainWagonDto(
    int PositionInTrain,
    string InventoryNumber);
