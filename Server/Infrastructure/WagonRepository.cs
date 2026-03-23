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

    private const string StationsSql = @"SELECT ""Id"", ""Name"" FROM ""Station"" WHERE ""Type"" <> 0 ORDER BY ""Name"";";

    private const string TrainSql = @"SELECT t.""Id"", t.""Number"", s.""Name"" AS ""StationName"",
       t.""DepartureTimeUtc"", t.""ArrivalTimeUtc"", t.""Status"",
       (SELECT COUNT(*)::int FROM ""TrainWagon"" tw WHERE tw.""TrainId"" = t.""Id"") AS ""WagonCount"",
       NULL::timestamp AS ""DepartureTimeLocal"",
       NULL::timestamp AS ""ArrivalTimeLocal""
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
        CancellationToken cancellationToken,
        int? trainId = null)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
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

    private const string StationDetailSql = @"SELECT s.""Id"", s.""Name"",
       (SELECT COUNT(*)::int FROM ""EpcEvent"" ee JOIN ""Path"" p ON p.""Id""=ee.""IdPath"" WHERE p.""IdStation""=s.""Id"" AND ee.""Type""=1) AS ""TotalDepartures"",
       (SELECT COUNT(*)::int FROM ""EpcEvent"" ee JOIN ""Path"" p ON p.""Id""=ee.""IdPath"" WHERE p.""IdStation""=s.""Id"" AND ee.""Type""=0) AS ""TotalArrivals"",
       (SELECT COUNT(*)::int FROM ""Train"" t WHERE t.""StationId""=s.""Id"") AS ""TotalTrains"",
       (SELECT COUNT(DISTINCT tw.""EpcId"")::int FROM ""TrainWagon"" tw JOIN ""Train"" t ON t.""Id""=tw.""TrainId"" WHERE t.""StationId""=s.""Id"") AS ""TotalWagons""
FROM ""Station"" s WHERE s.""Id""=@stationId;";

    private const string DailyStatsSql = @"
WITH daterange AS (
    SELECT generate_series(
        @startDate::date,
        @endDate::date,
        '1 day'::interval
    )::date AS day
),
departures AS (
    SELECT 
        (ee.""Time"" AT TIME ZONE 'UTC')::date AS day,
        COUNT(*)::int AS cnt,
        COALESCE(ARRAY_AGG(DISTINCT tw.""TrainId"") FILTER (WHERE tw.""TrainId"" IS NOT NULL), ARRAY[]::int[]) AS train_ids,
        COALESCE(ARRAY_AGG(DISTINCT e.""Number"") FILTER (WHERE e.""Number"" IS NOT NULL AND TRIM(e.""Number"") <> '00000000'), ARRAY[]::text[]) AS wagon_ids
    FROM ""EpcEvent"" ee 
    JOIN ""Path"" p ON p.""Id""=ee.""IdPath""
    JOIN ""Epc"" e ON e.""Id""=ee.""IdEpc""
    LEFT JOIN ""TrainWagon"" tw ON tw.""EpcId""=ee.""IdEpc""
    WHERE p.""IdStation""=@stationId 
        AND ee.""Type""=1
        AND ee.""Time"" >= @startTs 
        AND ee.""Time"" <= @endTs
    GROUP BY (ee.""Time"" AT TIME ZONE 'UTC')::date
),
arrivals AS (
    SELECT 
        (ee.""Time"" AT TIME ZONE 'UTC')::date AS day,
        COUNT(*)::int AS cnt,
        COALESCE(ARRAY_AGG(DISTINCT tw.""TrainId"") FILTER (WHERE tw.""TrainId"" IS NOT NULL), ARRAY[]::int[]) AS train_ids,
        COALESCE(ARRAY_AGG(DISTINCT e.""Number"") FILTER (WHERE e.""Number"" IS NOT NULL AND TRIM(e.""Number"") <> '00000000'), ARRAY[]::text[]) AS wagon_ids
    FROM ""EpcEvent"" ee 
    JOIN ""Path"" p ON p.""Id""=ee.""IdPath""
    JOIN ""Epc"" e ON e.""Id""=ee.""IdEpc""
    LEFT JOIN ""TrainWagon"" tw ON tw.""EpcId""=ee.""IdEpc""
    WHERE p.""IdStation""=@stationId 
        AND ee.""Type""=0
        AND ee.""Time"" >= @startTs 
        AND ee.""Time"" <= @endTs
    GROUP BY (ee.""Time"" AT TIME ZONE 'UTC')::date
)
SELECT 
    d.day AS ""Date"",
    COALESCE(dep.cnt, 0)::int AS ""Departures"",
    COALESCE(arr.cnt, 0)::int AS ""Arrivals"",
    COALESCE(dep.train_ids, ARRAY[]::int[]) || COALESCE(arr.train_ids, ARRAY[]::int[]) AS ""TrainIds"",
    COALESCE(dep.wagon_ids, ARRAY[]::text[]) || COALESCE(arr.wagon_ids, ARRAY[]::text[]) AS ""WagonIds""
FROM daterange d
LEFT JOIN departures dep ON dep.day = d.day
LEFT JOIN arrivals arr ON arr.day = d.day
ORDER BY d.day;";    

    private const string EventDateRangeSql = @"SELECT MIN(ee.""Time""), MAX(ee.""Time"")
FROM ""EpcEvent"" ee JOIN ""Path"" p ON p.""Id""=ee.""IdPath""
WHERE p.""IdStation""=@stationId;";

    public async Task<StationDetailDto?> GetStationDetailAsync(int stationId, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var cmd = new CommandDefinition(StationDetailSql, new { stationId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<StationDetailDto>(cmd);
    }

    public async Task<IReadOnlyList<DailyStatsRow>> GetStationDailyStatsAsync(int stationId, DateTime? startUtc, DateTime? endUtc, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        DateTime startFull, endFull;
        if (startUtc.HasValue && endUtc.HasValue)
        {
            startFull = startUtc.Value;
            endFull = endUtc.Value;
        }
        else
        {
            var rangeCmd = new CommandDefinition(EventDateRangeSql, new { stationId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
            var range = await connection.QueryFirstOrDefaultAsync<(DateTime? min, DateTime? max)>(rangeCmd);
            startFull = range.min ?? DateTime.UtcNow.AddDays(-30);
            endFull = range.max ?? DateTime.UtcNow;
        }

        var startDate = startFull.Date;
        var endDate = endFull.Date;

        var startTs = startFull;
        var endTs = endFull;

        var cmd = new CommandDefinition(DailyStatsSql, new { stationId, startDate, endDate, startTs, endTs }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var dynamicRows = await connection.QueryAsync(cmd);
        
        var rows = dynamicRows.Select(row => new DailyStatsRow(
            Date: (DateTime)row.Date,
            Departures: (int)row.Departures,
            Arrivals: (int)row.Arrivals,
            TrainIds: row.TrainIds as int[] ?? Array.Empty<int>(),
            WagonIds: row.WagonIds as string[] ?? Array.Empty<string>()
        )).ToList();
        
        return rows;
    }

    public async Task<IReadOnlyList<(int Id, string Number)>> GetUniqueTrainsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        
        const string sql = @"
            SELECT DISTINCT t.""Id"", t.""Number""
            FROM ""Train"" t
            WHERE t.""Number"" IS NOT NULL 
                AND TRIM(t.""Number"") <> ''
            ORDER BY t.""Number""";
        
        var cmd = new CommandDefinition(sql, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var trains = await connection.QueryAsync<(int Id, string Number)>(cmd);
        return trains.ToList();
    }

    public async Task<IReadOnlyList<TrainDto>> GetTrainsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        int? stationId,
        string? trainNumber,
        int status,
        CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        
        const string sql = @"
            SELECT t.""Id"", t.""Number"", s.""Name"" AS ""StationName"",
                   t.""DepartureTimeUtc"", t.""ArrivalTimeUtc"", t.""Status"",
                   (SELECT COUNT(*)::int FROM ""TrainWagon"" tw WHERE tw.""TrainId"" = t.""Id"") AS ""WagonCount"",
                   (t.""DepartureTimeUtc"" AT TIME ZONE @timeZone) AS ""DepartureTimeLocal"",
                   (t.""ArrivalTimeUtc"" AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal""
            FROM ""Train"" t
            JOIN ""Station"" s ON s.""Id"" = t.""StationId""
            WHERE (@stationId::int IS NULL OR t.""StationId"" = @stationId)
              AND (@trainNumber::text IS NULL OR t.""Number"" = @trainNumber)
              AND (@status::int = 0 OR t.""Status"" = @status)
              AND (
                  (t.""DepartureTimeUtc"" IS NOT NULL AND t.""DepartureTimeUtc"" BETWEEN @startUtc AND @endUtc)
                  OR (t.""ArrivalTimeUtc"" IS NOT NULL AND t.""ArrivalTimeUtc"" BETWEEN @startUtc AND @endUtc)
              )
            ORDER BY COALESCE(t.""DepartureTimeUtc"", t.""ArrivalTimeUtc"")";
        
        var parameters = new {
            startUtc,
            endUtc,
            timeZone = timeZoneId,
            stationId = stationId ?? (object)DBNull.Value,
            trainNumber = trainNumber ?? (object)DBNull.Value,
            status
        };
        
        var cmd = new CommandDefinition(sql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var trains = await connection.QueryAsync<TrainDto>(cmd);
        return trains.ToList();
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
