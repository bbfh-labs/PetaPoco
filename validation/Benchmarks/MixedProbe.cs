using System.Diagnostics;
using System.Globalization;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class MixedProbe
{
    internal static async Task Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
        var pool = new NpgsqlConnectionStringBuilder(cs) { Pooling = true, MaxPoolSize = 4, MinPoolSize = 0 }.ConnectionString;
        await using var admin = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(cs) { Pooling = false }.ConnectionString);
        await admin.OpenAsync();
        string table = "mixed_" + Guid.NewGuid().ToString("N");
        async Task Execute(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, admin);
            await cmd.ExecuteNonQueryAsync();
        }
        await Execute($"CREATE TABLE {table}(id int PRIMARY KEY, name text, hits int DEFAULT 0)");
        try
        {
            await Execute($"INSERT INTO {table}(id,name) SELECT i, 'guest' FROM generate_series(1,10000) i");
            const int lanes = 8, count = 500, warmup = 100;
            for (int round = 0; round <= 3; round++)
            foreach (var delay in round % 2 == 0 ? new[] { 0, 2 } : new[] { 2, 0 })
            {
                int iterations = round == 0 ? warmup : count;
                var times = new long[lanes * iterations];
                string pause = delay == 0 ? "" : " CROSS JOIN pg_sleep(0.002)";
                string read = $"SELECT id,name FROM {table}{pause} WHERE id=@0";
                string write = $"UPDATE {table} SET hits=hits+1 WHERE id=@0";
                if (delay != 0) write = $"UPDATE {table} SET hits=hits+1 FROM pg_sleep(0.002) WHERE id=@0";
                async Task Worker(int lane)
                {
                    using var db = new Database(pool, new PostgreSQLDatabaseProvider());
                    for (int i = 0; i < iterations; i++)
                    {
                        int id = (i * 37 + lane * 127) % 10000 + 1;
                        long start = Stopwatch.GetTimestamp();
                        if ((i + lane) % 5 == 0)
                        {
                            if (await db.ExecuteAsync(write, id) != 1) throw new InvalidOperationException();
                        }
                        else
                        {
                            var row = await db.SingleAsync<Row>(read, id);
                            if (row.Id != id || row.Name != "guest") throw new InvalidOperationException();
                        }
                        times[lane * iterations + i] = Stopwatch.GetTimestamp() - start;
                    }
                }
                long started = Stopwatch.GetTimestamp();
                await Task.WhenAll(Enumerable.Range(0, lanes).Select(Worker));
                var elapsed = Stopwatch.GetElapsedTime(started);
                Array.Sort(times);
                double Q(int p) => times[times.Length * p / 100 - 1] * 1000d / Stopwatch.Frequency;
                if (round > 0)
                    Console.WriteLine($"{admin.PostgreSqlVersion},{round},{delay},{times.Length / elapsed.TotalSeconds:F1},{Q(50):F3},{Q(95):F3},{Q(99):F3}");
            }
            await using var verify = new NpgsqlCommand($"SELECT sum(hits) FROM {table}", admin);
            if ((long)(await verify.ExecuteScalarAsync())! != 2 * lanes * (warmup + 3 * count) / 5)
                throw new InvalidOperationException("Lost writes");
        }
        finally { await Execute($"DROP TABLE {table}"); }
    }
}
