# Phase 2 query measurements

## Did the original gap recur?

[Phase 1](https://github.com/bbfh-labs/PetaPoco/pull/3) showed 13% and 6%
lower eight-client throughput than upstream on PostgreSQL 17 and 18.
The [two-way repeat](initial.csv) found 8,917 vs 9,055 requests/s on 17 and
9,093 vs 8,767 on 18 before changing any query code. The ranking flipped on
18. Shared-host scheduling, JIT state and workload order are possible factors.
This test cannot isolate a single cause. Both packages build a list for
SingleAsync in the original comparison, so that alone cannot explain the gap.

## Six rotating rounds with the same lookup host

[Raw runs](paired.csv) use the same .NET 10 benchmark executable and Npgsql
11, replacing only PetaPoco.dll. Each process opens eight pooled connections
before timing. Each session has an indexed temporary table of 10,000 attendees.
One then eight workers each warm up for 250 requests and measure 1,000
requests. Each worker uses its own Database instance and an existing connection.
Cells are medians of six round statistics. P99 is the median of round P99s.

| PostgreSQL | Clients | DLL | Requests/s | P50 µs | P95 µs | P99 µs | B/request | Client CPU µs/request |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| 17.12 | 1 | upstream | 2,943.6 | 305.1 | 550.5 | 910.0 | 3,819.1 | 241.6 |
| 17.12 | 1 | before | 3,369.4 | 263.6 | 469.3 | 689.1 | 3,120.3 | 229.8 |
| 17.12 | 1 | after | 2,944.6 | 288.5 | 575.7 | 1,267.1 | 2,104.3 | 221.3 |
| 17.12 | 8 | upstream | 9,111.1 | 780.5 | 1,471.8 | 2,465.2 | 3,874.3 | 127.8 |
| 17.12 | 8 | before | 9,311.0 | 746.6 | 1,424.0 | 2,233.1 | 3,182.2 | 118.8 |
| 17.12 | 8 | after | 9,552.7 | 721.0 | 1,412.2 | 2,450.2 | 2,146.9 | 105.2 |
| 18.7 | 1 | upstream | 2,902.1 | 301.2 | 519.4 | 764.7 | 3,816.3 | 218.8 |
| 18.7 | 1 | before | 2,763.9 | 324.8 | 570.2 | 772.8 | 3,120.4 | 237.8 |
| 18.7 | 1 | after | 2,751.9 | 290.4 | 576.5 | 1,225.5 | 2,104.8 | 207.1 |
| 18.7 | 8 | upstream | 9,447.4 | 759.4 | 1,412.6 | 1,946.9 | 3,881.0 | 120.3 |
| 18.7 | 8 | before | 9,429.4 | 750.5 | 1,490.3 | 2,400.5 | 3,182.9 | 113.0 |
| 18.7 | 8 | after | 9,753.2 | 713.2 | 1,364.8 | 2,593.2 | 2,144.9 | 101.5 |

Upstream is PetaPoco.Compiled 6.0.683 (netstandard2.1). Before is 010d59e,
after is the net10.0 lookup changes through f367526. The later clause builder
and stream extension do not participate in these lookups. All measurements
used SDK 10.0.405 on the same shared Linux worker with Docker loopback.
The probes fix DOTNET_PROCESSOR_COUNT=2 and disable tiered compilation for
lookups and microbenchmarks. An earlier two-way rotation and these three-way
rounds are separate experiments. Allocation reduction is consistent. Median
throughput moved in both directions, and P99 increased versus the baseline
in both three-way runs. Recheck tail latency under representative sustained
load before promotion. The process CPU and allocation counters include the
client harness.

## Client-only measurements

Medians of three Release processes, seven timed batches per operation.
See [raw data](micro.csv). Binding uses a detached Npgsql command and one
integer. SQL generation builds SELECT, FROM and WHERE clauses.

| Operation | Before ns | Final ns | Before B | Final B |
|---|---:|---:|---:|---:|
| Bind one command | 897.4 | 263.3 | 864 | 272 |
| Build SQL | 1,624.3 | 686.7 | 1,856 | 1,040 |

## Bounded PostgreSQL inserts

[Ten alternating pairs](batch.csv) insert 1,000 integers with a primary key
into a temporary table and roll back. One warmup pair is excluded. Both
paths validate row counts and rollback. Sequential commands took 288.0 ms
on PostgreSQL 17 and 269.1 ms on 18. Eight parameterized UNNEST statements
with at most 128 integers per array took 5.53 ms and 4.59 ms respectively.
This compares statement counts within the final library. It excludes durable
commits, key correlation, replication and application hooks. The [example](../BatchProbe.cs)
is opt-in and does not change Insert or Update behavior.

## Reproduce

Set PG17_TEST and PG18_TEST to disposable PostgreSQL connection strings
with permission to create temporary tables. Run
`bash validation/Benchmarks/compare-lookups.sh` from a checkout containing
the 010d59e baseline. The script stages binaries in artifacts/, prints raw
CSV and runs the batch comparison. To run just the client microbenchmarks,
unset PETAPOCO_TEST and run `DOTNET_TieredCompilation=0 dotnet run -c Release --project validation/Benchmarks --no-build` after building.

## Package comparison and longer lookup runs

The [four-way rerun](comparison/report.md) used the Phase 1 harness from
0366387 with the Phase 2 code at b834080. To reproduce on this branch, extract
`git archive 0366387 validation/Comparison | tar -x` in a clean worktree
without that directory, then run `bash validation/Comparison/run.sh`.
The packaged BBFH client delivered 9,386 vs upstream's 10,581 requests/s
on PostgreSQL 17 and 10,414 vs 10,064 on 18. BBFH P99 was higher on both.
One [17 round](comparison/runs.csv) reached 7.905 ms P99.

For a longer check, run `bash validation/Benchmarks/compare-lookups.sh --sustained`
with the same environment variables as above. This enables tiered compilation
and rotates the three DLLs over three rounds. Each of eight workers warms up
for 2,000 requests then times 5,000. The [720,000 timed lookups](sustained.csv)
use the temporary tables described above. The four-way harness uses a shared
table, separate host builds and shorter runs. Multiple factors changed, so
these experiments cannot attribute the difference to warmup alone.

| PostgreSQL | DLL | Median requests/s | Median P99 ms | B/request | Client CPU µs/request |
|---|---|---:|---:|---:|---:|
| 17.12 | upstream | 9,772 | 2.823 | 3,849 | 105.8 |
| 17.12 | before | 9,273 | 3.122 | 3,195 | 123.4 |
| 17.12 | after | 10,225 | 2.681 | 2,170 | 100.4 |
| 18.7 | upstream | 9,450 | 3.184 | 3,892 | 126.4 |
| 18.7 | before | 9,547 | 3.079 | 3,212 | 121.3 |
| 18.7 | after | 9,701 | 3.152 | 2,168 | 108.8 |

Allocated bytes fell by about 32% versus the previous fork on both versions.
The 7.905 ms round P99 did not recur. The median P99 improved on 17 and
rose slightly on 18 versus the previous fork. Three rounds on a shared host
give limited precision. Retest with a production-like mix and network latency.
