using System.Data;
using System.Diagnostics;
using Npgsql;
using PetaPoco;
using PetaPoco.Core;
using PetaPoco.Providers;

if (args is ["--batch"])
{
    await BatchProbe.Run();
    return;
}

if (args is ["--lookup" or "--sustained", var variant, var round])
{
    await LookupProbe.Run(variant, int.Parse(round), args[0] == "--sustained");
    return;
}

static void Measure(string name, Action operation, int count = 100000)
{
    for (int i = 0; i < Math.Min(count, 5000); i++) operation();
    var samples = new double[7];
    long bytes = 0;
    for (int s = 0; s < samples.Length; s++)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++) operation();
        samples[s] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / count;
        bytes += GC.GetAllocatedBytesForCurrentThread() - before;
    }
    Array.Sort(samples);
    Console.WriteLine($"{name,-26} {samples[3],10:F1} ns/op {bytes / (7.0 * count),9:F1} B/op");
}

if (args is ["--events"])
{
    await EventProbe.Run();
    return;
}

if (args is ["--durable"])
{
    await DurableProbe.Run();
    return;
}

if (args is ["--mixed"])
{
    await MixedProbe.Run();
    return;
}

if (args is ["--bulk"])
{
    await BulkProbe.Run();
    return;
}

var mapper = new StandardMapper();
using var table = new DataTable();
table.Columns.Add("Id", typeof(int));
table.Columns.Add("Name", typeof(string));
table.Rows.Add(42, "demo");
using var reader = table.CreateDataReader();
reader.Read();
Func<IDataReader, Row> Factory() => (Func<IDataReader, Row>)PocoData.ForType(typeof(Row), mapper)
    .GetFactory("select Id, Name", "memory", 0, 2, reader, mapper);

Measure("flush + remap + read", () => { PocoData.FlushCaches(); Factory()(reader); }, 100);
var read = Factory();
Measure("metadata lookup", () => PocoData.ForType(typeof(Row), mapper));
Measure("cached factory + read", () => Factory()(reader));
Measure("materialize", () => read(reader));
Measure("typed projection", () => GC.KeepAlive(new Row { Id = reader.GetInt32(0), Name = reader.GetString(1) }));
Measure("boxed projection", () => GC.KeepAlive(new Row { Id = (int)reader.GetValue(0), Name = (string)reader.GetValue(1) }));
Measure("SQL generation", () => GC.KeepAlive(Sql.Builder.Select("*").From("events").Where("id=@0", 42).SQL));
var cs = Environment.GetEnvironmentVariable("PETAPOCO_TEST");
using var db = new Database(cs ?? "Host=localhost", new PostgreSQLDatabaseProvider());
using var connection = new NpgsqlConnection();
Measure("bind command", () => { using var cmd = db.CreateCommand(connection, "select @0", 42); });
if (cs != null)
{
    db.OpenSharedConnection();
    Measure("PostgreSQL scalar", () => db.ExecuteScalar<int>("SELECT @0", 42), 500);
}

public class Row
{
    public int Id { get; set; }
    public string? Name { get; set; }
}
