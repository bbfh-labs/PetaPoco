using System.Data;
using System.Reflection;
using System.Runtime.Versioning;
using Npgsql;
using PetaPoco;
using PetaPoco.Providers;

static void Check(bool ok, string operation)
{
    if (!ok) throw new InvalidOperationException(operation);
    Console.WriteLine($"PASS {operation}");
}

var assembly = typeof(Database).Assembly;
var identity = assembly.GetName();
Check(identity.Name == "PetaPoco" && identity.Version == new Version(6, 0, 683, 0), "assembly identity");
#if UPSTREAM
const string expectedFramework = ".NETStandard,Version=v2.1";
#else
const string expectedFramework = ".NETCoreApp,Version=v10.0";
#endif
Check(assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName == expectedFramework, expectedFramework);
if (args is ["--check-package"]) return;

var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST")
    ?? throw new InvalidOperationException("Set PETAPOCO_TEST to a disposable PostgreSQL database.");
IDbConnection owned;
using (var db = new Database(cs, new PostgreSQLDatabaseProvider()))
{
    await db.OpenSharedConnectionAsync();
    owned = db.Connection;
    await db.ExecuteAsync("""
        CREATE TEMP TABLE events (
          id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
          title text, token uuid UNIQUE, occurred timestamptz, state integer)
        """);
    var row = new Event { Token = Guid.NewGuid(), Occurred = DateTime.UnixEpoch, State = Status.Live };
    var key = await db.InsertAsync(row);
    Check(row.Id > 0 && row.Id == Convert.ToInt64(key), "generated key");
    var copy = await db.SingleAsync<Event>(row.Id);
    Check(copy.Name == null && copy.Token == row.Token && copy.State == row.State &&
          copy.Occurred == row.Occurred && copy.Occurred.Kind == DateTimeKind.Utc, "mapped null, UUID, enum and UTC");
    row.Name = "O'Reilly; --";
    Check(db.Update(row) == 1 && db.Single<Event>("WHERE title = @name", new { name = row.Name }).Id == row.Id,
        "update and named binding");
    using (db.GetTransaction()) db.Delete(row);
    Check(db.Single<Event>(row.Id).Name == row.Name, "rollback");
    using (var tx = db.GetTransaction())
    {
        db.Execute("INSERT INTO events(title) VALUES (@0)", "second");
        tx.Complete();
    }
    var page = await db.PageAsync<Event>(2, 1, "SELECT * FROM events ORDER BY id");
    Check(page.TotalItems == 2 && page.Items.Single().Name == "second", "commit and pagination");
    Check(db.ExecuteScalar<string>("SELECT cast(@0 as jsonb) ->> 'n'", "{\"n\":42}") == "42", "jsonb");
    await db.BeginTransactionAsync();
    await db.ExecuteAsync("DELETE FROM events");
    await db.AbortTransactionAsync();
    Check(db.ExecuteScalar<int>("SELECT count(*)::int FROM events") == 2, "async rollback");
    // A constraint error aborts the PostgreSQL transaction. Roll back before reusing it.
    await db.BeginTransactionAsync();
    try
    {
        await db.ExecuteAsync("UPDATE events SET title = @0 WHERE id = @1", "temporary", row.Id);
        await db.ExecuteAsync("INSERT INTO events(token) VALUES (@0)", row.Token);
        throw new InvalidOperationException("Duplicate UUID accepted");
    }
    catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        await db.AbortTransactionAsync();
    }
    Check((await db.SingleAsync<Event>(row.Id)).Name == row.Name, "constraint failure rollback and reuse");

    using (var cancel = new CancellationTokenSource())
    {
        cancel.Cancel();
        try
        {
            await db.ExecuteAsync(cancel.Token, "DELETE FROM events");
            throw new InvalidOperationException("Cancelled command completed");
        }
        catch (OperationCanceledException)
        {
            Check(db.ExecuteScalar<int>("SELECT count(*)::int FROM events") == 2, "cancel and reuse");
        }
    }
    var ids = new NpgsqlParameter { Value = new[] { 1, 2, 3 } };
    Check(db.ExecuteScalar<bool>("SELECT 2 = ANY(@0)", ids), "typed array parameter");
    var range = new NpgsqlParameter { Value = new NpgsqlTypes.NpgsqlRange<int>(2, true, 5, false) };
    Check(db.ExecuteScalar<bool>("SELECT @0 = int4range(2, 5)", range), "range bounds");
    var instant = new DateTime(2000, 2, 29, 23, 59, 59, DateTimeKind.Utc).AddTicks(9999990);
    Check(db.ExecuteScalar<DateTime>("SELECT @0::timestamptz", instant) == instant, "microsecond UTC boundary");
    using (var outer = db.GetTransaction())
    {
        using (db.GetTransaction()) db.Delete(row);
        outer.Complete();
    }
    Check(db.Exists<Event>(row.Id), "inner abort overrides outer completion");
    using (var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)))
    {
        try
        {
            await db.ExecuteAsync(timeout.Token, "SELECT pg_sleep(5)");
            throw new InvalidOperationException("Running command ignored cancellation");
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            Check(db.ExecuteScalar<int>("SELECT 1") == 1, "in-flight cancellation and reuse");
        }
    }
    Check(db.Delete(row) == 1 && !db.Exists<Event>(row.Id), "delete");
    Check(owned.State == ConnectionState.Open, "shared connection");
}
Check(owned.State == ConnectionState.Closed, "owned connection disposal");

await using (var external = new NpgsqlConnection(cs))
{
    await external.OpenAsync();
    using (var borrowed = new Database(external))
        Check(borrowed.ExecuteScalar<int>("SELECT 1") == 1, "borrowed connection query");
    Check(external.State == ConnectionState.Open, "caller retains connection ownership");
}

#if !UPSTREAM
await TransactionChecks.Run(cs);
await LookupChecks.Run(cs);
await BatchChecks.Run(cs);
await BulkChecks.Run(cs);
await ReturningChecks.Run(cs);
await CombinedChecks.Run(cs);
await DiagnosticChecks.Run(cs);
#endif

public enum Status { Draft, Live }

[TableName("events"), PrimaryKey("id")]
public class Event
{
    [Column("id")] public long Id { get; set; }
    [Column("title")] public string? Name { get; set; }
    [Column("token")] public Guid Token { get; set; }
    [Column("occurred")] public DateTime Occurred { get; set; }
    [Column("state")] public Status State { get; set; }
}
