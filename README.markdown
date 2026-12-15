# BBFH.PetaPoco

BBFH Labs maintains this distribution of [Brad Robinson]'s PetaPoco,
extended upstream by Wade Baglin, Aaron Sherber and contributors.
See [package and attribution notes](DISTRIBUTION.md), [agent conventions](AGENTS.md)
and [roadmap](ROADMAP.md).

[Compare PostgreSQL client benchmarks](validation/Comparison/README.md) · [RC2 results](validation/Comparison/results/rc2/report.md)

The primary runtime is .NET 10 on Linux with PostgreSQL and Npgsql.
The package also targets .NET Standard 2.0 and 2.1 and retains all providers.
There are no dedicated .NET Framework binaries.

## Build and verify

Install the .NET 10 SDK (latest stable 10.0 feature band), Git and Bash.
Run `./build.sh` or `./build.ps1` (PowerShell 7 and Git for Windows).
These commands build all library targets, run the modern unit suite and
pack into artifacts/. The provider test project builds on .NET 10
and its external database suites run separately. Use the following for disposable PostgreSQL checks.

```bash
docker compose -f compose.postgres.yml up -d --wait
export PETAPOCO_TEST='Host=127.0.0.1;Port=55432;Username=postgres;Password=local;Database=postgres'
./build.sh
dotnet run --project validation/Benchmarks -c Release --no-build
docker compose -f compose.postgres.yml down -v
```

Linux CI tests PostgreSQL 17 and 18. Compose defaults to 17. To test 18,
set `POSTGRES_VERSION=18` before starting a fresh disposable database.
Cloud workers without Docker can use a disposable PostgreSQL instance
or omit PETAPOCO_TEST for database-free tests. Restore requires NuGet access.
Shared PostgreSQL checks run against BBFH and PetaPoco.Compiled 6.0.683
with Npgsql 11. Additional BBFH checks exercise transaction recovery,
diagnostics and bounded batch operations.
Linux and Windows builds verify assembly identity and reject transitive package conflicts.
Pack validates the retained public APIs against upstream. PowerShell accepts
the same connection string via `$env:PETAPOCO_TEST`. The sample restores
the freshly built package from artifacts/ into an isolated cache. Its
local package hash changes per build, so only solution, projection, upstream and benchmark
graphs use committed locks. The comparison reference host also uses a locked restore.
The build checks that both local package consumers load the freshly built DLL. Install from an application directory with
`dotnet add package BBFH.PetaPoco --version 1.0.0-rc.2 --source /absolute/path/to/artifacts`.

## Streaming and lookup behavior

On .NET 10 and .NET Standard 2.1, use the async stream for large reads.

```csharp
await foreach (var row in db.StreamAsync<Attendee>(
    "SELECT * FROM attendees WHERE event_id = @0", eventId)
    .WithCancellation(cancellationToken))
{
    await ExportAsync(row, cancellationToken);
}
```

Enumeration holds a connection until completion, cancellation or early exit.
Use one database instance per active operation. Cancellation passed to text
queries now reaches execution and reader iteration. Async Single and First
queries retain only the first mapped result while still consuming the reader
to preserve mapping and error behavior. Use an explicit LIMIT when appropriate.

See [lookup and PostgreSQL batch measurements](validation/Benchmarks/phase2/README.md).

## Diagnostics and experiments

On .NET 10, subscribe to `BBFH.PetaPoco` using an ActivityListener or
OpenTelemetry's `AddSource("BBFH.PetaPoco")`. The client span
`PetaPoco.command` covers command execution through reader acquisition,
excluding row enumeration. Failed operations set error status. The library
does not attach SQL, parameter values, server names or exception messages.
Avoid duplicate spans when provider instrumentation is already enabled.

The mapping experiment runs with PETAPOCO_TEST. To check only the generated
projection on Linux x64 with the Native AOT toolchain installed, run

```bash
dotnet publish validation/Projection -c Release -r linux-x64 -p:NativeProbe=true -o artifacts/native
artifacts/native/Projection
```

The native probe uses SDK-specific compiler packs with a separate lock under
obj/. The ordinary library still requires runtime code generation.

## PostgreSQL bulk writes

Use explicit column selectors for Npgsql scalar values. For example, given
a Database using PostgreSQLDatabaseProvider, a collection of scans and a
cancellation token, insert new scans or update existing scans by primary key.

```csharp
var id = PostgreSqlColumn<Scan>.Create("id", s => s.Id);
var gate = PostgreSqlColumn<Scan>.Create("gate", s => s.Gate);
var seen = PostgreSqlColumn<Scan>.Create("seen", s => s.SeenUtc);
int inserted = await db.BulkInsertAsync("public.scans", newScans,
    new[] { id, gate, seen }, batchSize: 128, cancellationToken: token);
int updated = await db.BulkUpdateAsync("public.scans", existingScans,
    id, new[] { gate, seen }, cancellationToken: token);
```

- Use simple case-sensitive ASCII names of up to 63 characters, optionally
  schema-qualified for tables. Each component is quoted. Bindings use typed
  PostgreSQL arrays and UNNEST. Selectors supply database-ready values.
  Convert enums and custom types explicitly. Array-valued columns are unsupported.
- Each call uses a transaction across all chunks (1–4096 rows per chunk).
  Use an outer PetaPoco transaction to group calls. Once the nested scope
  starts, failures and observed cancellation mark the whole transaction for
  rollback. A successful nested call leaves the final commit to its owner.
  Cancellation is checked before commit. Resolve uncertain commit outcomes
  using durable keys before retrying.
- Updates require a unique int, long or Guid key. The operation remembers
  keys across chunks, using memory proportional to the number of rows.
  Duplicate input keys fail. Missing or ambiguous matches and unexpected
  affected counts raise DBConcurrencyException. Database errors propagate.
- Both operations return affected counts. Omit generated columns. Generated
  values are not assigned back. Database defaults, constraints and triggers
  apply. Per-POCO mapper conventions, converters and CRUD callbacks are
  bypassed. Command events still run once per chunk. Never share a Database
  instance concurrently.
- On .NET 10 the existing ActivitySource emits PetaPoco.bulk_insert or
  PetaPoco.bulk_update around the command spans. See the
  [probes and results](validation/Benchmarks/phase3/README.md).

### Ordered generated keys and upserts

Use a unique, immutable application key such as a badge UUID. Supply that
column separately and omit the generated column from all inputs.

```csharp
var badge = PostgreSqlColumn<Scan>.Create("badge_token", s => s.BadgeToken);
var values = new[] { gate, seen };
IReadOnlyList<long> ids = await db.BulkUpsertReturningAsync<Scan, long>(
    "public.scans", scans, badge, values, "id", cancellationToken: token);
```

- `BulkInsertReturningAsync<T, TId>` inserts only. A unique constraint
  violation rolls back the entire operation. An empty value column list is
  valid when the correlation key alone is sufficient for insertion.
- `BulkUpsertAsync` returns an affected count. `BulkUpsertReturningAsync<T, TId>`
  returns existing or new identifiers. Both require a non-deferrable unique
  index on the single key and overwrite every supplied non-key column on
  conflict, including nulls. Use consistent key order across writers to
  reduce deadlock risk. Sequence gaps on conflicts or rollback are normal.
- Keys and generated results must be non-null int, long or Guid values.
  Match TId exactly to the PostgreSQL column type. The returning methods
  join by key and sort by input ordinality. They return one value per row
  in enumeration order, leaving the original objects untouched. Keep the
  key unchanged in triggers. Missing, null or ambiguous results abort the
  transaction. Input keys and returned values require O(n) client memory.
  Results from an outer transaction are provisional until its commit.
- The .NET 10 upsert activity is `PetaPoco.bulk_upsert`. See
  [committed write and registration measurements](validation/Benchmarks/phase4/README.md).

## Release

Update PetaPocoVersion in `PetaPoco.Version.props` together with package
notes and upstream SHA. Promote develop to main through review. Tag a main
commit `bbfh-v<Version>` for validated GitHub Actions artifacts. Protect
release tags and require reviewers on the azure-artifacts environment.
For optional publication set its AZURE_FEED_URL (https://pkgs.dev.azure.com/...) and scoped secret AZURE_FEED_PAT
and explicitly set repository variable APPROVED_AZURE_TAG to that exact tag
before tagging. Clear it afterward. Never commit feed credentials.

### Private release candidates

Prepare a private Azure Artifacts feed and a GitHub environment named
`azure-artifacts-prerelease` with required reviewers. In that environment set
`AZURE_RC_FEED_URL` to the Azure DevOps NuGet v3 index URL and
`AZURE_RC_FEED_PAT` to a secret scoped for publishing to that feed.
Keep these separate from the stable feed. Protect the `bbfh-rc-v*` tag pattern.

After reviewing a candidate on develop, set the repository variable
`APPROVED_AZURE_RC_TAG` to its exact tag before pushing it. For example,
version `1.0.0-rc.2` uses `bbfh-rc-v1.0.0-rc.2`. Choose a commit containing
this workflow. The tag must point to a commit reachable from develop.
CI checks the version and ancestry, runs the entire matrix and uploads
the validated package before the environment approval step. Clear the
approval variable after the run. A tag without prior authorization only
validates and packages. Run `bash scripts/test-release.sh` to test tag
validation locally without publishing.

Keep stable releases on main. Verify application regressions, staging
load and transaction recovery before setting a stable version. A stable
tag must match the committed three-part version without a suffix.

## Upstream reference

### Documentation

For configuration documentation, code examples, and other general usage information, [see the docs].

### Add-ons

* [PetaPoco.SqlKata](https://github.com/asherber/PetaPoco.SqlKata) lets you use the powerful query builder [SqlKata](https://sqlkata.com) to [build SQL queries](https://github.com/CollaboratingPlatypus/PetaPoco/wiki/Building-SQL-Queries) for PetaPoco.
* [StaTypPocoQueries.PetaPoco](https://github.com/asherber/StaTypPocoQueries.PetaPoco) provides the ability to use some simple, strongly typed, Intellisensed LINQ expressions in your queries.
* [PetaPoco.DBEntityGenerator](https://github.com/hippasus/PetaPoco.DBEntityGenerator) lets you generate Pocos from your DB (T4 template replacement).

## Version 5 - Legacy

|Nuget (Single file)|Nuget Core (+t4 templates)|Nuget Core Compiled (dll)|
|:----|:---------|:------------------|
|[![Nuget Downloads](https://buildstats.info/nuget/PetaPoco)](https://www.nuget.org/packages/PetaPoco/)|[![Nuget Downloads core](https://buildstats.info/nuget/PetaPoco.Core)](https://www.nuget.org/packages/PetaPoco.Core)|[![Nuget Downloads core](https://buildstats.info/nuget/PetaPoco.Core.Compiled)](https://www.nuget.org/packages/PetaPoco.Core.Compiled)|

---

## PetaPoco is a tiny & fast micro-ORM for .NET

* Like [Dapper], it's fast because it uses dynamic method generation (MSIL) to assign column values to properties
* Like [Massive], it now also supports dynamic Expandos too
* Like [ActiveRecord], it supports a close relationship between object and database table
* Like [SubSonic], it supports generation of poco classes with T4 templates (V5 only)
* Like [Massive], it's available as a single file that you easily add to any project or complied. (V5 only)

## Features at a Glance

* Tiny, and absolutely no dependencies!
* Asychronous (aka async) or synchronous: the choice is yours. (V6)
* Works with strictly undecorated POCOs, or attributed almost-POCOs.
* Easy to configure, including [fluent configuration] out of the box.
* Helper methods for Insert/Delete/Update/Save and IsNew
* Paged requests automatically work out the total record count and fetch a specific page.
* Easy transaction support.
* Better parameter replacement support, including grabbing named parameters from object properties.
* Great performance by eliminating Linq and fast property assignment with DynamicMethod generation.
* The query language is good'ole SQL.
* Includes a low friction SQL builder class that makes writing inline SQL *much* easier.
* Includes T4 templates to automatically generate POCO classes for you. (V5)
* Hooks for logging exceptions, installing value converters and mapping columns to properties without attributes.
* Works with SQL Server, SQL Server CE, MS Access, SQLite, MySQL, MariaDB, Firebird, and PostgreSQL. (Oracle is supported but does not have integration tests).
* Targets .NET 10 and .NET Standard 2.0/2.1.
* Has [Xunit] unit tests.
* Has supported DBs integration tests.
* OpenSource (MIT License or Apache 2.0)

## Super easy use and configuration

Save an entity
```c#
db.Save(article);
db.Save(new Article { Title = "Super easy to use PetaPoco" });
db.Save("Articles", "Id", { Title = "Super easy to use PetaPoco", Id = Guid.New() });
```

Get an entity
```c#
var article = db.Single<Article>(123);
var article = db.Single<Article>("WHERE ArticleKey = @0", "ART-123");
```

Delete an entity
```c#
db.Delete(article);
db.Delete<Article>(123);
db.Delete("Articles", "Id", 123);
db.Delete("Articles", "ArticleKey", "ART-123");
```

Plus much, much [more](https://github.com/CollaboratingPlatypus/PetaPoco/wiki).

## Contributing

PetaPoco welcomes input from the community. After all, what is a product without users? If you would like to contribute, please take the time to read [the contribution guide]. We would also suggest you have a quick read of [Contributing to Open Source on GitHub].

## Contributions Honour Roll

PetaPoco is not the result of just one person's labour, but rather, the product of a combined effort by many. For those individuals who go above and beyond, [we have a special place to honour them].

[Brad Robinson]:https://www.toptensoftware.com/
[Massive]:https://github.com/FransBouma/Massive
[Dapper]:https://github.com/StackExchange/dapper-dot-net
[SubSonic]:https://subsonic.github.io/
[ActiveRecord]:https://guides.rubyonrails.org/active_record_basics.html
[POCO]:https://en.wikipedia.org/wiki/Plain_Old_CLR_Object
[CodingHorror]:https://web.archive.org/web/20160215051631/subsonicproject.com/docs/CodingHorror
[XUnit]:https://github.com/xunit/xunit
[see the docs]:https://github.com/CollaboratingPlatypus/PetaPoco/wiki
[the contribution guide]:./CONTRIBUTING.md
[Contributing to Open Source on GitHub]:https://guides.github.com/activities/contributing-to-open-source/
[we have a special place to honour them]:./honourRoll.md
[fluent configuration]:https://github.com/CollaboratingPlatypus/PetaPoco/wiki/Fluent-Configuration
