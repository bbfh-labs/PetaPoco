# Maintaining BBFH.PetaPoco

This is critical production infrastructure. Protect correctness, data integrity,
backward compatibility and predictable performance before adding features.
Prioritize modern .NET on Linux with PostgreSQL and Npgsql. Keep all providers.
Maintain net10.0, netstandard2.0 and netstandard2.1. Framework and SQL Server
runtime compatibility are outside the primary test matrix.
Keep Database as the orchestration layer, dialects in providers, and mapping
policy in mappers. Preserve namespace, assembly identity, public APIs, SQL,
parameter ordering, null semantics, connection ownership and provider behavior. Regression-test changes before implementation.

## Branches

Keep development clean for upstream synchronization. Integrate into develop
via small feature/* PRs. Promote reviewed releases to main. Never rewrite
shared history. For parallel local work use a separate checkout per task,
e.g. `git worktree add -b feature/keys ../poco-keys origin/develop`.
Use separate test databases and ports. Remove only clean, finished worktrees.

## Validation

Use .NET 10 SDK, Git, Bash and optional Docker Compose v2. Cloud workers
need NuGet access and a writable SDK/cache directory. See README.markdown
for the disposable PostgreSQL connection and package install. Avoid production
data, secrets and external services in tests.

- Run `./build.sh` or `./build.ps1` for locked restore, unit tests and Release pack.
- Set PETAPOCO_TEST and rerun for PostgreSQL against both the installed package and upstream.
- After restore use `dotnet test PetaPoco.Tests.Unit --no-restore -c Release`
  or `dotnet pack PetaPoco --no-restore -c Release -o artifacts`.
- Run `dotnet run --project validation/Benchmarks -c Release --no-build`
  after building. Compare repeated runs on the same host for hot paths.
  Investigate latency or allocation regressions. Include raw results in PRs.
- Run `./validation/Comparison/run.sh` on Linux for the four-client PostgreSQL 17/18 comparison. Keep benchmark changes separate from production optimizations.

Review dependency advisories, licenses and lock diffs. Justify additions.
Refresh intentional changes with `dotnet restore --force-evaluate` on
PetaPoco.sln, validation/Benchmarks, validation/Projection, validation/Comparison/Reference and validation/Upstream. Keep parameters separate from SQL.
Use `dotnet list PetaPoco.sln package --outdated` and check validation
projects separately. Treat high and critical audit warnings as build failures.
Never log credentials or sensitive parameter values. Do not publish manually.

Keep the local package version in PetaPoco.Version.props. Update setup, package notes and roadmap when relevant. Document public APIs.
PRs should explain the failure or goal, affected targets/providers, tests,
unverified cases and rollback risks. Separate architectural and formatting
changes. Require human review for releases and compatibility decisions.
