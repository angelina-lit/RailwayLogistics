using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using Server.Models;

namespace Server.Infrastructure;

public sealed class WagonRepository : IWagonRepository
{
    private const string Sql = @"WITH departures AS (
  SELECT ee.""IdEpc"",
         ee.""Time""   AS ""DepartureTime"",
         ee.""IdPath""
  FROM ""EpcEvent"" ee
  JOIN ""Path"" p ON p.""Id"" = ee.""IdPath""
  JOIN ""Park"" k ON k.""Id"" = p.""IdPark""
  WHERE ee.""Type"" = 1
    AND k.""Type""  = 3
    AND ee.""Time"" BETWEEN @startUtc AND @endUtc
),
arrivals AS (
  SELECT d.""IdEpc"",
         d.""DepartureTime"",
         (
           SELECT MAX(ee2.""Time"")
           FROM ""EpcEvent"" ee2
           WHERE ee2.""IdEpc"" = d.""IdEpc""
             AND ee2.""Type""  = 0
             AND ee2.""Time"" <= d.""DepartureTime""
         ) AS ""ArrivalTime""
  FROM departures d
)
SELECT e.""Number"" AS ""InventoryNumber"",
       a.""ArrivalTime"" AS ""ArrivalTimeUtc"",
       a.""DepartureTime"" AS ""DepartureTimeUtc"",
       (a.""ArrivalTime"" AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal"",
       (a.""DepartureTime"" AT TIME ZONE @timeZone) AS ""DepartureTimeLocal""
FROM arrivals a
JOIN ""Epc"" e ON e.""Id"" = a.""IdEpc""
WHERE e.""Type"" = 1
  AND TRIM(e.""Number"") <> '00000000'
  AND a.""ArrivalTime"" IS NOT NULL
ORDER BY a.""DepartureTime"";";

    private readonly ILogger<WagonRepository> _logger;
    private readonly NpgsqlDataSource _dataSource;

    public WagonRepository(NpgsqlDataSource dataSource, ILogger<WagonRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<IReadOnlyList<WagonDto>> GetDepartedAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        CancellationToken cancellationToken)
    {
        var command = new CommandDefinition(
            Sql,
            new { startUtc, endUtc, timeZone = timeZoneId },
            commandType: CommandType.Text,
            cancellationToken: cancellationToken);

        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<WagonRow>(command);
        var result = rows
            .Select(row => new WagonDto(
                row.InventoryNumber,
                DateTime.SpecifyKind(row.ArrivalTimeUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(row.DepartureTimeUtc, DateTimeKind.Utc),
                row.ArrivalTimeLocal,
                row.DepartureTimeLocal))
            .ToList();

        _logger.LogDebug("Query returned {Count} rows", result.Count);
        return result;
    }

    private sealed record WagonRow(
        string InventoryNumber,
        DateTime ArrivalTimeUtc,
        DateTime DepartureTimeUtc,
        DateTime ArrivalTimeLocal,
        DateTime DepartureTimeLocal);
}
