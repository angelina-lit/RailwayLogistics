namespace Server.Models;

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

public sealed record StationDetailDto(
    int Id,
    string Name,
    int TotalDepartures,
    int TotalArrivals,
    int TotalTrains,
    int TotalWagons);

public sealed record DailyStatsRow(
    DateTime Date,
    int Departures,
    int Arrivals,
    int[] TrainIds,
    string[] WagonIds);
