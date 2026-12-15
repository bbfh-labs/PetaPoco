using System.Data;
using System.Diagnostics;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class BulkChecks
{
    private record Scan(int Id, string? Label, Guid Token, DateTime At, int? Gate);
    private static readonly PostgreSqlColumn<Scan> Key = PostgreSqlColumn<Scan>.Create("Id", s => s.Id);
    private static readonly PostgreSqlColumn<Scan>[] Values =
    [
        PostgreSqlColumn<Scan>.Create("select", s => s.Label),
        PostgreSqlColumn<Scan>.Create("token", s => s.Token),
        PostgreSqlColumn<Scan>.Create("at", s => s.At),
        PostgreSqlColumn<Scan>.Create("gate", s => s.Gate)
    ];

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    public static async Task Run(string cs)
    {
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        await db.OpenSharedConnectionAsync();
        const string table = "pg_temp.Scans";
        await db.ExecuteAsync("""
            CREATE TEMP TABLE "Scans" ("Id" int PRIMARY KEY, "select" text, token uuid,
                at timestamptz, gate int, seq bigint GENERATED ALWAYS AS IDENTITY)
            """);
        var rows = Enumerable.Range(1, 257).Select(i => new Scan(i, i == 1 ? "'); -- @0" : null,
            Guid.NewGuid(), DateTime.UnixEpoch, i % 2 == 0 ? i : null)).ToArray();
        PostgreSqlColumn<Scan>[] all = [Key, .. Values];
        int Count() => db.ExecuteScalar<int>("SELECT count(*)::int FROM \"Scans\"");
        if (await db.BulkInsertAsync(table, Array.Empty<Scan>(), all) != 0) throw new Exception("Empty insert");
        await Expect<ArgumentException>(() => db.BulkInsertAsync("x; DROP TABLE scans", rows, all));
        await Expect<ArgumentException>(() => db.BulkInsertAsync(table, rows, new[] { Key, Key }));
        await Expect<ArgumentOutOfRangeException>(() => db.BulkInsertAsync(table, rows, all, 0));
        await Expect<PostgresException>(() => db.BulkInsertAsync(table, rows.Append(rows[0]), all));
        using var cancellation = new CancellationTokenSource();
        IEnumerable<Scan> Cancel()
        {
            foreach (var row in rows.Take(128)) yield return row;
            cancellation.Cancel();
            yield return rows[128];
        }
        await Expect<OperationCanceledException>(() => db.BulkInsertAsync(table, Cancel(), all, 128, cancellation.Token));
        if (Count() != 0) throw new Exception("Partial commit");

        var spans = new List<Activity>();
        using (var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "BBFH.PetaPoco",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add
        })
        {
            ActivitySource.AddActivityListener(listener);
            if (await db.BulkInsertAsync(table, rows, all) != 257) throw new Exception("Insert count");
        }
        if (spans.Count != 4 || spans.Last().OperationName != "PetaPoco.bulk_insert" ||
            spans.Take(3).Any(s => s.ParentSpanId != spans.Last().SpanId) ||
            spans.Any(s => s.TagObjects.Any() || s.Events.Any()))
            throw new Exception("Span structure or privacy");

        if (db.ExecuteScalar<int>("""
            SELECT count(*)::int FROM "Scans" WHERE seq > 0 AND
            (("Id" = 1 AND "select" = @0 AND token = @1 AND at = @2 AND gate IS NULL)
              OR ("Id" = 2 AND "select" IS NULL AND gate = 2))
            """, rows[0].Label!, rows[0].Token, rows[0].At) != 2) throw new Exception("Data mismatch");

        var changed = rows.Select(s => s with { Label = "new", Gate = -s.Id }).ToArray();
        using (db.GetTransaction())
        {
            if (await db.BulkUpdateAsync(table, changed, Key, Values) != 257 ||
                db.ExecuteScalar<int>("""SELECT count(*)::int FROM "Scans" WHERE gate = -"Id" """) != 257)
                throw new Exception("Update mapping");
        }
        await Expect<DBConcurrencyException>(() => db.BulkUpdateAsync(table,
            changed.Append(changed[0] with { Id = 999 }), Key, Values));
        using (var tx = db.GetTransaction())
        {
            db.Execute("""DELETE FROM "Scans" WHERE "Id" = 257""");
            await Expect<ArgumentException>(() => db.BulkUpdateAsync(table, changed.Take(256).Append(changed[0]), Key, Values));
            tx.Complete();
        }
        if (Count() != 257 || db.ExecuteScalar<int>("""SELECT count(*)::int FROM "Scans" WHERE gate < 0""") != 0)
            throw new Exception("Update rollback or outer transaction ownership");
        if (await db.BulkUpdateAsync(table, changed, Key, Values) != 257 || Count() != 257)
            throw new Exception("Reuse after rollback");
        await db.ExecuteAsync("""
            CREATE TEMP TABLE ambiguous ("Id" int, "select" text);
            INSERT INTO ambiguous VALUES (1, 'old'), (1, 'old')
            """);
        await Expect<DBConcurrencyException>(() => db.BulkUpdateAsync("ambiguous", changed.Take(2), Key, Values.Take(1)));
        if (db.ExecuteScalar<int>("""SELECT count(*)::int FROM ambiguous WHERE "select"='old' """) != 2)
            throw new Exception("Ambiguous update committed");

        await db.ExecuteAsync("""CREATE TEMP TABLE late ("Id" int UNIQUE DEFERRABLE INITIALLY DEFERRED)""");
        await Expect<PostgresException>(() => db.BulkInsertAsync("late", rows.Append(rows[0]), new[] { Key }));
        if (((ITransactionAccessor)db).Transaction != null || db.ExecuteScalar<int>("SELECT count(*)::int FROM late") != 0)
            throw new Exception("Deferred failure retained a transaction or data");
        if (await db.BulkInsertAsync("late", rows, new[] { Key }) != rows.Length)
            throw new Exception("Failed to recover after commit error");

        Console.WriteLine("PASS PostgreSQL bulk insert, update, cancellation, rollback and spans");
    }
}
