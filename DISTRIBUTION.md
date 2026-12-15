# BBFH.PetaPoco

BBFH Labs maintains this Apache-2.0 distribution of [PetaPoco](https://github.com/CollaboratingPlatypus/PetaPoco/tree/86b10d9ec36e81924cd225b9d0c6193f049e5e0a).
The current release candidate is 1.0.0-rc.2. BBFH versions follow independent SemVer.
The package targets .NET 10 and .NET Standard 2.0/2.1. The upstream net40 and
net45 assets and their configuration-specific APIs are omitted. All database
providers remain available. Validation prioritizes PostgreSQL on modern .NET.

Remove PetaPoco.Compiled and PetaPoco before installing BBFH.PetaPoco from
your configured feed. Retain `using PetaPoco;` and your ADO.NET provider.
SDK PackageReference builds report BBFH001 for mixed dependency graphs.
Check manually for loose DLLs, packages.config, or suppressed build assets.

See [the repository](https://github.com/bbfh-labs/PetaPoco) for validation and release instructions.

The assembly version matches PetaPoco.Compiled 6.0.683 (6.0.683.0).
This is the binary compatibility reference. The fork's source baseline is
the later development commit linked above. Rebuild applications after switching
distributions and check transitive dependencies for other assembly versions.

PostgreSQL users can opt into BulkInsertAsync, BulkUpdateAsync and BulkUpsertAsync
on Database. Use explicit `PostgreSqlColumn<T>` selectors with Npgsql scalar values.
BulkInsertReturningAsync and BulkUpsertReturningAsync return generated IDs in
input order using a unique immutable correlation key. Each operation participates
in a transaction. See the
[bulk write contract](https://github.com/bbfh-labs/PetaPoco#postgresql-bulk-writes)
before using generated keys, triggers or custom conversions.

This candidate brings the query and bulk changes together. Simple positional
arguments avoid redundant rewriting. Async First and Single operations keep
only the first result while still observing later mapping errors. On .NET 10
and .NET Standard 2.1, StreamAsync supports await foreach and cancellation.
Dispose the enumerator before reusing its connection. Async queries now honor
previously ignored cancellation tokens.
