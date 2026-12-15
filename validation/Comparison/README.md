# PostgreSQL client comparison

Run `./validation/Comparison/run.sh` from the repository root on Linux with
the .NET 10 SDK, Docker Compose v2, Bash and Python 3. Ports 55437 and 55438
must be free. The script starts disposable PostgreSQL 17 and 18 containers,
exposes them only on loopback and removes its Compose project on exit.
No application credentials or existing database are used. Allow several minutes.
Results, compiler and server image information, CSVs and BenchmarkDotNet logs
go under a new `artifacts/comparison-*` directory.

## Consolidated release candidate

The [RC2 report](results/rc2/report.md), [runs](results/rc2/runs.csv),
[BenchmarkDotNet output](results/rc2/bdn.csv) and [environment](results/rc2/environment.txt)
cover BBFH.PetaPoco 1.0.0-rc.2 at `a6d5bb4`. Compare with the
[Phase 1 baseline](results/report.md) and [original runs](results/runs.csv).
Regenerate the RC2 report with
`python3 validation/Comparison/summarize.py validation/Comparison/results/rc2`.

Single-client lookup allocation was 2,696 B for RC2 and 4,456 B for
upstream on both servers. Eight-client throughput relative to upstream
was 19% higher on 17 and 4% lower on 18. P99 on 18 was 3.989 ms for RC2
and 2.848 ms for upstream. Timing varied between rounds and earlier runs.
Use the allocation result for a repeatable comparison and recheck tails
under sustained staging load. The four-client write tests use per-row
commands. See [bulk measurements](../Benchmarks/phase4/README.md) for
the separate committed write workload.

## Comparison design

- Each engine runs in its own process. The reference host includes Dapper,
  raw Npgsql and PetaPoco.Compiled. The fork host uses the locally packed
  BBFH.PetaPoco from an isolated cache. The PetaPoco hosts check the loaded
  assembly's target framework because both DLLs have the same name and version.
  Both compile the same C# sources. The reference graph is locked. The local
  package changes with the checkout, so the fork pins direct versions and maps
  BBFH.PetaPoco exclusively to the local source.
- The fixture has 10,000 attendees and 100 venues. Clients read the same six
  columns, including a nullable note and UUID. The join adds the venue label
  to the same flat result type. Native reads use typed getters, Dapper uses
  its buffered or unbuffered async APIs, and PetaPoco uses SingleAsync,
  FetchAsync and IAsyncReader. All SQL uses bound integers and identical
  server-side structure. Each client uses its ordinary parameter syntax.
- A process owns one pre-opened connection for sequential tests. Eight
  closed-loop workers each hold their own connection for concurrency, with
  pool capacity eight. The run measures neither connection checkout under
  contention nor pool exhaustion. No automatic preparation or TLS.
- Inserts issue one command per row. The 1,000-row case is sequential inside
  one transaction. The update changes 100 rows with one statement. Writes
  target a session-local temporary table and roll back using Npgsql on all
  paths. This excludes durable commit, WAL and replication costs. A separate
  read transaction measures begin, lookup and commit via the ORM if available.
  The harness verifies fixture mapping, row counts, streaming checksum,
  affected rows and rollback.
- Four fresh processes per client and server rotate through the four execution
  positions. Server order reverses on alternating rounds. The workload order
  inside each process stays fixed. First query includes driver/ORM first-use
  and JIT work after opening the connection. It excludes process and database
  startup. Server caches can already be warm.
- Each process warms the lookup with 250 calls and other cases with up to
  ten calls before timing. The eight-worker test also primes all lanes.
  Rows in runs.csv contain per-process nearest-rank percentiles, throughput,
  process-wide managed allocations, CPU time, GC counts and cumulative peak
  working set. First-query time is repeated for that process. These metrics
  include harness and client overhead, not PostgreSQL server resources.
  Small samples (especially three 1,000-insert transactions per round)
  are unsuitable for tail estimates. The summary shows tails only for
  concurrent reads with 4,000 requests per round.
- BenchmarkDotNet independently checks the async lookup in its own process
  using the in-process emit toolchain, three warmups, ten measured iterations
  of 512 invocations and default outlier handling. The reported SD describes
  iteration means. Compare these separately from request percentiles.

## Recorded environment

The [baseline](results/report.md) uses the library at `010d59e` on a shared
Linux x64 worker (Xeon Platinum 8573C, four CPU quota, 16 GiB memory quota,
`DOTNET_PROCESSOR_COUNT=2`). Docker was rootless without individual cgroup
limits. Clients ran on the worker and both databases ran in Docker.
BenchmarkDotNet could not raise process priority. Avoid extrapolating these
numbers to Azure network latency, production concurrency or durable writes.
The [environment record](results/environment.txt) includes exact runtime
versions and the PostgreSQL image digests in 17, 18 order. Compose tracks
the major tags for future runs.
