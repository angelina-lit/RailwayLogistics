using System;
using Server.Application.Common;

namespace Server.Application.Services;

public interface IPeriodService
{
    Result<PeriodContext> Normalize(DateTime start, DateTime end, string? timeZoneId);
}
