using System;
using Server.Application.Common;

namespace Server.Application.Services;

public sealed class PeriodService : IPeriodService
{
    private static readonly TimeSpan MaxAllowedRange = TimeSpan.FromDays(31);

    public Result<PeriodContext> Normalize(DateTime start, DateTime end, string? timeZoneId)
    {
        var normalizedStart = EnsureUtc(start);
        var normalizedEnd = EnsureUtc(end);

        if (normalizedEnd <= normalizedStart)
        {
            return Result<PeriodContext>.Failure(ApplicationError.Validation("The start of the period must be earlier than the end."));
        }

        var range = normalizedEnd - normalizedStart;
        if (range > MaxAllowedRange)
        {
            return Result<PeriodContext>.Failure(ApplicationError.Validation("The requested period cannot exceed 31 days."));
        }

        var effectiveTimeZone = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId!;

        return Result<PeriodContext>.Success(new PeriodContext(normalizedStart, normalizedEnd, effectiveTimeZone));
    }

    private static DateTime EnsureUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
