using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

internal static class TransactionChecks
{
    public static async Task Run(string cs)
    {
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        var state = (ITransactionAccessor)db;
        await db.OpenSharedConnectionAsync();
        await db.ExecuteAsync("CREATE TEMP TABLE deferred_keys (id int UNIQUE DEFERRABLE INITIALLY DEFERRED)");
        foreach (var asyncCommit in new[] { false, true })
        {
            try
            {
                if (asyncCommit)
                {
                    await db.BeginTransactionAsync();
                    await db.ExecuteAsync("INSERT INTO deferred_keys VALUES (1), (1)");
                    await db.CompleteTransactionAsync();
                }
                else
                {
                    using var scope = db.GetTransaction();
                    db.Execute("INSERT INTO deferred_keys VALUES (1), (1)");
                    scope.Complete();
                }
                throw new InvalidOperationException("Expected commit to fail");
            }
            catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                if (state.Transaction != null)
                    throw new InvalidOperationException("Failed commit retained its transaction", error);
            }
            await db.BeginTransactionAsync();
            await db.ExecuteAsync("INSERT INTO deferred_keys VALUES (2)");
            await db.AbortTransactionAsync();
            if (db.ExecuteScalar<int>("SELECT count(*)::int FROM deferred_keys") != 0)
                throw new InvalidOperationException("Transaction depth corrupted after failed commit");
        }
        Console.WriteLine("PASS deferred commit failure, cleanup and reuse");

        using var unopened = new Database(cs, new PostgreSQLDatabaseProvider());
        try
        {
            await unopened.BeginTransactionAsync(new CancellationToken(true));
            throw new InvalidOperationException("Cancelled transaction opened");
        }
        catch (OperationCanceledException) when (unopened.Connection == null) { }
        await unopened.BeginTransactionAsync();
        await unopened.AbortTransactionAsync();
        if (unopened.Connection != null) throw new InvalidOperationException("Leaked connection");
        Console.WriteLine("PASS transaction cancellation before open");
    }
}
