# BBFH.PetaPoco

BBFH Labs maintains this distribution of [Brad Robinson]'s PetaPoco,
extended upstream by Wade Baglin, Aaron Sherber and contributors.
See [package and attribution notes](DISTRIBUTION.md), [agent conventions](AGENTS.md)
and [roadmap](ROADMAP.md).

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
graphs use committed locks. Install from an application directory with
`dotnet add package BBFH.PetaPoco --version 1.0.0-preview.1 --source /absolute/path/to/artifacts`.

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

## Release

Update Version in the library and consumer reference together with package
notes and upstream SHA. Promote develop to main through review. Tag a main
commit `bbfh-v<Version>` for validated GitHub Actions artifacts. Protect
release tags and require reviewers on the azure-artifacts environment.
For optional publication set its AZURE_FEED_URL (https://pkgs.dev.azure.com/...) and scoped secret AZURE_FEED_PAT
and explicitly set repository variable APPROVED_AZURE_TAG to that exact tag
before tagging. Clear it afterward. Never commit feed credentials.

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
