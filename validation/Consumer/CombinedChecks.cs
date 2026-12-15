using PetaPoco;
using PetaPoco.Providers;

internal static class CombinedChecks
{
    internal static async Task Run(string cs)
    {
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        await db.OpenSharedConnectionAsync();
        await db.ExecuteAsync("""
            CREATE TEMP TABLE scans_rc (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                token int UNIQUE NOT NULL, gate int NOT NULL)
            """);
        var token = PostgreSqlColumn<int>.Create("token", value => value);
        var gate = PostgreSqlColumn<int>.Create("gate", value => value % 10);
        int[] rows = [20, 5, 12];
        var ids = await db.BulkInsertReturningAsync<int, long>("scans_rc", rows, token, [gate], "id", 2);

        using (db.GetTransaction())
        {
            var changed = PostgreSqlColumn<int>.Create("gate", value => value + 1);
            var updated = await db.BulkUpsertReturningAsync<int, long>(
                "scans_rc", rows.Reverse(), token, [changed], "id", 2);
            if (!updated.SequenceEqual(ids.Reverse())) throw new InvalidOperationException("Key order changed");

            bool read = false;
            await foreach (var value in db.StreamAsync<int>("SELECT gate FROM scans_rc WHERE token>=@0 ORDER BY token", 5))
            {
                read = true;
                if (value != 6) throw new InvalidOperationException("Uncommitted gate not visible");
                break;
            }
            if (!read) throw new InvalidOperationException("No updated rows");
            // The early exit must release the reader without closing the transaction.
            if (await db.SingleAsync<int>("SELECT gate FROM scans_rc WHERE id=@0", ids[0]) != 21)
                throw new InvalidOperationException("Upsert visibility lost after stream disposal");
        }

        if (await db.SingleAsync<int>("SELECT gate FROM scans_rc WHERE token=@0", 5) != 5)
            throw new InvalidOperationException("Outer rollback lost after streaming");
        Console.WriteLine("PASS ordered bulk keys, streaming, single lookup and rollback in one session");
    }
}
