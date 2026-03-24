using System.Data;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using WagonService.Models;

namespace WagonService.Infrastructure;

public sealed class WagonRepository : IWagonRepository
{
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
    AND (@trainId::int IS NULL OR EXISTS (
      SELECT 1 FROM ""TrainWagon"" tw 
      WHERE tw.""EpcId"" = ee.""IdEpc"" AND tw.""TrainId"" = @trainId
    ))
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
  AND (@trainId::int IS NULL OR tw.""TrainId"" = @trainId)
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
    AND (@trainId::int IS NULL OR EXISTS (
      SELECT 1 FROM ""TrainWagon"" tw 
      WHERE tw.""EpcId"" = ee.""IdEpc"" AND tw.""TrainId"" = @trainId
    ))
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
  AND (@trainId::int IS NULL OR tw.""TrainId"" = @trainId)
ORDER BY a.""ArrivalTime"";";

    private readonly ILogger<WagonRepository> _logger;
    private readonly string _connectionString;

    public WagonRepository(string connectionString, ILogger<WagonRepository> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<IReadOnlyList<WagonDto>> GetWagonsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        int direction,
        CancellationToken cancellationToken,
        int? trainId = null)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
        var parameters = new { 
            startUtc, 
            endUtc, 
            timeZone = timeZoneId, 
            stationId = stationId ?? (object)DBNull.Value,
            trainId = trainId ?? (object)DBNull.Value
        };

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

    public async Task<WagonDto?> GetWagonAsync(string inventoryNumber, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT e.""Number"" AS ""InventoryNumber"",
                   tw.""TrainId"",
                   t.""Number"" AS ""TrainNumber"",
                   COALESCE(tw.""PositionInTrain"", 0) AS ""PositionInTrain"",
                   k.""Name"" AS ""StationName""
            FROM ""Epc"" e
            LEFT JOIN ""TrainWagon"" tw ON tw.""EpcId"" = e.""Id""
            LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
            LEFT JOIN ""Path"" p ON p.""IdStation"" = (
                SELECT p2.""IdStation"" FROM ""EpcEvent"" ee2
                JOIN ""Path"" p2 ON p2.""Id"" = ee2.""IdPath""
                WHERE ee2.""IdEpc"" = e.""Id""
                ORDER BY ee2.""Time"" DESC LIMIT 1
            )
            LEFT JOIN ""Station"" k ON k.""Id"" = p.""IdStation""
            WHERE e.""Number"" = @inventoryNumber AND e.""Type"" = 1
            LIMIT 1";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var cmd = new CommandDefinition(sql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var row = await connection.QueryFirstOrDefaultAsync<WagonRow>(cmd);

        if (row == null)
            return null;

        return new WagonDto(
            row.InventoryNumber,
            DateTime.MinValue,
            DateTime.MinValue,
            DateTime.MinValue,
            DateTime.MinValue,
            row.StationName ?? "",
            "",
            row.TrainId,
            row.TrainNumber ?? "",
            row.PositionInTrain);
    }

    public async Task<bool> UpdateWagonAsync(string inventoryNumber, int? trainId, int positionInTrain, CancellationToken cancellationToken)
    {
        const string updateSql = @"
            UPDATE ""TrainWagon""
            SET ""TrainId"" = COALESCE(@trainId, ""TrainId""),
                ""PositionInTrain"" = @positionInTrain
            WHERE ""EpcId"" = (SELECT ""Id"" FROM ""Epc"" WHERE ""Number"" = @inventoryNumber AND ""Type"" = 1)";

        const string insertSql = @"
            INSERT INTO ""TrainWagon"" (""EpcId"", ""TrainId"", ""PositionInTrain"")
            SELECT ""Id"", @trainId, @positionInTrain FROM ""Epc""
            WHERE ""Number"" = @inventoryNumber AND ""Type"" = 1";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var parameters = new { inventoryNumber, trainId, positionInTrain };

        var updated = await connection.ExecuteAsync(
            new CommandDefinition(updateSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken));

        if (updated > 0)
            return true;

        var inserted = await connection.ExecuteAsync(
            new CommandDefinition(insertSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken));

        return inserted > 0;
    }

    public async Task<bool> DeleteWagonAsync(string inventoryNumber, CancellationToken cancellationToken)
    {
        const string sql = @"
            DELETE FROM ""Epc""
            WHERE ""Number"" = @inventoryNumber AND ""Type"" = 1";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var cmd = new CommandDefinition(sql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var affected = await connection.ExecuteAsync(cmd);

        return affected > 0;
    }

    private class WagonRow
    {
        public string InventoryNumber { get; set; } = "";
        public DateTime? ArrivalTimeUtc { get; set; }
        public DateTime? DepartureTimeUtc { get; set; }
        public DateTime? ArrivalTimeLocal { get; set; }
        public DateTime? DepartureTimeLocal { get; set; }
        public string StationName { get; set; } = "";
        public string EventType { get; set; } = "";
        public int? TrainId { get; set; }
        public string? TrainNumber { get; set; }
        public int PositionInTrain { get; set; }
    }
}
