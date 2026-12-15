using System.Data;
using PetaPoco;
using PetaPoco.Providers;

static void Check(bool ok, string operation)
{
    if (!ok) throw new InvalidOperationException(operation);
    Console.WriteLine($"PASS {operation}");
}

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
          title text, token uuid, occurred timestamptz, state integer)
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
    Check(db.Delete(row) == 1, "delete");
    Check(owned.State == ConnectionState.Open, "shared connection");
}
Check(owned.State == ConnectionState.Closed, "owned connection disposal");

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
