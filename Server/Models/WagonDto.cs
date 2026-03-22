namespace Server.Models;

public sealed record WagonDto(
    string InventoryNumber,
    DateTime ArrivalTimeUtc,
    DateTime DepartureTimeUtc,
    DateTime ArrivalTimeLocal,
    DateTime DepartureTimeLocal,
    string StationName,
    string EventType);
