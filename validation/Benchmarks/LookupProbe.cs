using System.Diagnostics;
using System.Globalization;
using Npgsql;
using PetaPoco;

// One client and one checked-out connection per lane. All variants run the same host.
internal static class LookupProbe
{
    internal static async Task Run(string variant, int round, bool sustained)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
        await using var source = NpgsqlDataSource.Create(cs);
        var sessions = new List<NpgsqlConnection>();
        try
        {
            for (int i = 0; i < 8; i++)
            {
                var session = await source.OpenConnectionAsync();
                sessions.Add(session);
                await using var setup = new NpgsqlCommand("""
                    CREATE TEMP TABLE lookup AS SELECT n AS id, 'Attendee ' || n AS name,
                      (n-1)%100+1 AS venue, n%2=0 AS checked, md5(n::text)::uuid AS token,
                      CASE WHEN n%3=0 THEN NULL ELSE 'ticket' END AS note FROM generate_series(1,10000) n;
                    CREATE UNIQUE INDEX ON lookup(id);
                    ANALYZE lookup;
                    """, session);
                await setup.ExecuteNonQueryAsync();
            }
            var dbs = sessions.Select(s => new Database(s)).ToArray();
            try
            {
                foreach (int lanes in sustained ? new[] { 8 } : new[] { 1, 8 })
                {
                    int count = sustained ? 5000 : 1000;
                    var times = new long[count * lanes];
                    async Task Query(int lane, int iterations)
                    {
                        for (int i = 0; i < iterations; i++)
                        {
                            var start = Stopwatch.GetTimestamp();
                            var row = await dbs[lane].SingleAsync<Attendee>(
                                "SELECT id,name,venue,checked,token,note FROM lookup WHERE id=@0", 42 + lane);
                            times[lane * count + i] = Stopwatch.GetTimestamp() - start;
                            if (row.Id != 42 + lane || row.Token == Guid.Empty) throw new InvalidOperationException();
                        }
                    }
                    Task Batch(int iterations) => Task.WhenAll(Enumerable.Range(0, lanes).Select(i => Query(i, iterations)));
                    await Batch(sustained ? 2000 : 250);
                    using var process = Process.GetCurrentProcess();
                    var cpu = process.TotalProcessorTime;
                    long bytes = GC.GetTotalAllocatedBytes(true);
                    long start = Stopwatch.GetTimestamp();
                    await Batch(count);
                    var elapsed = Stopwatch.GetElapsedTime(start);
                    bytes = GC.GetTotalAllocatedBytes(true) - bytes;
                    cpu = process.TotalProcessorTime - cpu;
                    Array.Sort(times);
                    double Q(int pct) => times[times.Length * pct / 100 - 1] * 1e6 / Stopwatch.Frequency;
                    Console.WriteLine($"{sessions[0].PostgreSqlVersion},{variant},{round},{lanes},{times.Length / elapsed.TotalSeconds:F1},{Q(50):F1},{Q(95):F1},{Q(99):F1},{(double)bytes / times.Length:F1},{cpu.TotalMicroseconds / times.Length:F1}");
                }
            }
            finally
            {
                foreach (var db in dbs) db.Dispose();
            }
        }
        finally
        {
            foreach (var session in sessions) await session.DisposeAsync();
        }
    }

    public class Attendee
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public int Venue { get; set; }
        public bool Checked { get; set; }
        public Guid Token { get; set; }
        public string? Note { get; set; }
    }
}
