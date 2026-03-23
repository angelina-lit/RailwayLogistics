namespace StationService.Models;

public sealed record StationDto(
    int Id,
    string Name);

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
