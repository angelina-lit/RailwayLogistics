using System;
using System.Collections.Generic;

namespace Client.Domain;

public sealed record Train(
    int Id,
    string Number,
    string StationName,
    DateTime DepartureTimeUtc,
    DateTime ArrivalTimeUtc,
    int Status,
    int WagonCount,
    IReadOnlyList<TrainWagon> Wagons);

public sealed record TrainWagon(
    int PositionInTrain,
    string InventoryNumber);
