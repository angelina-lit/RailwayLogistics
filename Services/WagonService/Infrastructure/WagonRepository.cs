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
       COALESCE((SELECT MAX(ee2.""Time"") FROM ""EpcEvent"" ee2 WHERE ee2.""IdEpc"" = e.""Id"" AND ee2.""Type"" = 0), e.""LastArrivalTimeUtc"") AS ""ArrivalTimeUtc"",
       t.""DepartureTimeUtc"" AS ""DepartureTimeUtc"",
       (COALESCE((SELECT MAX(ee2.""Time"") FROM ""EpcEvent"" ee2 WHERE ee2.""IdEpc"" = e.""Id"" AND ee2.""Type"" = 0), e.""LastArrivalTimeUtc"") AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal"",
       (t.""DepartureTimeUtc"" AT TIME ZONE @timeZone) AS ""DepartureTimeLocal"",
       COALESCE(ks.""Name"", a.""StationName"") AS ""StationName"",
       CASE WHEN tw.""TrainId"" IS NOT NULL THEN
         (CASE WHEN t.""Status"" = 1 THEN 'Departed' WHEN t.""Status"" = 2 THEN 'Arrived' ELSE 'Parked' END)
       ELSE 'Parked' END AS ""EventType"",
       tw.""TrainId"",
       t.""Number"" AS ""TrainNumber"",
       COALESCE(tw.""PositionInTrain"", 0) AS ""PositionInTrain""
FROM with_arrival a
JOIN ""Epc"" e ON e.""Id"" = a.""IdEpc""
LEFT JOIN LATERAL (
  SELECT tw2.""TrainId"", tw2.""PositionInTrain"" FROM ""TrainWagon"" tw2
  WHERE tw2.""EpcId"" = a.""IdEpc"" ORDER BY tw2.""TrainId"" LIMIT 1
) tw ON true
LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
LEFT JOIN ""Station"" ks ON ks.""Id"" = t.""StationId""
WHERE TRIM(e.""Number"") <> '00000000'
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
       COALESCE(a.""ArrivalTime"", e.""LastArrivalTimeUtc"") AS ""ArrivalTimeUtc"",
       t.""DepartureTimeUtc"" AS ""DepartureTimeUtc"",
       (COALESCE(a.""ArrivalTime"", e.""LastArrivalTimeUtc"") AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal"",
       (t.""DepartureTimeUtc"" AT TIME ZONE @timeZone) AS ""DepartureTimeLocal"",
       COALESCE(ks.""Name"", a.""StationName"") AS ""StationName"",
       CASE WHEN tw.""TrainId"" IS NOT NULL THEN
         (CASE WHEN t.""Status"" = 1 THEN 'Departed' WHEN t.""Status"" = 2 THEN 'Arrived' ELSE 'Parked' END)
       ELSE 'Parked' END AS ""EventType"",
       tw.""TrainId"",
       t.""Number"" AS ""TrainNumber"",
       COALESCE(tw.""PositionInTrain"", 0) AS ""PositionInTrain""
FROM arrivals a
JOIN ""Epc"" e ON e.""Id"" = a.""IdEpc""
LEFT JOIN LATERAL (
  SELECT tw2.""TrainId"", tw2.""PositionInTrain"" FROM ""TrainWagon"" tw2
  WHERE tw2.""EpcId"" = a.""IdEpc"" ORDER BY tw2.""TrainId"" LIMIT 1
) tw ON true
LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
LEFT JOIN ""Station"" ks ON ks.""Id"" = t.""StationId""
WHERE TRIM(e.""Number"") <> '00000000'
  AND (@trainId::int IS NULL OR tw.""TrainId"" = @trainId)
ORDER BY a.""ArrivalTime"";";

    private const string NoEventsSql = @"
SELECT e.""Number"" AS ""InventoryNumber"",
       e.""LastArrivalTimeUtc"" AS ""ArrivalTimeUtc"",
       t.""DepartureTimeUtc"" AS ""DepartureTimeUtc"",
       (e.""LastArrivalTimeUtc"" AT TIME ZONE @timeZone) AS ""ArrivalTimeLocal"",
       (t.""DepartureTimeUtc"" AT TIME ZONE @timeZone) AS ""DepartureTimeLocal"",
       COALESCE(ks.""Name"", ms.""Name"", '') AS ""StationName"",
       CASE WHEN tw.""TrainId"" IS NOT NULL THEN
         (CASE WHEN t.""Status"" = 1 THEN 'Departed' WHEN t.""Status"" = 2 THEN 'Arrived' ELSE 'Parked' END)
       WHEN e.""StationId"" IS NOT NULL THEN 'Parked'
       ELSE 'NoStation' END AS ""EventType"",
       tw.""TrainId"",
       t.""Number"" AS ""TrainNumber"",
       COALESCE(tw.""PositionInTrain"", 0) AS ""PositionInTrain""
FROM ""Epc"" e
LEFT JOIN LATERAL (
  SELECT tw2.""TrainId"", tw2.""PositionInTrain"" FROM ""TrainWagon"" tw2
  WHERE tw2.""EpcId"" = e.""Id"" ORDER BY tw2.""TrainId"" LIMIT 1
) tw ON true
LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
LEFT JOIN ""Station"" ks ON ks.""Id"" = t.""StationId""
LEFT JOIN ""Station"" ms ON ms.""Id"" = e.""StationId""
WHERE TRIM(e.""Number"") <> '00000000'
  AND NOT EXISTS (SELECT 1 FROM ""EpcEvent"" ee WHERE ee.""IdEpc"" = e.""Id"")
  AND (@stationId::int IS NULL OR e.""StationId"" = @stationId OR t.""StationId"" = @stationId)
  AND (@trainId::int IS NULL OR tw.""TrainId"" = @trainId)";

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
            var cmdNone = new CommandDefinition(NoEventsSql, parameters, commandType: CommandType.Text, cancellationToken: cancellationToken);
            var departed = await connection.QueryAsync<WagonRow>(cmdDep);
            var arrived = await connection.QueryAsync<WagonRow>(cmdArr);
            var noEvents = await connection.QueryAsync<WagonRow>(cmdNone);
            allRows = departed.Concat(arrived).Concat(noEvents).ToList();
        }

        // Для каждого вагона оставляем только последнее событие по времени
        var result = allRows
            .GroupBy(row => row.InventoryNumber)
            .Select(g => g.OrderByDescending(r => r.DepartureTimeUtc ?? r.ArrivalTimeUtc ?? DateTime.MinValue).First())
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
                   COALESCE(ks.""Name"", ms.""Name"", k.""Name"") AS ""StationName"",
                   e.""StationId"" AS ""ManualStationId"",
                   CASE WHEN tw.""TrainId"" IS NOT NULL THEN
                     (CASE WHEN t.""Status"" = 1 THEN 'Departed' WHEN t.""Status"" = 2 THEN 'Arrived' ELSE 'Parked' END)
                   WHEN e.""StationId"" IS NOT NULL THEN 'Parked'
                   ELSE 'NoStation' END AS ""EventType""
            FROM ""Epc"" e
            LEFT JOIN LATERAL (
              SELECT tw2.""TrainId"", tw2.""PositionInTrain"" FROM ""TrainWagon"" tw2
              WHERE tw2.""EpcId"" = e.""Id"" ORDER BY tw2.""TrainId"" LIMIT 1
            ) tw ON true
            LEFT JOIN ""Train"" t ON t.""Id"" = tw.""TrainId""
            LEFT JOIN ""Station"" ks ON ks.""Id"" = t.""StationId""
            LEFT JOIN ""Station"" ms ON ms.""Id"" = e.""StationId""
            LEFT JOIN ""Path"" p ON p.""IdStation"" = (
                SELECT p2.""IdStation"" FROM ""EpcEvent"" ee2
                JOIN ""Path"" p2 ON p2.""Id"" = ee2.""IdPath""
                WHERE ee2.""IdEpc"" = e.""Id""
                ORDER BY ee2.""Time"" DESC LIMIT 1
            )
            LEFT JOIN ""Station"" k ON k.""Id"" = p.""IdStation""
            WHERE TRIM(e.""Number"") = TRIM(@inventoryNumber)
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
            row.EventType,
            row.TrainId,
            row.TrainNumber ?? "",
            row.PositionInTrain,
            row.ManualStationId);
    }

    public async Task<bool> UpdateWagonAsync(string inventoryNumber, int? trainId, int positionInTrain, int? stationId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        // Get current train before any changes (needed for reorder after removal)
        const string getCurrentSql = @"
            SELECT tw.""TrainId"" FROM ""TrainWagon"" tw
            JOIN ""Epc"" e ON e.""Id"" = tw.""EpcId""
            WHERE TRIM(e.""Number"") = TRIM(@inventoryNumber) LIMIT 1";
        var currentTrainId = await connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition(getCurrentSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        _logger.LogInformation("UpdateWagon detach check: inv='{Inv}' newTrainId={NewTrainId} currentTrainId={CurrentTrainId}",
            inventoryNumber, trainId, currentTrainId);

        if (!trainId.HasValue)
        {
            // Remove from any train
            const string deleteSql = @"
                DELETE FROM ""TrainWagon""
                WHERE ""EpcId"" IN (SELECT ""Id"" FROM ""Epc"" WHERE TRIM(""Number"") = TRIM(@inventoryNumber))";
            var deletedRows = await connection.ExecuteAsync(
                new CommandDefinition(deleteSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

            _logger.LogInformation("UpdateWagon detach: deleted {Deleted} TrainWagon rows, currentTrainId={CurrentTrainId}",
                deletedRows, currentTrainId);

            // Reorder remaining wagons in the old train
            if (currentTrainId.HasValue)
            {
                var reordered = await ReorderTrainWagonsAsync(connection, currentTrainId.Value, null, cancellationToken);
                _logger.LogInformation("UpdateWagon reorder: trainId={TrainId} reordered {Count} wagons", currentTrainId.Value, reordered);
            }
            else
            {
                _logger.LogWarning("UpdateWagon detach: currentTrainId is null, skipping reorder for inv='{Inv}'", inventoryNumber);
            }

            // Save manual station assignment
            const string updateStationSql = @"
                UPDATE ""Epc"" SET ""StationId"" = @stationId
                WHERE TRIM(""Number"") = TRIM(@inventoryNumber)";
            await connection.ExecuteAsync(
                new CommandDefinition(updateStationSql, new { inventoryNumber, stationId }, commandType: CommandType.Text, cancellationToken: cancellationToken));
            return true;
        }

        // Clear manual station
        const string clearStationSql = @"
            UPDATE ""Epc"" SET ""StationId"" = NULL
            WHERE TRIM(""Number"") = TRIM(@inventoryNumber)";
        await connection.ExecuteAsync(
            new CommandDefinition(clearStationSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        // Update last arrival time from train only if not already set
        const string updateArrivalSql = @"
            UPDATE ""Epc""
            SET ""LastArrivalTimeUtc"" = (SELECT ""ArrivalTimeUtc""::timestamp FROM ""Train"" WHERE ""Id"" = @trainId)
            WHERE TRIM(""Number"") = TRIM(@inventoryNumber)
              AND ""LastArrivalTimeUtc"" IS NULL
              AND (SELECT ""ArrivalTimeUtc"" FROM ""Train"" WHERE ""Id"" = @trainId) IS NOT NULL";
        await connection.ExecuteAsync(
            new CommandDefinition(updateArrivalSql, new { inventoryNumber, trainId }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        if (currentTrainId == trainId.Value)
        {
            // Same train — no position change needed
            return true;
        }

        // Different train — remove from current, reorder old train, insert into new
        const string deleteOldSql = @"
            DELETE FROM ""TrainWagon""
            WHERE ""EpcId"" IN (SELECT ""Id"" FROM ""Epc"" WHERE TRIM(""Number"") = TRIM(@inventoryNumber))";
        await connection.ExecuteAsync(
            new CommandDefinition(deleteOldSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        // Reorder remaining wagons in the old train
        if (currentTrainId.HasValue)
            await ReorderTrainWagonsAsync(connection, currentTrainId.Value, null, cancellationToken);

        const string maxPosSql = @"
            SELECT COALESCE(MAX(""PositionInTrain""), 0) FROM ""TrainWagon"" WHERE ""TrainId"" = @trainId";
        var maxPos = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(maxPosSql, new { trainId }, commandType: CommandType.Text, cancellationToken: cancellationToken));
        var nextPosition = maxPos + 1;

        // UPSERT: insert or update position if already in target train (idempotent)
        const string insertSql = @"
            INSERT INTO ""TrainWagon"" (""EpcId"", ""TrainId"", ""PositionInTrain"")
            SELECT ""Id"", @trainId, @nextPosition FROM ""Epc""
            WHERE TRIM(""Number"") = TRIM(@inventoryNumber)
            ON CONFLICT (""TrainId"", ""EpcId"") DO UPDATE SET ""PositionInTrain"" = EXCLUDED.""PositionInTrain""";

        var inserted = await connection.ExecuteAsync(
            new CommandDefinition(insertSql, new { inventoryNumber, trainId, nextPosition }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        if (inserted == 0)
        {
            // Diagnostic: check if Epc exists at all
            const string diagSql = @"SELECT COUNT(*) FROM ""Epc"" WHERE TRIM(""Number"") = TRIM(@inventoryNumber)";
            var epcCount = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(diagSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));
            const string diagSql2 = @"SELECT COUNT(*) FROM ""Epc"" WHERE ""Number"" = @inventoryNumber";
            var epcExact = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(diagSql2, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));
            throw new InvalidOperationException(
                $"INSERT returned 0. inv='{inventoryNumber}' len={inventoryNumber?.Length} trainId={trainId} epcTrim={epcCount} epcExact={epcExact}");
        }

        return inserted > 0;
    }

    public async Task<bool> DeleteWagonAsync(string inventoryNumber, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        // Find which train this wagon belongs to (for reorder after delete)
        const string getTrainSql = @"
            SELECT tw.""TrainId"" FROM ""TrainWagon"" tw
            JOIN ""Epc"" e ON e.""Id"" = tw.""EpcId""
            WHERE TRIM(e.""Number"") = TRIM(@inventoryNumber) LIMIT 1";
        var trainId = await connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition(getTrainSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        _logger.LogInformation("DeleteWagon: inv='{Inv}' currentTrainId={TrainId}", inventoryNumber, trainId);

        const string sql = @"
            DELETE FROM ""Epc""
            WHERE TRIM(""Number"") = TRIM(@inventoryNumber)";
        var affected = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        _logger.LogInformation("DeleteWagon: deleted {Affected} Epc rows for inv='{Inv}'", affected, inventoryNumber);

        // Reorder remaining wagons if wagon was in a train
        if (affected > 0 && trainId.HasValue)
        {
            var reordered = await ReorderTrainWagonsAsync(connection, trainId.Value, null, cancellationToken);
            _logger.LogInformation("DeleteWagon reorder: trainId={TrainId} reordered {Count} wagons", trainId.Value, reordered);
        }
        else
        {
            _logger.LogWarning("DeleteWagon: skipping reorder for inv='{Inv}' (affected={Affected}, trainId={TrainId})", inventoryNumber, affected, trainId);
        }

        return affected > 0;
    }

    public async Task<bool> RemoveFromTrainAsync(string inventoryNumber, int trainId, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            // Delete the TrainWagon row for this wagon from the specified train
            const string deleteSql = @"
                DELETE FROM ""TrainWagon""
                WHERE ""TrainId"" = @trainId
                  AND ""EpcId"" IN (
                      SELECT ""Id"" FROM ""Epc""
                      WHERE TRIM(""Number"") = TRIM(@inventoryNumber)
                  )";

            var deleted = await connection.ExecuteAsync(
                new CommandDefinition(deleteSql, new { inventoryNumber, trainId }, transaction: transaction, cancellationToken: cancellationToken));

            _logger.LogInformation("RemoveFromTrain: inv='{Inv}' trainId={TrainId} deleted={Deleted}", inventoryNumber, trainId, deleted);

            if (deleted == 0)
            {
                // Wagon is already not in this train — that's fine, nothing to reorder
                await transaction.CommitAsync(cancellationToken);
                return true;
            }

            // Log positions before reorder
            const string debugSql = @"SELECT ""PositionInTrain"" FROM ""TrainWagon"" WHERE ""TrainId"" = @trainId ORDER BY ""PositionInTrain""";
            var beforePositions = (await connection.QueryAsync<int>(
                new CommandDefinition(debugSql, new { trainId }, transaction: transaction, cancellationToken: cancellationToken))).ToList();
            _logger.LogInformation("RemoveFromTrain before reorder: trainId={TrainId} positions=[{Positions}]",
                trainId, string.Join(", ", beforePositions));

            // Reorder remaining wagons in this train sequentially (1, 2, 3...)
            var reordered = await ReorderTrainWagonsAsync(connection, trainId, transaction, cancellationToken);

            // Log positions after reorder
            var afterPositions = (await connection.QueryAsync<int>(
                new CommandDefinition(debugSql, new { trainId }, transaction: transaction, cancellationToken: cancellationToken))).ToList();
            _logger.LogInformation("RemoveFromTrain after reorder ({Count} wagons): trainId={TrainId} positions=[{Positions}]",
                reordered, trainId, string.Join(", ", afterPositions));

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> CreateWagonAsync(string inventoryNumber, CancellationToken cancellationToken)
    {
        inventoryNumber = inventoryNumber.Trim();

        if (inventoryNumber.Length > 8)
            throw new InvalidOperationException($"Инвентарный номер не может быть длиннее 8 символов (введено {inventoryNumber.Length})");
        if (inventoryNumber.Length == 0)
            throw new InvalidOperationException("Инвентарный номер не может быть пустым");

        const string checkSql = @"SELECT COUNT(*) FROM ""Epc"" WHERE TRIM(""Number"") = @inventoryNumber";
        const string insertSql = @"
            INSERT INTO ""Epc"" (""Id"", ""Number"")
            VALUES ((SELECT COALESCE(MAX(""Id""), 0) + 1 FROM ""Epc""), RPAD(@inventoryNumber, 8))";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var exists = await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(checkSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        if (exists > 0)
            throw new InvalidOperationException($"Вагон с номером {inventoryNumber} уже существует");

        var inserted = await connection.ExecuteAsync(
            new CommandDefinition(insertSql, new { inventoryNumber }, commandType: CommandType.Text, cancellationToken: cancellationToken));

        return inserted > 0;
    }

    private static async Task<int> ReorderTrainWagonsAsync(NpgsqlConnection connection, int trainId, NpgsqlTransaction? transaction, CancellationToken cancellationToken)
    {
        const string selectSql = @"
            SELECT ""EpcId"" FROM ""TrainWagon""
            WHERE ""TrainId"" = @trainId
            ORDER BY ""PositionInTrain"" ASC";

        var epcIds = (await connection.QueryAsync<long>(
            new CommandDefinition(selectSql, new { trainId }, transaction: transaction, cancellationToken: cancellationToken))).ToList();

        const string updateSql = @"
            UPDATE ""TrainWagon"" SET ""PositionInTrain"" = @pos
            WHERE ""TrainId"" = @trainId AND ""EpcId"" = @epcId";

        for (int i = 0; i < epcIds.Count; i++)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(updateSql, new { pos = i + 1, trainId, epcId = epcIds[i] }, transaction: transaction, cancellationToken: cancellationToken));
        }

        return epcIds.Count;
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
        public int? ManualStationId { get; set; }
    }
}
