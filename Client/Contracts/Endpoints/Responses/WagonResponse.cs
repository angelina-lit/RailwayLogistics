using System;
using System.Globalization;
using Client.Domain;

namespace Client.Contracts.Endpoints.Responses;

public sealed record WagonResponse(
    string InventoryNumber,
    DateTime ArrivalTimeUtc,
    DateTime DepartureTimeUtc,
    string ArrivalTimeLocal,
    string DepartureTimeLocal,
    string TimeZone,
    string StationName,
    string EventType,
    int? TrainId,
    string TrainNumber,
    int PositionInTrain)
{
    public static WagonResponse FromDomain(Wagon wagon, string timeZoneDisplayName)
    {
        var arrivalLocal = string.IsNullOrWhiteSpace(wagon.ArrivalTimeLocal)
            ? (wagon.ArrivalTimeUtc != DateTime.MinValue ? wagon.ArrivalTimeUtc.ToString("u", CultureInfo.InvariantCulture) : "")
            : wagon.ArrivalTimeLocal;
        var departureLocal = string.IsNullOrWhiteSpace(wagon.DepartureTimeLocal)
            ? (wagon.DepartureTimeUtc != DateTime.MinValue ? wagon.DepartureTimeUtc.ToString("u", CultureInfo.InvariantCulture) : "")
            : wagon.DepartureTimeLocal;

        return new WagonResponse(
            wagon.InventoryNumber,
            wagon.ArrivalTimeUtc,
            wagon.DepartureTimeUtc,
            arrivalLocal,
            departureLocal,
            timeZoneDisplayName,
            wagon.StationName,
            wagon.EventType,
            wagon.TrainId,
            wagon.TrainNumber,
            wagon.PositionInTrain);
    }
}
