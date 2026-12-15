# PostgreSQL bulk and mixed workload probes

These runs used the independent Phase 3 branch at 3eeb349 on top of
010d59e. They exclude PR #4's changes. Linux x64 shared worker, .NET SDK
10.0.405, Npgsql 11, DOTNET_PROCESSOR_COUNT=2, PostgreSQL 17.12 and 18.7
in disposable Docker containers over loopback with SSL disabled.

After building, set PETAPOCO_TEST to a disposable database as described in
the repository README. Run from the root with a user allowed to create
tables. The mixed test creates and drops a randomly named regular table.
An interrupted run may leave that table behind.

```bash
export DOTNET_PROCESSOR_COUNT=2
dotnet run --project validation/Benchmarks -c Release --no-build -- --bulk
dotnet run --project validation/Benchmarks -c Release --no-build -- --mixed
(unset PETAPOCO_TEST; DOTNET_TieredCompilation=0 dotnet run --project validation/Benchmarks -c Release --no-build)
```

## Write cost for 1,000 rows

[Raw results](bulk.csv) include process-wide allocation deltas. Each row
has an integer primary key, a unique UUID and a name. The table is temporary.
All paths use a shared connection and an outer transaction rolled back after
verification. Timing includes client binding and execution, excluding setup,
verification, commit and rollback. Medians of five rotating rounds after one
warmup round, in milliseconds.

| PostgreSQL | 1,000 inserts | 8 array inserts | Binary COPY | 1,000 updates | 8 array updates |
|---|---:|---:|---:|---:|---:|
| 17 | 236.71 | 7.95 | 6.56 | 327.96 | 12.10 |
| 18 | 249.78 | 7.54 | 6.51 | 326.62 | 11.53 |

The sequential paths execute one parameterized statement per row. COPY
uses a single Npgsql binary import. The array paths call the public methods.
Fewer round trips account for a major difference in workload. COPY bypasses
PetaPoco command handling and requires driver-specific serialization. Keep
it experimental until durable writes and operational failure modes are tested.

## Mixed operations

[Raw results](mixed.csv) use eight independent workers sharing four pooled
connections. Each operation checks out a connection. A round runs 4,000
operations against 10,000 rows, 80% mapped ID reads and 20% committed atomic
increments. The probe checks final totals. Each cell is the median of three
round statistics after warmup. A second mode adds a 2 ms PostgreSQL sleep to
each command to model added service time while holding the pool slot. It
does not simulate TCP behavior or measure Azure latency.

| PostgreSQL | Delay ms | Ops/s | P50 ms | P95 ms | P99 ms |
|---|---:|---:|---:|---:|---:|
| 17 | 0 | 4,524 | 1.537 | 3.062 | 4.895 |
| 17 | 2 | 1,378 | 5.559 | 7.100 | 10.072 |
| 18 | 0 | 4,181 | 1.705 | 3.364 | 5.786 |
| 18 | 2 | 1,360 | 5.610 | 7.139 | 12.035 |

## Materialization

[Three processes](mapping.txt) measured a two-field DataTableReader with
tiered compilation disabled. Median cached factory lookup plus materialization
was 250.5 ns, invoking the emitted delegate alone took 142 ns, and handwritten
typed and object-based projections took 87.2 and 63 ns. Each allocated 56 B.
Metadata lookup alone allocated zero. Cache flush plus remapping took about
126 µs. This synthetic reader cannot establish the cost of boxing in Npgsql.
Profile real projections before changing the emitted mapper or cache lifetime.
