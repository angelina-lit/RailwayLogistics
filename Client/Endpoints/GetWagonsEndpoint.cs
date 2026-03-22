using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Client.Application;
using Client.Contracts.Endpoints.Responses;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using TimeZoneConverter;

namespace Client.Endpoints;

internal sealed class GetWagonsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/wagons", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        string? start,
        string? end,
        string? tz,
        int? stationId,
        IGetWagonsQuery query,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("GetWagons");

        if (!TryParseTimeZone(tz, out var timeZoneContext, out var error))
        {
            return Results.BadRequest(new { error });
        }

        if (!TryParsePeriod(start, end, timeZoneContext.Info, out var startUtc, out var endUtc, out error))
        {
            return Results.BadRequest(new { error });
        }

        try
        {
            var request = new GetWagonsQueryRequest(
                startUtc,
                endUtc,
                timeZoneContext.PostgresId,
                stationId);

            var wagons = await query.ExecuteAsync(request, cancellationToken);
            var response = wagons
                .Select(wagon => WagonResponse.FromDomain(wagon, timeZoneContext.DisplayName))
                .ToList();

            return Results.Ok(response);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
        {
            logger.LogWarning(ex, "Validation error returned from gRPC service");
            return Results.BadRequest(new { error = ex.Status.Detail });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC call failed");
            return Results.Problem("Unable to contact the gRPC service.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static bool TryParsePeriod(string? start, string? end, TimeZoneInfo userTimeZone, out DateTime startUtc, out DateTime endUtc, out string? error)
    {
        error = null;
        if (!TryParseUserTimestamp(start, "start", userTimeZone, out startUtc, out error))
        {
            endUtc = default;
            return false;
        }

        if (!TryParseUserTimestamp(end, "end", userTimeZone, out endUtc, out error))
        {
            return false;
        }

        if (endUtc <= startUtc)
        {
            error = "Parameter 'start' must be earlier than 'end'.";
            return false;
        }

        if (endUtc - startUtc > TimeSpan.FromDays(31))
        {
            error = "Requested period cannot exceed 31 days.";
            return false;
        }

        return true;
    }

    private static bool TryParseTimeZone(string? tz, out TimeZoneContext context, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(tz) || string.Equals(tz, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            context = new TimeZoneContext(TimeZoneOption.Utc, TimeZoneInfo.Utc, "UTC", "UTC");
            return true;
        }

        var canonicalIana = TZConvert.KnownIanaTimeZoneNames
            .FirstOrDefault(name => string.Equals(name, tz, StringComparison.OrdinalIgnoreCase));

        if (canonicalIana is null)
        {
            error = "Parameter 'tz' must be a valid IANA time zone identifier (for example, 'Europe/Moscow').";
            context = default!;
            return false;
        }

        try
        {
            var info = TZConvert.GetTimeZoneInfo(canonicalIana);
            context = new TimeZoneContext(TimeZoneOption.Custom, info, canonicalIana, canonicalIana);
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException || ex is InvalidTimeZoneException)
        {
            error = $"Unable to resolve time zone '{tz}': {ex.Message}";
            context = default!;
            return false;
        }
    }

    private static bool TryParseUserTimestamp(string? value, string parameterName, TimeZoneInfo userTimeZone, out DateTime utc, out string? error)
    {
        const DateTimeStyles styles = DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind;

        if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, styles, out var parsed))
        {
            error = $"Query parameter '{parameterName}' must be a valid ISO-8601 timestamp.";
            utc = default;
            return false;
        }

        try
        {
            utc = ConvertUserTimeToUtc(parsed, userTimeZone);
            error = null;
            return true;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            utc = default;
            return false;
        }
    }

    private static DateTime ConvertUserTimeToUtc(DateTime value, TimeZoneInfo userTimeZone)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            DateTimeKind.Local => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), userTimeZone),
            _ => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), userTimeZone)
        };
    }

    private enum TimeZoneOption
    {
        Utc,
        Custom
    }

    private sealed record TimeZoneContext(TimeZoneOption Option, TimeZoneInfo Info, string PostgresId, string DisplayName);

}
