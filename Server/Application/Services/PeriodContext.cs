using System;

namespace Server.Application.Services;

public sealed record PeriodContext(DateTime StartUtc, DateTime EndUtc, string TimeZoneId);
