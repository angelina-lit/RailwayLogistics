using System;

namespace Api.Application;

public sealed record GetWagonsQueryRequest(
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    int? StationId = null,
    int Direction = 0,
    int? TrainId = null);
