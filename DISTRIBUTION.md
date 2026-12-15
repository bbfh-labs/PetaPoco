# BBFH.PetaPoco

BBFH Labs maintains this Apache-2.0 distribution of [PetaPoco](https://github.com/CollaboratingPlatypus/PetaPoco/tree/86b10d9ec36e81924cd225b9d0c6193f049e5e0a).
The initial version is 1.0.0-preview.1. BBFH versions follow independent SemVer.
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

PostgreSQL users can opt into BulkInsertAsync and BulkUpdateAsync on Database.
Use explicit PostgreSqlColumn<T> selectors with Npgsql scalar values. Each call
participates in a transaction and returns the affected count. See the
[bulk write contract](https://github.com/bbfh-labs/PetaPoco#postgresql-bulk-writes)
before using generated keys, triggers or custom conversions.
