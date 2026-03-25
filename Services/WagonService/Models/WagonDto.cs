namespace WagonService.Models;

public sealed record WagonDto(
    string InventoryNumber,
    DateTime ArrivalTimeUtc,
    DateTime DepartureTimeUtc,
    DateTime ArrivalTimeLocal,
    DateTime DepartureTimeLocal,
    string StationName,
    string EventType,
    int? TrainId = null,
    string TrainNumber = "",
    int PositionInTrain = 0,
    int? ManualStationId = null);
