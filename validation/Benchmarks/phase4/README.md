# Phase 4 measurements

Use an isolated disposable PostgreSQL database with CREATE SCHEMA privileges.
The durable probe creates a randomly named schema and drops it with CASCADE
in a finally block. An interrupted run can leave the schema behind. Follow
the repository README for PETAPOCO_TEST and rerun on a fresh instance of
each major version.

```bash
export DOTNET_PROCESSOR_COUNT=2 DOTNET_TieredCompilation=0
dotnet run --project validation/Benchmarks -c Release -- --durable
dotnet run --project validation/Benchmarks -c Release --no-build -- --events
```

Linux x64 shared worker, SDK 10.0.405, Npgsql 11.0.0, Docker loopback,
SSL disabled. Each median uses six measured rounds after one warmup.

## Durable writes returning generated IDs

[Raw runs](durable.csv) measure wall time through commit with four concurrent
connections. Each writes 256 badges in one transaction to a logged table
with identity PK, unique token, event foreign key, check constraint,
event/time index and row trigger. The probe requires fsync and synchronous
commit. It rotates three workloads, checks final counts and trigger increments
and compares every returned ID with its stored token after commit.

| PostgreSQL | 1,024 individual inserts | 8 array inserts | 8 array upserts |
|---|---:|---:|---:|
| 17.12 | 184.87 ms | 11.76 ms | 15.24 ms |
| 18.7 | 186.92 ms | 12.78 ms | 19.11 ms |

The insert comparison uses identical input shapes with distinct tokens.
Upsert deliberately shares 16 tokens across all four workers, producing
976 rows from 1,024 operations. It exercises concurrent conflicts in a
consistent order. The table is truncated before each run. This test omits
connection setup, replication, production network latency and recovery
after power loss. An earlier exploratory PostgreSQL 18 run reached 76.82 ms for bulk insert.
The recorded final run ranged from 10.48 to 16.97 ms. These small
samples cannot establish tail latency or a production throughput guarantee.

## Event registration materialization

[Raw runs](events.csv) compare the cached emitted mapper with handwritten
typed reads on NpgsqlDataReader. Both map the same eight-field record with
bigint, UUID, two strings, UTC timestamp, numeric fee, nullable gate and
boolean. The probe compares every mapped row for equality and alternates
path order. Each buffered row is projected 100 times across 1,000 synthetic
registrations per round. Timing and thread allocations exclude reader
advancement, SQL execution, initial factory creation and lookup.

| PostgreSQL | Emitted ns/row | Manual ns/row | Both B/row |
|---|---:|---:|---:|
| 17.12 | 1,253 | 1,265 | 170.81 |
| 18.7 | 952 | 907 | 170.81 |

Relative timing changed direction. This shape gives little evidence for
replacing dynamic mapping. Profile additional shapes before changing it.
