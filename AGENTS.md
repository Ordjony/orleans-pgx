# AGENTS.md

## Project

Ordjony.Orleans.Pgx: PostgreSQL providers for Microsoft Orleans (clustering, reminders, grain storage), built on Npgsql with hand-written SQL. Five NuGet packages, `net11.0`, Orleans 10.4, Npgsql 11. Each module ships embedded SQL migrations; a separate migration host applies them before silos start. All tables live in the `orln` schema.

## Solution structure

```
src/
  Ordjony.Orleans.Pgx.Client/      options, keyed NpgsqlDataSource, builder interfaces, module abstractions, client entry point
  Ordjony.Orleans.Pgx.Server/      silo and migration-host entry points, migration runner, silo schema check
  Ordjony.Orleans.Pgx.Clustering/  IMembershipTable, IGatewayListProvider, Migrations/*.sql
  Ordjony.Orleans.Pgx.Reminders/   IReminderTable, Migrations/*.sql
  Ordjony.Orleans.Pgx.Storage/     IGrainStorage (jsonb, System.Text.Json), Migrations/*.sql
tests/
  Ordjony.Orleans.Pgx.TestSupport/ PostgreSQL Testcontainers fixture, one empty database per test
  *.Tests/                         one per package; EndToEnd.Tests runs a TestCluster
.github/workflows/                 ci.yml (build, test, pack), release.yml (tag vX.Y.Z → nuget.org)
```

## Rules

- Clustering depends on `Client` only, so a client never loads the Orleans silo runtime; Reminders and Storage depend on `Server`.
- No `InternalsVisibleTo` between packages; anything another package needs from `Client` is public.
- Migrations are forward-only: never edit an applied script, add `NNNN_name.sql` with the next version.
- Public API changes must be recorded in the package's `PublicAPI.Unshipped.txt` (build fails otherwise).
- Package versions and central package management live in `Directory.Packages.props`; the release version comes from the git tag.
- Tests are integration tests against real PostgreSQL; name them `Method_ShouldOutcome_WhenCondition`. Assertions use AwesomeAssertions.

## Commands

```
dotnet build
dotnet test
```

Tests need Docker or Podman (Testcontainers).
