using System;

namespace Client.Domain;

public sealed record Wagon(
    string InventoryNumber,
    DateTime ArrivalTimeUtc,
    DateTime DepartureTimeUtc,
    string ArrivalTimeLocal,
    string DepartureTimeLocal,
    string TimeZoneId,
    string StationName,
    string EventType,
    int? TrainId = null,
    string TrainNumber = "",
    int PositionInTrain = 0);
