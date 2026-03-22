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
    // direction: 0=All, 1=Departed, 2=Arrived
    // Departed: ee.Type=1 (departure event), find last arrival before it
    // Arrived:  ee.Type=0 (arrival event), find next departure after it
    private const string DepartedSql = @"WITH departures AS (
  SELECT ee.""IdEpc"",
         ee.""Time""   AS ""DepartureTime"",
         k.""Name""    AS ""StationName""
  FROM ""EpcEvent"" ee
  JOIN ""Path"" p ON p.""Id"" = ee.""IdPath""
  JOIN ""Station"" k ON k.""Id"" = p.""IdStation""
  WHERE ee.""Type"" = 1
    AND (@stationId::int IS NULL OR k.""Id"" = @stationId)
    AND ee.""Time"" BETWEEN @startUtc AND @endUtc
),
with_arrival AS (
  SELECT d.""IdEpc"",
         d.""DepartureTime"",
         d.""StationName"",
         (SELECT MAX(ee2.""Time"") FROM ""EpcEvent"" ee2
          WHERE ee2.""IdEpc"" = d.""IdEpc"" AND ee2.""Type"" = 0
            AND ee2.""Time"" <= d.""DepartureTime"") AS ""ArrivalTime""
  FROM departures d
)
SELECT e.""Number"" AS ""InventoryNumber"",
       a.""ArrivalTime""  AS ""ArrivalTimeUtc"",
       a.""DepartureTime"" AS ""DepartureTimeUtc"",
       (a.""ArrivalTime""  AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal"",
       (a.""DepartureTime"" AT TIME ZONE @timeZone) AS ""DepartureTimeLocal"",
       a.""StationName"",
       'Departed' AS ""EventType"",
       tw.""TrainId"",
       t.""Number"" AS ""TrainNumber"",
       COALESCE(tw.""PositionInTrain"", 0) AS ""PositionInTrain""
FROM with_arrival a
JOIN ""Epc"" e ON e.""Id"" = a.""IdEpc""
LEFT JOIN ""TrainWagon"" tw ON tw.""EpcId"" = a.""IdEpc""
LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
WHERE e.""Type"" = 1
  AND TRIM(e.""Number"") <> '00000000'
  AND a.""ArrivalTime"" IS NOT NULL
ORDER BY a.""DepartureTime"";";

    private const string ArrivedSql = @"WITH arrivals AS (
  SELECT ee.""IdEpc"",
         ee.""Time""   AS ""ArrivalTime"",
         k.""Name""    AS ""StationName""
  FROM ""EpcEvent"" ee
  JOIN ""Path"" p ON p.""Id"" = ee.""IdPath""
  JOIN ""Station"" k ON k.""Id"" = p.""IdStation""
  WHERE ee.""Type"" = 0
    AND (@stationId::int IS NULL OR k.""Id"" = @stationId)
    AND ee.""Time"" BETWEEN @startUtc AND @endUtc
)
SELECT e.""Number"" AS ""InventoryNumber"",
       a.""ArrivalTime""   AS ""ArrivalTimeUtc"",
       NULL::timestamp     AS ""DepartureTimeUtc"",
       (a.""ArrivalTime"" AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal"",
       NULL::timestamp     AS ""DepartureTimeLocal"",
       a.""StationName"",
       'Arrived' AS ""EventType"",
       tw.""TrainId"",
       t.""Number"" AS ""TrainNumber"",
       COALESCE(tw.""PositionInTrain"", 0) AS ""PositionInTrain""
FROM arrivals a
JOIN ""Epc"" e ON e.""Id"" = a.""IdEpc""
LEFT JOIN ""TrainWagon"" tw ON tw.""EpcId"" = a.""IdEpc""
LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
WHERE e.""Type"" = 1
  AND TRIM(e.""Number"") <> '00000000'
ORDER BY a.""ArrivalTime"";";

    private const string StationsSql = @"SELECT ""Id"", ""Name"" FROM ""Station"" WHERE ""Type"" <> 0 ORDER BY ""Name"";";

    private const string TrainSql = @"SELECT t.""Id"", t.""Number"", s.""Name"" AS ""StationName"",
       t.""DepartureTimeUtc"", t.""ArrivalTimeUtc"", t.""Status"",
       (SELECT COUNT(*)::int FROM ""TrainWagon"" tw WHERE tw.""TrainId"" = t.""Id"") AS ""WagonCount""
FROM ""Train"" t
JOIN ""Station"" s ON s.""Id"" = t.""StationId""
WHERE t.""Id"" = @trainId;";

    private const string TrainWagonsSql = @"SELECT tw.""PositionInTrain"", e.""Number"" AS ""InventoryNumber""
FROM ""TrainWagon"" tw
JOIN ""Epc"" e ON e.""Id"" = tw.""EpcId""
WHERE tw.""TrainId"" = @trainId
ORDER BY tw.""PositionInTrain"";";

    private readonly ILogger<WagonRepository> _logger;
    private readonly NpgsqlDataSource _dataSource;

    public WagonRepository(NpgsqlDataSource dataSource, ILogger<WagonRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<IReadOnlyList<WagonDto>> GetWagonsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var parameters = new { startUtc, endUtc, timeZone = timeZoneId, stationId = stationId ?? (object)DBNull.Value };

        List<WagonRow> allRows;

        if (direction == 2) // Arrived only
        {
            var cmd = new CommandDefinition(ArrivedSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
            allRows = (await connection.QueryAsync<WagonRow>(cmd)).ToList();
        }
        else if (direction == 1) // Departed only
        {
            var cmd = new CommandDefinition(DepartedSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
            allRows = (await connection.QueryAsync<WagonRow>(cmd)).ToList();
        }
        else // All
        {
            var cmdDep = new CommandDefinition(DepartedSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
            var cmdArr = new CommandDefinition(ArrivedSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
            var departed = await connection.QueryAsync<WagonRow>(cmdDep);
            var arrived = await connection.QueryAsync<WagonRow>(cmdArr);
            allRows = departed.Concat(arrived).ToList();
        }

        var result = allRows
            .Select(row => new WagonDto(
                row.InventoryNumber,
                row.ArrivalTimeUtc.HasValue ? DateTime.SpecifyKind(row.ArrivalTimeUtc.Value, DateTimeKind.Utc) : DateTime.MinValue,
                row.DepartureTimeUtc.HasValue ? DateTime.SpecifyKind(row.DepartureTimeUtc.Value, DateTimeKind.Utc) : DateTime.MinValue,
                row.ArrivalTimeLocal ?? DateTime.MinValue,
                row.DepartureTimeLocal ?? DateTime.MinValue,
                row.StationName,
                row.EventType,
                row.TrainId,
                row.TrainNumber ?? "",
                row.PositionInTrain))
            .ToList();

        _logger.LogDebug("Query returned {Count} rows", result.Count);
        return result;
    }

    public async Task<IReadOnlyList<StationDto>> GetStationsAsync(CancellationToken cancellationToken)
    {
        var command = new CommandDefinition(
            StationsSql,
            commandType: CommandType.Text,
            cancellationToken: cancellationToken);

        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<StationDto>(command);
        return rows.ToList();
    }

    public async Task<TrainDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var cmd = new CommandDefinition(TrainSql, new { trainId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<TrainDto>(cmd);
    }

    public async Task<IReadOnlyList<TrainWagonDto>> GetTrainWagonsAsync(int trainId, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var cmd = new CommandDefinition(TrainWagonsSql, new { trainId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<TrainWagonDto>(cmd);
        return rows.ToList();
    }

    private sealed record WagonRow(
        string InventoryNumber,
        DateTime? ArrivalTimeUtc,
        DateTime? DepartureTimeUtc,
        DateTime? ArrivalTimeLocal,
        DateTime? DepartureTimeLocal,
        string StationName,
        string EventType,
        int? TrainId,
        string? TrainNumber,
        int PositionInTrain);
}
