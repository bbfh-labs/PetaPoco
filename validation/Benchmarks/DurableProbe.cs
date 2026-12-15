using System.Diagnostics;
using System.Globalization;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class DurableProbe
{
    private record Badge(Guid Token, int EventId, string Name, DateTime Seen);
    private static readonly PostgreSqlColumn<Badge> Key = PostgreSqlColumn<Badge>.Create("token", x => x.Token);
    private static readonly PostgreSqlColumn<Badge>[] Values =
    [
        PostgreSqlColumn<Badge>.Create("event_id", x => x.EventId),
        PostgreSqlColumn<Badge>.Create("name", x => x.Name),
        PostgreSqlColumn<Badge>.Create("seen", x => x.Seen)
    ];

    public static async Task Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
        using var admin = new Database(cs, new PostgreSQLDatabaseProvider());
        await admin.OpenSharedConnectionAsync();
        var version = ((NpgsqlConnection)admin.Connection).PostgreSqlVersion;
        if (!admin.ExecuteScalar<bool>("SELECT current_setting('fsync')='on' AND current_setting('synchronous_commit')='on'"))
            throw new InvalidOperationException("Durable commit settings required");
        var schema = "bench_" + Guid.NewGuid().ToString("N");
        var table = schema + ".badge";
        const int writers = 4, perWriter = 256, shared = 16;
        var tokens = Enumerable.Range(0, writers * perWriter).Select(_ => Guid.NewGuid()).ToArray();
        var clients = Enumerable.Range(0, writers).Select(_ => new Database(cs, new PostgreSQLDatabaseProvider())).ToArray();
        await admin.ExecuteAsync($"CREATE SCHEMA {schema}");
        try
        {
            await admin.ExecuteAsync($"""
                CREATE TABLE {schema}.events(id integer PRIMARY KEY);
                INSERT INTO {schema}.events VALUES (1),(2);
                CREATE TABLE {table}(
                    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    token uuid UNIQUE NOT NULL, event_id int NOT NULL REFERENCES {schema}.events,
                    name text NOT NULL CHECK (length(name)>0), seen timestamptz NOT NULL, writes int NOT NULL DEFAULT 1);
                CREATE INDEX ON {table}(event_id,seen);
                CREATE FUNCTION {schema}.stamp() RETURNS trigger LANGUAGE plpgsql AS
                $$ BEGIN IF TG_OP='UPDATE' THEN NEW.writes:=OLD.writes+1; END IF; RETURN NEW; END $$;
                CREATE TRIGGER stamp BEFORE INSERT OR UPDATE ON {table} FOR EACH ROW EXECUTE FUNCTION {schema}.stamp()
                """);
            foreach (var db in clients) await db.OpenSharedConnectionAsync();
            string[] modes = ["sequential", "bulk", "upsert"];
            for (int round = 0; round <= 6; round++)
            for (int index = 0; index < modes.Length; index++)
            {
                var mode = modes[(index + round) % modes.Length];
                await admin.ExecuteAsync($"TRUNCATE {table}");
                var data = Enumerable.Range(0, writers).Select(w =>
                    Enumerable.Range(0, perWriter).Select(i => new Badge(
                        tokens[mode == "upsert" && i >= perWriter - shared ? i : w * perWriter + i],
                        w % 2 + 1, $"Guest {w}-{i}", DateTime.UnixEpoch.AddSeconds(i))).ToArray()).ToArray();
                async Task<IReadOnlyList<long>> Write(int w)
                {
                    var db = clients[w];
                    if (mode == "upsert")
                        return await db.BulkUpsertReturningAsync<Badge, long>(table, data[w], Key, Values, "id");
                    if (mode == "bulk")
                        return await db.BulkInsertReturningAsync<Badge, long>(table, data[w], Key, Values, "id");
                    var result = new List<long>();
                    await db.BeginTransactionAsync();
                    try
                    {
                        foreach (var x in data[w])
                            result.Add(await db.ExecuteScalarAsync<long>(
                                $"INSERT INTO {table}(token,event_id,name,seen) VALUES (@0,@1,@2,@3) RETURNING id",
                                x.Token, x.EventId, x.Name, x.Seen));
                    }
                    catch
                    {
                        await db.AbortTransactionAsync();
                        throw;
                    }
                    await db.CompleteTransactionAsync();
                    return result;
                }
                long start = Stopwatch.GetTimestamp();
                var ids = await Task.WhenAll(Enumerable.Range(0, writers).Select(Write));
                var elapsed = Stopwatch.GetElapsedTime(start);
                var saved = admin.Fetch<Saved>($"SELECT token,id,writes FROM {table}").ToDictionary(x => x.Token);
                int expected = writers * perWriter - (mode == "upsert" ? (writers - 1) * shared : 0);
                if (saved.Count != expected || saved.Values.Sum(x => x.Writes) != writers * perWriter)
                    throw new InvalidOperationException("Lost writes");
                for (int w = 0; w < writers; w++)
                    if (!ids[w].SequenceEqual(data[w].Select(x => saved[x.Token].Id)))
                        throw new InvalidOperationException("Wrong key correlation");
                if (round > 0) Console.WriteLine($"{version},{round},{mode},{elapsed.TotalMilliseconds:F3},{saved.Count}");
            }
        }
        finally
        {
            foreach (var db in clients) db.Dispose();
            await admin.ExecuteAsync($"DROP SCHEMA {schema} CASCADE");
        }
    }

    public class Saved
    {
        public Guid Token { get; set; }
        public long Id { get; set; }
        public int Writes { get; set; }
    }
}
