using Npgsql;

var connStr = "Host=localhost;Port=5432;Database=scheduler;Username=postgres;Password=postgres";
await using var ds = NpgsqlDataSource.Create(connStr);

var mode = args.Length > 0 ? args[0] : "schema";

if (mode == "schema")
{
    Console.WriteLine("=== TABLES ===");
    await using var cmd1 = ds.CreateCommand(
        "SELECT table_name FROM information_schema.tables WHERE table_schema='public' ORDER BY table_name");
    await using var r1 = await cmd1.ExecuteReaderAsync();
    while (await r1.ReadAsync()) Console.WriteLine($"  {r1.GetString(0)}");
    await r1.CloseAsync();

    Console.WriteLine("\n=== COLUMNS (EpcEvent) ===");
    await using var cmd2 = ds.CreateCommand(
        "SELECT column_name, data_type FROM information_schema.columns WHERE table_name='EpcEvent' ORDER BY ordinal_position");
    await using var r2 = await cmd2.ExecuteReaderAsync();
    while (await r2.ReadAsync()) Console.WriteLine($"  {r2.GetString(0)} ({r2.GetString(1)})");
    await r2.CloseAsync();

    Console.WriteLine("\n=== COLUMNS (Epc) ===");
    await using var cmd3 = ds.CreateCommand(
        "SELECT column_name, data_type FROM information_schema.columns WHERE table_name='Epc' ORDER BY ordinal_position");
    await using var r3 = await cmd3.ExecuteReaderAsync();
    while (await r3.ReadAsync()) Console.WriteLine($"  {r3.GetString(0)} ({r3.GetString(1)})");
    await r3.CloseAsync();

    Console.WriteLine("\n=== COLUMNS (Path) ===");
    await using var cmd4 = ds.CreateCommand(
        "SELECT column_name, data_type FROM information_schema.columns WHERE table_name='Path' ORDER BY ordinal_position");
    await using var r4 = await cmd4.ExecuteReaderAsync();
    while (await r4.ReadAsync()) Console.WriteLine($"  {r4.GetString(0)} ({r4.GetString(1)})");
    await r4.CloseAsync();

    Console.WriteLine("\n=== COLUMNS (Station) ===");
    await using var cmd5 = ds.CreateCommand(
        "SELECT column_name, data_type FROM information_schema.columns WHERE table_name='Station' ORDER BY ordinal_position");
    await using var r5 = await cmd5.ExecuteReaderAsync();
    while (await r5.ReadAsync()) Console.WriteLine($"  {r5.GetString(0)} ({r5.GetString(1)})");
    await r5.CloseAsync();

    Console.WriteLine("\n=== ROW COUNTS ===");
    foreach (var tbl in new[] { "Epc", "EpcEvent", "Path", "Station" })
    {
        await using var cmdC = ds.CreateCommand($"SELECT COUNT(*) FROM \"{tbl}\"");
        var cnt = await cmdC.ExecuteScalarAsync();
        Console.WriteLine($"  {tbl}: {cnt}");
    }

    Console.WriteLine("\n=== EPC TYPES ===");
    await using var cmd6 = ds.CreateCommand("SELECT \"Type\", COUNT(*) FROM \"Epc\" GROUP BY \"Type\"");
    await using var r6 = await cmd6.ExecuteReaderAsync();
    while (await r6.ReadAsync()) Console.WriteLine($"  Type={r6.GetInt32(0)}: {r6.GetInt64(1)}");
    await r6.CloseAsync();

    Console.WriteLine("\n=== EVENT DATE RANGE ===");
    await using var cmd7 = ds.CreateCommand("SELECT MIN(\"Time\"), MAX(\"Time\") FROM \"EpcEvent\"");
    await using var r7 = await cmd7.ExecuteReaderAsync();
    if (await r7.ReadAsync()) Console.WriteLine($"  {r7.GetDateTime(0)} to {r7.GetDateTime(1)}");
    await r7.CloseAsync();

    Console.WriteLine("\n=== SAMPLE EPC (wagons, Type=1, first 5) ===");
    await using var cmd8 = ds.CreateCommand("SELECT \"Id\", \"Number\" FROM \"Epc\" WHERE \"Type\"=1 AND TRIM(\"Number\")<>'00000000' LIMIT 5");
    await using var r8 = await cmd8.ExecuteReaderAsync();
    while (await r8.ReadAsync()) Console.WriteLine($"  Id={r8.GetInt32(0)} Number={r8.GetString(1)}");
    await r8.CloseAsync();
}
else if (mode == "migrate")
{
    Console.WriteLine("=== MIGRATION: Train entity + data reduction ===");

    await using var conn = await ds.OpenConnectionAsync();
    await using var tx = await conn.BeginTransactionAsync();

    try
    {
        // Step 1: Create Train table
        Console.WriteLine("1. Creating Train table...");
        await Execute(conn, @"
            CREATE TABLE IF NOT EXISTS ""Train"" (
                ""Id""             SERIAL PRIMARY KEY,
                ""Number""         VARCHAR(50) NOT NULL,
                ""StationId""      INT REFERENCES ""Station""(""Id""),
                ""DepartureTimeUtc"" TIMESTAMP WITH TIME ZONE,
                ""ArrivalTimeUtc""   TIMESTAMP WITH TIME ZONE,
                ""Status""         INT NOT NULL DEFAULT 0
            );");

        // Step 2: Create TrainWagon junction table
        Console.WriteLine("2. Creating TrainWagon table...");
        await Execute(conn, @"
            CREATE TABLE IF NOT EXISTS ""TrainWagon"" (
                ""Id""              SERIAL PRIMARY KEY,
                ""TrainId""         INT NOT NULL REFERENCES ""Train""(""Id"") ON DELETE CASCADE,
                ""EpcId""           INT NOT NULL,
                ""PositionInTrain"" INT NOT NULL,
                UNIQUE(""TrainId"", ""EpcId"")
            );");

        // Step 3: Select 60 representative wagons (good distribution across events)
        Console.WriteLine("3. Selecting representative wagons...");
        await Execute(conn, @"
            CREATE TEMP TABLE keep_epcs AS
            SELECT e.""Id""
            FROM ""Epc"" e
            WHERE e.""Type"" = 1
              AND TRIM(e.""Number"") <> '00000000'
              AND EXISTS (SELECT 1 FROM ""EpcEvent"" ee WHERE ee.""IdEpc"" = e.""Id"" AND ee.""Type"" = 1)
              AND EXISTS (SELECT 1 FROM ""EpcEvent"" ee WHERE ee.""IdEpc"" = e.""Id"" AND ee.""Type"" = 0)
            ORDER BY RANDOM()
            LIMIT 60;");

        var cntKeep = await Scalar(conn, "SELECT COUNT(*) FROM keep_epcs");
        Console.WriteLine($"   Keeping {cntKeep} wagons");

        // Step 4: Delete events for wagons we're removing
        Console.WriteLine("4. Deleting excess EpcEvent rows...");
        var delEvents = await Execute(conn, @"
            DELETE FROM ""EpcEvent""
            WHERE ""IdEpc"" NOT IN (SELECT ""Id"" FROM keep_epcs)
              AND ""IdEpc"" IN (SELECT ""Id"" FROM ""Epc"" WHERE ""Type"" = 1);");
        Console.WriteLine($"   Deleted {delEvents} events");

        // Step 5: Delete excess Epc rows (wagons only, keep Type=0)
        Console.WriteLine("5. Deleting excess Epc rows...");
        var delEpcs = await Execute(conn, @"
            DELETE FROM ""Epc""
            WHERE ""Type"" = 1
              AND ""Id"" NOT IN (SELECT ""Id"" FROM keep_epcs);");
        Console.WriteLine($"   Deleted {delEpcs} epcs");

        // Step 6: Build trains from departure events grouped by (station, ~5 min window)
        Console.WriteLine("6. Building trains from departure events...");
        await Execute(conn, @"
            CREATE TEMP TABLE departure_groups AS
            WITH ordered AS (
                SELECT ee.""IdEpc"",
                       ee.""Time"",
                       ee.""NumberInOrder"",
                       p.""IdStation"",
                       ee.""IdPath""
                FROM ""EpcEvent"" ee
                JOIN ""Path"" p ON p.""Id"" = ee.""IdPath""
                WHERE ee.""Type"" = 1
                  AND ee.""IdEpc"" IN (SELECT ""Id"" FROM keep_epcs)
            ),
            with_grp AS (
                SELECT *,
                       DENSE_RANK() OVER (
                           ORDER BY ""IdStation"",
                                    DATE_TRUNC('hour', ""Time"") + INTERVAL '5 min' * FLOOR(EXTRACT(MINUTE FROM ""Time"") / 5)
                       ) AS grp
                FROM ordered
            )
            SELECT grp, ""IdStation"", ""IdEpc"", ""NumberInOrder"", ""Time""
            FROM with_grp;");

        // Step 7: Insert trains
        Console.WriteLine("7. Inserting Train records...");
        await Execute(conn, @"
            INSERT INTO ""Train"" (""Number"", ""StationId"", ""DepartureTimeUtc"", ""Status"")
            SELECT 'TR-' || LPAD(grp::text, 4, '0'),
                   ""IdStation"",
                   MIN(""Time""),
                   1
            FROM departure_groups
            GROUP BY grp, ""IdStation""
            HAVING COUNT(*) >= 2
            ORDER BY grp;");

        var trainCnt = await Scalar(conn, "SELECT COUNT(*) FROM \"Train\"");
        Console.WriteLine($"   Created {trainCnt} trains");

        // Step 8: Insert TrainWagon links
        Console.WriteLine("8. Linking wagons to trains...");
        await Execute(conn, @"
            INSERT INTO ""TrainWagon"" (""TrainId"", ""EpcId"", ""PositionInTrain"")
            SELECT t.""Id"", dg.""IdEpc"",
                   ROW_NUMBER() OVER (PARTITION BY t.""Id"" ORDER BY dg.""NumberInOrder"", dg.""Time"")
            FROM departure_groups dg
            JOIN ""Train"" t ON t.""Number"" = 'TR-' || LPAD(dg.grp::text, 4, '0')
                            AND t.""StationId"" = dg.""IdStation""
            ON CONFLICT (""TrainId"", ""EpcId"") DO NOTHING;");

        var linkCnt = await Scalar(conn, "SELECT COUNT(*) FROM \"TrainWagon\"");
        Console.WriteLine($"   Created {linkCnt} train-wagon links");

        // Step 9: Set arrival times on trains from arrival events
        Console.WriteLine("9. Setting arrival times on trains...");
        await Execute(conn, @"
            UPDATE ""Train"" t
            SET ""ArrivalTimeUtc"" = sub.arr
            FROM (
                SELECT tw.""TrainId"", MIN(ee.""Time"") AS arr
                FROM ""TrainWagon"" tw
                JOIN ""EpcEvent"" ee ON ee.""IdEpc"" = tw.""EpcId"" AND ee.""Type"" = 0
                JOIN ""Train"" tr ON tr.""Id"" = tw.""TrainId""
                WHERE ee.""Time"" <= tr.""DepartureTimeUtc""
                GROUP BY tw.""TrainId""
            ) sub
            WHERE t.""Id"" = sub.""TrainId"";");

        await tx.CommitAsync();
        Console.WriteLine("\n=== MIGRATION COMPLETE ===");

        // Summary
        var finalEpc = await Scalar(conn, "SELECT COUNT(*) FROM \"Epc\" WHERE \"Type\"=1");
        var finalEvents = await Scalar(conn, "SELECT COUNT(*) FROM \"EpcEvent\"");
        var finalTrains = await Scalar(conn, "SELECT COUNT(*) FROM \"Train\"");
        var finalLinks = await Scalar(conn, "SELECT COUNT(*) FROM \"TrainWagon\"");
        Console.WriteLine($"  Wagons: {finalEpc}");
        Console.WriteLine($"  Events: {finalEvents}");
        Console.WriteLine($"  Trains: {finalTrains}");
        Console.WriteLine($"  Train-Wagon links: {finalLinks}");
    }
    catch (Exception ex)
    {
        await tx.RollbackAsync();
        Console.WriteLine($"MIGRATION FAILED: {ex.Message}");
        Console.WriteLine(ex.StackTrace);
    }
}
else if (mode == "rename-stations")
{
    Console.WriteLine("=== Renaming stations to real Russian names ===");
    await using var conn = await ds.OpenConnectionAsync();

    // First check current names
    Console.WriteLine("Current stations:");
    await using var cmdList = ds.CreateCommand("SELECT \"Id\", \"Name\" FROM \"Station\" ORDER BY \"Id\"");
    await using var rList = await cmdList.ExecuteReaderAsync();
    var stationIds = new List<int>();
    while (await rList.ReadAsync())
    {
        Console.WriteLine($"  Id={rList.GetInt32(0)} Name={rList.GetString(1)}");
        stationIds.Add(rList.GetInt32(0));
    }
    await rList.CloseAsync();

    // Widen column to fit longer names
    await using var alter = ds.CreateCommand("ALTER TABLE \"Station\" ALTER COLUMN \"Name\" TYPE VARCHAR(100)");
    await alter.ExecuteNonQueryAsync();
    Console.WriteLine("  Widened Name column to VARCHAR(100)");

    var realNames = new Dictionary<int, string>();
    var names = new[] { "Екатеринбург-Сортировочный", "Челябинск-Главный", "Курган", "Тюмень", "Нижний Тагил", "Каменск-Уральский", "Серов-Сортировочный" };
    for (int i = 0; i < stationIds.Count && i < names.Length; i++)
        realNames[stationIds[i]] = names[i];

    foreach (var kv in realNames)
    {
        await using var upd = ds.CreateCommand();
        upd.CommandText = $"UPDATE \"Station\" SET \"Name\" = '{kv.Value}' WHERE \"Id\" = {kv.Key}";
        await upd.ExecuteNonQueryAsync();
        Console.WriteLine($"  Station {kv.Key} => {kv.Value}");
    }

    Console.WriteLine("Done!");
}
else if (mode == "verify")
{
    Console.WriteLine("=== VERIFICATION ===");
    await using var conn = await ds.OpenConnectionAsync();

    var trains = await Scalar(conn, "SELECT COUNT(*) FROM \"Train\"");
    var links = await Scalar(conn, "SELECT COUNT(*) FROM \"TrainWagon\"");
    Console.WriteLine($"Trains: {trains}, Links: {links}");

    Console.WriteLine("\nSample train with wagons:");
    await using var cmd = ds.CreateCommand(@"
        SELECT t.""Id"", t.""Number"", s.""Name"", t.""DepartureTimeUtc"",
               tw.""PositionInTrain"", e.""Number"" AS ""WagonNumber""
        FROM ""Train"" t
        JOIN ""Station"" s ON s.""Id"" = t.""StationId""
        JOIN ""TrainWagon"" tw ON tw.""TrainId"" = t.""Id""
        JOIN ""Epc"" e ON e.""Id"" = tw.""EpcId""
        WHERE t.""Id"" = (SELECT MIN(""Id"") FROM ""Train"")
        ORDER BY tw.""PositionInTrain""");
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync())
        Console.WriteLine($"  Train {r.GetString(1)} @ {r.GetString(2)} | Pos {r.GetInt32(4)}: {r.GetString(5).Trim()}");
}
else
{
    Console.WriteLine($"Unknown mode: {mode}");
}

static async Task<int> Execute(NpgsqlConnection conn, string sql)
{
    await using var cmd = conn.CreateCommand();
    cmd.CommandText = sql;
    cmd.CommandTimeout = 120;
    return await cmd.ExecuteNonQueryAsync();
}

static async Task<object?> Scalar(NpgsqlConnection conn, string sql)
{
    await using var cmd = conn.CreateCommand();
    cmd.CommandText = sql;
    cmd.CommandTimeout = 60;
    return await cmd.ExecuteScalarAsync();
}
