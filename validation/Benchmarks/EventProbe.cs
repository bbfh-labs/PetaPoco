using System.Data;
using System.Diagnostics;
using System.Globalization;
using Npgsql;
using PetaPoco;
using PetaPoco.Core;

internal static class EventProbe
{
    public sealed record Registration
    {
        public long Id { get; set; }
        public Guid Token { get; set; }
        public string? Name { get; set; }
        public DateTime Seen { get; set; }
        public decimal Fee { get; set; }
        public int? Gate { get; set; }
        public bool Active { get; set; }
        public string? Company { get; set; }
    }

    public static async Task Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST") ?? throw new InvalidOperationException();
        await using var connection = new NpgsqlConnection(cs);
        await connection.OpenAsync();
        const string sql = """
            SELECT i::bigint AS id, gen_random_uuid() AS token, 'Guest ' || i AS name,
                timestamptz '2026-01-01 12:00:00+00' + i * interval '1 second' AS seen,
                i * 0.25 AS fee, CASE WHEN i%3<>0 THEN i%12 END AS gate,
                i%2=0 AS active, CASE WHEN i%4<>0 THEN 'Company ' || i%50 END AS company
            FROM generate_series(1,1000) i
            """;
        var mapper = new StandardMapper();
        static Registration Manual(IDataReader r) => new()
        {
            Id = r.GetInt64(0), Token = r.GetGuid(1), Name = r.GetString(2), Seen = r.GetDateTime(3),
            Fee = r.GetDecimal(4), Gate = r.IsDBNull(5) ? null : r.GetInt32(5),
            Active = r.GetBoolean(6), Company = r.IsDBNull(7) ? null : r.GetString(7)
        };
        const int repetitions = 100;
        for (int round = 0; round <= 6; round++)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();
            var emitted = (Func<IDataReader, Registration>)PocoData.ForType(typeof(Registration), mapper)
                .GetFactory(sql, cs, 0, reader.FieldCount, reader, mapper);
            Func<IDataReader, Registration>[] paths = [Manual, emitted];
            long[] ticks = [0, 0], bytes = [0, 0];
            int rows = 0;
            while (await reader.ReadAsync())
            {
                if (emitted(reader) != Manual(reader)) throw new InvalidOperationException("Projection mismatch");
                for (int i = 0; i < 2; i++)
                {
                    int path = (round + rows + i) % 2;
                    var map = paths[path];
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    long start = Stopwatch.GetTimestamp();
                    for (int j = 0; j < repetitions; j++) GC.KeepAlive(map(reader));
                    ticks[path] += Stopwatch.GetTimestamp() - start;
                    bytes[path] += GC.GetAllocatedBytesForCurrentThread() - before;
                }
                rows++;
            }
            if (rows != 1000) throw new InvalidOperationException("Unexpected row count");
            if (round == 0) continue;
            for (int i = 0; i < 2; i++)
            {
                double count = rows * repetitions;
                double ns = ticks[i] * 1e9 / Stopwatch.Frequency / count;
                Console.WriteLine($"{connection.PostgreSqlVersion},{round},{(i == 0 ? "manual" : "emitted")},{ns:F2},{bytes[i] / count:F2}");
            }
        }
    }
}
