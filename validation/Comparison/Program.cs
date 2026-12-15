using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Versioning;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Npgsql;
using PetaPoco;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var engine = args[0];
var major = int.Parse(args[1]);
if (major is not (17 or 18)) throw new ArgumentException("Expected PostgreSQL 17 or 18");
var tfm = typeof(Database).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
if (engine switch
    {
        "Raw" or "Dapper" => false,
        "BBFH" => tfm != ".NETCoreApp,Version=v10.0",
        "Upstream" => tfm != ".NETStandard,Version=v2.1",
        _ => true
    }) throw new InvalidOperationException("Wrong comparison host or engine");
var cs = $"Host=127.0.0.1;Port={55420 + major};Username=postgres;Password=local-benchmark;Database=postgres;Maximum Pool Size=8;Max Auto Prepare=0;SSL Mode=Disable";
await using var source = NpgsqlDataSource.Create(cs);
await using var connection = await source.OpenConnectionAsync();
var version = connection.PostgreSqlVersion;
if (version.Major != major) throw new InvalidOperationException("Wrong server");
await using var client = new Client(connection, engine);

if (args[2] == "bdn")
{
    Lookup.Client = client;
    var job = Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)
        .WithWarmupCount(3).WithIterationCount(10).WithInvocationCount(512).WithUnrollFactor(1);
    var config = ManualConfig.Create(DefaultConfig.Instance).AddJob(job);
    var summary = BenchmarkRunner.Run<Lookup>(config);
    var stats = summary.Reports.Single().ResultStatistics ?? throw new InvalidOperationException("No BDN measurements");
    Console.WriteLine($"BDN,{version},{engine},{stats.Mean / 1000:F3},{stats.StandardDeviation / 1000:F3}");
    return;
}

int round = int.Parse(args[2]);
long start = Stopwatch.GetTimestamp();
var first = await client.One(42);
double cold = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
if (first.Id != 42 || first.Name != "Attendee 42" || first.Note != null || !first.Checked ||
    first.Venue != 42 || first.Token != Guid.Parse("a1d0c6e83f027327d8461063f4ac58a6"))
    throw new InvalidOperationException("Lookup mapping");
var check = await client.Fetch(100, true);
if (check.Count != 100 || check.Where((a,i) => a.Id != i+1 || a.Label != $"Venue {i+1}" ||
    a.Note != ((i+1)%3 == 0 ? null : "ticket")).Any()) throw new InvalidOperationException("Join mapping");
await client.SetupWrites();

var process = Process.GetCurrentProcess();
async Task Measure(string operation, int n, Func<int, Task> action, int workers = 1)
{
    var samples = new double[n * workers];
    for (int i = 0; i < (operation == "lookup" ? 250 : Math.Min(n, 10)); i++) await action(0);
    async Task Run(int worker)
    {
        for (int i = 0; i < n; i++)
        {
            long t = Stopwatch.GetTimestamp();
            await action(worker);
            samples[worker*n+i] = Stopwatch.GetElapsedTime(t).TotalMicroseconds;
        }
    }
    var cpu = process.TotalProcessorTime;
    int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
    long bytes = GC.GetTotalAllocatedBytes(true);
    long t0 = Stopwatch.GetTimestamp();
    if (workers == 1) await Run(0);
    else await Task.WhenAll(Enumerable.Range(0, workers).Select(Run));
    double elapsed = Stopwatch.GetElapsedTime(t0).TotalSeconds;
    long allocated = GC.GetTotalAllocatedBytes(true) - bytes;
    double cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds;
    Array.Sort(samples);
    double Q(double percentile) => samples[(int)Math.Ceiling(samples.Length * percentile)-1];
    Console.WriteLine($"{version},{engine},{round},{operation},{samples.Length},{elapsed:F6},{samples.Length/elapsed:F2},{Q(.5):F2},{Q(.95):F2},{Q(.99):F2},{allocated},{cpuMs:F2},{GC.CollectionCount(0)-gen0},{GC.CollectionCount(1)-gen1},{GC.CollectionCount(2)-gen2},{process.PeakWorkingSet64},{cold:F2}");
}

await Measure("lookup", 1000, _ => client.One(42));
foreach (int count in new[] { 100, 10000 })
    await Measure($"fetch{count}", count == 100 ? 200 : 25, async _ =>
    {
        var rows = await client.Fetch(count);
        if (rows.Count != count || rows[^1].Id != count) throw new InvalidOperationException();
    });
await Measure("join100", 200, _ => client.Fetch(100, true));
await Measure("stream10000", 25, async _ =>
{
    if (await client.Stream(10000) != 50005000) throw new InvalidOperationException("Stream checksum");
});
await Measure("insert1", 100, _ => client.Write(1, false));
await Measure("insert1000", 3, _ => client.Write(1000, false));
await Measure("update100", 100, _ => client.Write(100, true));
await Measure("transaction", 100, _ => client.Commit());
await using (var verify = new NpgsqlCommand("SELECT count(*) FROM scans WHERE used OR id > 100", connection))
    if ((long)(await verify.ExecuteScalarAsync())! != 0) throw new InvalidOperationException("Rollback");

var lanes = new List<Client> { client };
try
{
    for (int i = 1; i < 8; i++) lanes.Add(new Client(await source.OpenConnectionAsync(), engine));
    await Task.WhenAll(lanes.Select(c => c.One(42)));
    await Measure("concurrent8", 500, i => lanes[i].One(42+i), 8);
}
finally
{
    foreach (var lane in lanes.Skip(1)) await lane.DisposeAsync();
}

public class Lookup
{
    public static Client Client { get; set; } = null!;
    [Benchmark] public Task<Attendee> ReadOne() => Client.One(42);
}
