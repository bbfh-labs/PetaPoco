using System.Diagnostics;
using System.Globalization;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class BulkProbe
{
    private record Scan(int Id, Guid Token, string Name);
    private static readonly PostgreSqlColumn<Scan> Key = PostgreSqlColumn<Scan>.Create("id", x => x.Id);
    private static readonly PostgreSqlColumn<Scan>[] Values =
    [
        PostgreSqlColumn<Scan>.Create("token", x => x.Token),
        PostgreSqlColumn<Scan>.Create("name", x => x.Name)
    ];

    internal static async Task Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        await db.OpenSharedConnectionAsync();
        var connection = (NpgsqlConnection)db.Connection;
        await db.ExecuteAsync("CREATE TEMP TABLE scans(id int PRIMARY KEY, token uuid UNIQUE, name text NOT NULL)");
        var rows = Enumerable.Range(1, 1000).Select(i => new Scan(i, Guid.NewGuid(), $"Guest {i}")).ToArray();
        PostgreSqlColumn<Scan>[] columns = [Key, .. Values];
        string[] modes = ["insert", "bulk_insert", "copy", "update", "bulk_update"];
        for (int round = 0; round <= modes.Length; round++)
        for (int i = 0; i < modes.Length; i++)
        {
            var mode = modes[(i + round) % modes.Length];
            await db.BeginTransactionAsync();
            try
            {
                if (mode.EndsWith("update", StringComparison.Ordinal))
                    await db.ExecuteAsync("INSERT INTO scans SELECT i, gen_random_uuid(), '' FROM generate_series(1,1000) i");
                long bytes = GC.GetTotalAllocatedBytes(true);
                long start = Stopwatch.GetTimestamp();
                int count = 0;
                switch (mode)
                {
                    case "bulk_insert":
                        count = await db.BulkInsertAsync("scans", rows, columns);
                        break;
                    case "bulk_update":
                        count = await db.BulkUpdateAsync("scans", rows, Key, Values);
                        break;
                    case "copy":
                        await using (var writer = await connection.BeginBinaryImportAsync("COPY scans(id, token, name) FROM STDIN (FORMAT BINARY)"))
                        {
                            foreach (var row in rows)
                            {
                                await writer.StartRowAsync();
                                await writer.WriteAsync(row.Id);
                                await writer.WriteAsync(row.Token);
                                await writer.WriteAsync(row.Name);
                            }
                            count = (int)await writer.CompleteAsync();
                        }
                        break;
                    default:
                        string sql = mode == "insert" ? "INSERT INTO scans VALUES (@0,@1,@2)" :
                            "UPDATE scans SET token=@1,name=@2 WHERE id=@0";
                        foreach (var row in rows) count += await db.ExecuteAsync(sql, row.Id, row.Token, row.Name);
                        break;
                }
                var elapsed = Stopwatch.GetElapsedTime(start);
                bytes = GC.GetTotalAllocatedBytes(true) - bytes;
                if (count != rows.Length || db.ExecuteScalar<int>(
                    "SELECT count(*)::int FROM scans WHERE name = 'Guest ' || id AND token IS NOT NULL") != rows.Length)
                    throw new InvalidOperationException("Unexpected rows");
                if (round > 0) Console.WriteLine($"{connection.PostgreSqlVersion},{round},{mode},{elapsed.TotalMilliseconds:F3},{bytes}");
            }
            finally { await db.AbortTransactionAsync(); }
            if (db.ExecuteScalar<int>("SELECT count(*)::int FROM scans") != 0)
                throw new InvalidOperationException("Rollback failed");
        }
    }
}
