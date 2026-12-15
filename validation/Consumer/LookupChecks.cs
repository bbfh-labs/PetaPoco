using PetaPoco;
using PetaPoco.Providers;

internal static class LookupChecks
{
    internal static async Task Run(string cs)
    {
        using var db = new Database(cs, new PostgreSQLDatabaseProvider());
        var values = new object[] { 42 };
        if (await db.SingleAsync<int>("SELECT @0", values) != 42) throw new InvalidOperationException();
        values[0] = -1;
        if (!db.LastArgs.SequenceEqual(new object[] { 42 })) throw new InvalidOperationException("LastArgs alias");
        if (await db.SingleOrDefaultAsync<int>("SELECT 1 WHERE false") != 0)
            throw new InvalidOperationException("Expected default");
        try
        {
            await db.SingleAsync<int>("SELECT generate_series(1,100)");
            throw new Exception("Duplicate rows were accepted");
        }
        catch (InvalidOperationException) when (db.Connection == null) { }

        using var cancel = new CancellationTokenSource();
        using (var reader = await db.QueryAsync<int>(cancel.Token, "SELECT generate_series(1,10)"))
        {
            if (!await reader.ReadAsync() || reader.Poco != 1) throw new InvalidOperationException();
            cancel.Cancel();
            try
            {
                await reader.ReadAsync();
                throw new InvalidOperationException("Cancelled stream kept reading");
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        }
        try
        {
            using var failed = await db.QueryAsync<int>("SELECT 1/0");
            throw new InvalidOperationException("Expected PostgreSQL error");
        }
        catch (Npgsql.PostgresException e) when (e.SqlState == Npgsql.PostgresErrorCodes.DivisionByZero) { }
        if (db.Connection != null || await db.SingleAsync<int>("SELECT 1") != 1)
            throw new InvalidOperationException("Reader failure leaked a connection");
        var stream = db.StreamAsync<int>("SELECT generate_series(1,@0)", 5);
        if (db.Connection != null) throw new InvalidOperationException("Stream opened eagerly");
        await foreach (var value in stream)
        {
            if (value != 1) throw new InvalidOperationException("Unexpected first row");
            break;
        }
        if (db.Connection != null) throw new InvalidOperationException("Early exit leaked a connection");
        using var stop = new CancellationTokenSource();
        try
        {
            await foreach (var value in stream.WithCancellation(stop.Token))
                stop.Cancel();
            throw new InvalidOperationException("Stream ignored cancellation");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested && db.Connection == null) { }
        if ((await stream.ToListAsync()).Count != 5 || db.Connection != null)
            throw new InvalidOperationException("Stream failed after cancellation");
        Console.WriteLine("PASS lookup cardinality, argument snapshot, stream cancellation and cleanup");
    }
}
