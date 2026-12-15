using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

// PostgreSQL-only experiment. Keep bulk semantics separate from per-POCO CRUD.
internal static class BatchChecks
{
    public static async Task Run(string cs)
    {
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        db.EnableAutoSelect = false; // INSERT RETURNING is already a complete statement.
        await db.OpenSharedConnectionAsync();
        await db.ExecuteAsync("""
            CREATE TEMP TABLE bulk_rows (
              id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
              value int UNIQUE, touched boolean DEFAULT false);
            CREATE FUNCTION pg_temp.mark_touched() RETURNS trigger LANGUAGE plpgsql AS
            $$ BEGIN NEW.touched := true; RETURN NEW; END $$;
            CREATE TRIGGER mark BEFORE INSERT ON bulk_rows FOR EACH ROW
              EXECUTE FUNCTION pg_temp.mark_touched()
            """);
        foreach (var copy in new[] { false, true })
        {
            using (db.GetTransaction())
            {
                foreach (var chunk in Enumerable.Range(1, 257).Chunk(128))
                {
                    if (copy)
                    {
                        var connection = (NpgsqlConnection)db.Connection;
                        await using var writer = await connection.BeginBinaryImportAsync(
                            "COPY bulk_rows(value) FROM STDIN (FORMAT BINARY)");
                        foreach (var value in chunk)
                        {
                            await writer.StartRowAsync();
                            await writer.WriteAsync(value);
                        }
                        await writer.CompleteAsync();
                    }
                    else
                    {
                        var values = new NpgsqlParameter { Value = chunk };
                        var keys = await db.FetchAsync<long>(
                            "INSERT INTO bulk_rows(value) SELECT unnest(@0) RETURNING id", values);
                        if (keys.Count != chunk.Length || keys.Any(k => k <= 0))
                            throw new InvalidOperationException("Missing generated key");
                    }
                    var changed = await db.ExecuteAsync(
                        "UPDATE bulk_rows SET value = -value WHERE value = ANY(@0)",
                        new NpgsqlParameter { Value = chunk });
                    if (changed != chunk.Length) throw new InvalidOperationException("Partial batch update");
                }
                if (db.ExecuteScalar<int>("SELECT count(*)::int FROM bulk_rows WHERE touched AND value < 0 AND id > 0") != 257)
                    throw new InvalidOperationException("Trigger, identifier or batch mismatch");
            }
            if (db.ExecuteScalar<int>("SELECT count(*)::int FROM bulk_rows") != 0)
                throw new InvalidOperationException("Batch rollback failed");
            Console.WriteLine(copy ? "PASS binary COPY rollback" : "PASS bounded batch insert/update rollback");
        }
    }
}
