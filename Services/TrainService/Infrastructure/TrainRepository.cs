using System.Data;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using TrainService.Models;

namespace TrainService.Infrastructure;

public sealed class TrainRepository : ITrainRepository
{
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

    private const string UniqueTrainsSql = @"SELECT DISTINCT t.""Id"", t.""Number"" 
FROM ""Train"" t 
ORDER BY t.""Number"";";

    private readonly ILogger<TrainRepository> _logger;
    private readonly string _connectionString;

    public TrainRepository(string connectionString, ILogger<TrainRepository> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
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
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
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
                  OR (t.""DepartureTimeUtc"" IS NULL AND t.""ArrivalTimeUtc"" IS NULL)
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

    public async Task<TrainDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
        var cmd = new CommandDefinition(TrainSql, new { trainId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<TrainDto>(cmd);
    }

    public async Task<IReadOnlyList<TrainWagonDto>> GetTrainWagonsAsync(int trainId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
        var cmd = new CommandDefinition(TrainWagonsSql, new { trainId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<TrainWagonDto>(cmd);
        return rows.ToList();
    }

    public async Task<IReadOnlyList<(int Id, string Number)>> GetUniqueTrainsAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        
        var cmd = new CommandDefinition(UniqueTrainsSql, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var trains = await connection.QueryAsync<(int Id, string Number)>(cmd);
        return trains.ToList();
    }

    public async Task<bool> UpdateTrainAsync(
        int trainId,
        string number,
        int stationId,
        DateTime? departureTimeUtc,
        DateTime? arrivalTimeUtc,
        int status,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            UPDATE ""Train""
            SET ""Number"" = @number,
                ""StationId"" = @stationId,
                ""DepartureTimeUtc"" = @departureTimeUtc,
                ""ArrivalTimeUtc"" = @arrivalTimeUtc,
                ""Status"" = @status
            WHERE ""Id"" = @trainId";

        var parameters = new
        {
            trainId,
            number,
            stationId,
            departureTimeUtc = departureTimeUtc ?? (object)DBNull.Value,
            arrivalTimeUtc = arrivalTimeUtc ?? (object)DBNull.Value,
            status
        };

        var cmd = new CommandDefinition(sql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(cmd);

        return rowsAffected > 0;
    }

    public async Task<int> CreateTrainAsync(
        string number,
        int stationId,
        DateTime? departureTimeUtc,
        DateTime? arrivalTimeUtc,
        int status,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            INSERT INTO ""Train"" (""Number"", ""StationId"", ""DepartureTimeUtc"", ""ArrivalTimeUtc"", ""Status"")
            VALUES (@number, @stationId, @departureTimeUtc, @arrivalTimeUtc, @status)
            RETURNING ""Id""";

        var parameters = new
        {
            number,
            stationId,
            departureTimeUtc = departureTimeUtc ?? (object)DBNull.Value,
            arrivalTimeUtc = arrivalTimeUtc ?? (object)DBNull.Value,
            status
        };

        var cmd = new CommandDefinition(sql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.ExecuteScalarAsync<int>(cmd);
    }
}
