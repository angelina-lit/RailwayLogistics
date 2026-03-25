using System.Data;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using StationService.Models;

namespace StationService.Infrastructure;

public sealed class StationRepository : IStationRepository
{
    private const string StationsSql = @"SELECT ""Id"", ""Name"" FROM ""Station"" WHERE ""Type"" <> 0 ORDER BY ""Name"";";

    private const string StationDetailSql = @"SELECT s.""Id"", s.""Name"",
       (SELECT COUNT(*)::int FROM ""EpcEvent"" ee JOIN ""Path"" p ON p.""Id""=ee.""IdPath"" WHERE p.""IdStation""=s.""Id"" AND ee.""Type""=1) AS ""TotalDepartures"",
       (SELECT COUNT(*)::int FROM ""EpcEvent"" ee JOIN ""Path"" p ON p.""Id""=ee.""IdPath"" WHERE p.""IdStation""=s.""Id"" AND ee.""Type""=0) AS ""TotalArrivals"",
       (SELECT COUNT(*)::int FROM ""Train"" t WHERE t.""StationId""=s.""Id"") AS ""TotalTrains"",
       (SELECT COUNT(DISTINCT ee.""IdEpc"")::int FROM ""EpcEvent"" ee JOIN ""Path"" p ON p.""Id""=ee.""IdPath"" JOIN ""Epc"" e ON e.""Id""=ee.""IdEpc"" AND e.""Type""=1 WHERE p.""IdStation""=s.""Id"") AS ""TotalWagons""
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

    private readonly ILogger<StationRepository> _logger;
    private readonly string _connectionString;

    public StationRepository(string connectionString, ILogger<StationRepository> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<IReadOnlyList<StationDto>> GetStationsAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
        var command = new CommandDefinition(
            StationsSql,
            commandType: CommandType.Text,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<StationDto>(command);
        return rows.ToList();
    }

    public async Task<StationDetailDto?> GetStationDetailAsync(int stationId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
        var cmd = new CommandDefinition(StationDetailSql, new { stationId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<StationDetailDto>(cmd);
    }

    public async Task<IReadOnlyList<DailyStatsRow>> GetStationDailyStatsAsync(
        int stationId, 
        DateTime? startUtc, 
        DateTime? endUtc, 
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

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
}
