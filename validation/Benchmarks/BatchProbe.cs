using System.Diagnostics;
using System.Globalization;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class BatchProbe
{
    internal static async Task Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        await db.OpenSharedConnectionAsync();
        var version = ((NpgsqlConnection)db.Connection).PostgreSqlVersion;
        await db.ExecuteAsync("CREATE TEMP TABLE scans (id int PRIMARY KEY, used boolean DEFAULT false)");
        var ids = Enumerable.Range(101, 1000).ToArray();

        async Task<double> Insert(bool batch)
        {
            int affected = 0;
            var start = Stopwatch.GetTimestamp();
            await db.BeginTransactionAsync();
            try
            {
                if (batch)
                {
                    foreach (var chunk in ids.Chunk(128))
                    {
                        var values = new NpgsqlParameter { Value = chunk };
                        affected += await db.ExecuteAsync("INSERT INTO scans(id) SELECT unnest(@0)", values);
                    }
                }
                else
                {
                    foreach (var id in ids)
                        affected += await db.ExecuteAsync("INSERT INTO scans(id) VALUES (@0)", id);
                }
            }
            finally
            {
                await db.AbortTransactionAsync();
            }
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (affected != ids.Length || await db.ExecuteScalarAsync<int>("SELECT count(*)::int FROM scans") != 0)
                throw new InvalidOperationException("Wrong insert count or failed rollback");
            return ms;
        }

        for (int i = 0; i <= 10; i++)
        {
            foreach (bool batch in new[] { i % 2 == 0, i % 2 != 0 })
            {
                var ms = await Insert(batch);
                if (i > 0) Console.WriteLine($"{version},{i},{(batch ? 8 : 1000)},{ms:F3}");
            }
        }
    }
}
