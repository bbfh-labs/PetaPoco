using System.Data;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class ReturningChecks
{
    private record Guest(Guid Token, string? Label);
    private static readonly PostgreSqlColumn<Guest> Key = PostgreSqlColumn<Guest>.Create("token", x => x.Token);
    private static readonly PostgreSqlColumn<Guest>[] Values = [PostgreSqlColumn<Guest>.Create("label", x => x.Label)];

    internal static async Task Run(string cs)
    {
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        await db.OpenSharedConnectionAsync();
        await db.ExecuteAsync("""
            CREATE TEMP TABLE guests (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                token uuid UNIQUE NOT NULL, label text CHECK (label <> 'invalid'),
                ticket uuid UNIQUE DEFAULT gen_random_uuid());
            CREATE FUNCTION pg_temp.filter_guest() RETURNS trigger LANGUAGE plpgsql AS
            $$ BEGIN IF NEW.label = 'skip' THEN RETURN NULL; END IF; RETURN NEW; END $$;
            CREATE TRIGGER filter_guest BEFORE INSERT ON guests FOR EACH ROW EXECUTE FUNCTION pg_temp.filter_guest()
            """);
        var guests = Enumerable.Range(0, 259).Select(i => new Guest(Guid.NewGuid(), $"guest {i}")).ToArray();
        var ids = await db.BulkInsertReturningAsync<Guest, long>("guests", guests.Take(257), Key, Values, "id");
        var mixed = guests.Reverse().Select(g => g with { Label = null }).ToArray();
        var returned = await db.BulkUpsertReturningAsync<Guest, long>("guests", mixed, Key, Values, "id", 17);
        if (ids.Count != 257 || returned.Count != 259 || !returned.Reverse().Take(257).SequenceEqual(ids) ||
            db.ExecuteScalar<int>("SELECT count(*)::int FROM guests WHERE label IS NULL") != 259)
            throw new InvalidOperationException("Generated key correlation failed");
        var tickets = await db.BulkUpsertReturningAsync<Guest, Guid>("guests", guests, Key, Values, "ticket");
        if (tickets.Count != guests.Length || !tickets.SequenceEqual(db.Fetch<Guid>("SELECT ticket FROM guests ORDER BY substring(label from 7)::int")))
            throw new InvalidOperationException("UUID correlation failed");

        using (db.GetTransaction())
        {
            if (await db.BulkUpsertAsync("guests", mixed, Key, Values) != 259)
                throw new InvalidOperationException("Wrong upsert count");
        }
        async Task Fail<T>(Func<Task> operation) where T : Exception
        {
            try { await operation(); }
            catch (T)
            {
                if (db.ExecuteScalar<int>("SELECT count(*)::int FROM guests WHERE label IS NULL") != 0 ||
                    db.ExecuteScalar<int>("SELECT count(*)::int FROM guests") != 259)
                    throw new InvalidOperationException("Partial commit");
                return;
            }
            throw new InvalidOperationException($"Expected {typeof(T).Name}");
        }
        await Fail<ArgumentException>(() => db.BulkUpsertAsync("guests", mixed.Append(mixed[0]), Key, Values));
        await Fail<PostgresException>(() => db.BulkUpsertAsync("guests", mixed.Append(new Guest(Guid.NewGuid(), "invalid")), Key, Values));
        await Fail<DBConcurrencyException>(() => db.BulkUpsertReturningAsync<Guest, long>(
            "guests", mixed.Append(new Guest(Guid.NewGuid(), "skip")), Key, Values, "id"));
        await Fail<ArgumentException>(() => db.BulkInsertReturningAsync<Guest, long>("guests", mixed, Key, Values, "id;--"));
        await Fail<InvalidCastException>(() => db.BulkUpsertReturningAsync<Guest, Guid>("guests", mixed, Key, Values, "id"));
        using var stop = new CancellationTokenSource();
        IEnumerable<Guest> Cancel()
        {
            foreach (var row in mixed.Take(128)) yield return row;
            stop.Cancel();
        }
        await Fail<OperationCanceledException>(() => db.BulkUpsertReturningAsync<Guest, long>(
            "guests", Cancel(), Key, Values, "id", cancellationToken: stop.Token));
        await db.ExecuteAsync("""
            CREATE TEMP TABLE excluded (id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                token uuid UNIQUE NOT NULL, label text)
            """);
        var single = await db.BulkInsertReturningAsync<Guest, int>("excluded", guests.Take(1), Key, [], "id");
        var again = await db.BulkUpsertReturningAsync<Guest, int>("excluded", guests.Take(2), Key, Values, "id");
        if (single.Count != 1 || again.Count != 2 || single[0] != again[0] || again[0] == again[1])
            throw new InvalidOperationException("Key-only insert or excluded alias failed");
        Console.WriteLine("PASS ordered identity/UUID correlation, mixed upserts, rollback and cancellation");
    }
}
